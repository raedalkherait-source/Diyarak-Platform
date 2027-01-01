#!/bin/sh
# PostgreSQL dumps and photo copies with retention (ADR-0117 to ADR-0119, ADR-0164). Runs inside postgres:17-alpine.
#
#   backup.sh                  back up now, then every BACKUP_INTERVAL_HOURS; a failed run is repeated after an hour. Once a week
#                              it also runs verify
#   backup.sh once             back up now and exit, with an error if anything failed
#   backup.sh check            fail unless the newest backups are recent (the container's health check)
#   backup.sh verify           restore the newest dump into a temporary database, then drop it
#   backup.sh restore <file>   replace the database with a dump and keep the old one under another name
set -eu

: "${PGHOST:=postgres}"
: "${BACKUP_INTERVAL_HOURS:=24}"
: "${BACKUP_RETENTION_DAYS:=14}"
: "${BACKUP_RETRY_MINUTES:=60}"
BACKUP_DIR=/backups
# Identifiers of deleted accounts, outside the database: a restored dump does not know the latest ones.
ERASED=$BACKUP_DIR/erased-accounts
MEDIA_DIR=/media
# Touched when a dump was last restored to try it (ADR-0308).
VERIFIED=$BACKUP_DIR/.verified
VERIFY_DAYS=7

log() { echo "$(date -u) $*"; }
fail() { echo "$(date -u) $*" >&2; return 1; }

# Backups are files in db/ and folders in media/. Photo archives (.tar.gz) from before ADR-0118 also count.
backups() {
  kind=$1
  shift
  find "$BACKUP_DIR/$kind" -mindepth 1 -maxdepth 1 ! -name '*.tmp' "$@"
}
newest() { backups "$@" | sort | tail -n 1; }

backup_database() {
  file="$BACKUP_DIR/db/diyarak-$1.dump"
  if pg_dump --format=custom --no-owner --file="$file.tmp" && mv "$file.tmp" "$file"; then
    log "database backup ${file##*/} written"
  else
    rm -f "$file.tmp"
    fail "database backup FAILED"
  fi
}

# Size, time and name of every photo. Files the API is still writing end in .tmp.
photos_in() { (cd "$1" && find . -type f ! -name '*.tmp' -exec stat -c '%s %Y %n' {} + 2>/dev/null | sort); }

# Every backup is a complete folder, but photos never change once written, so one that the previous
# backup already has is a hard link to it and takes no space.
backup_media() {
  [ -d "$MEDIA_DIR" ] || return 0
  folder="$BACKUP_DIR/media/media-$1"
  lists=$(mktemp -d)
  if copy_photos "$folder.tmp" "$lists" && touch "$folder.tmp" && mv "$folder.tmp" "$folder"; then
    log "media backup ${folder##*/} written, $(wc -l <"$lists/new") new photos"
  else
    rm -rf "$folder.tmp"
    fail "media backup FAILED"
  fi || { rm -rf "$lists"; return 1; }
  rm -rf "$lists"
}

copy_photos() { # <folder> <folder for lists>
  photos_in "$MEDIA_DIR" >"$2/wanted"
  previous=$(newest media -type d)
  if [ -n "$previous" ]; then
    cp -al "$previous" "$1" || return 1
  else
    mkdir "$1" || return 1
  fi

  # Unlink what is gone or different before copying, so that nothing is written into the previous backup.
  photos_in "$1" >"$2/linked"
  comm -13 "$2/wanted" "$2/linked" | cut -d ' ' -f 3- | (cd "$1" && tr '\n' '\0' | xargs -0 -r rm -f --) || return 1
  find "$1" -mindepth 1 -type d -empty -delete
  comm -23 "$2/wanted" "$2/linked" | cut -d ' ' -f 3- >"$2/new"
  if [ -s "$2/new" ]; then
    tar -cf - -C "$MEDIA_DIR" -T "$2/new" | tar -xf - -C "$1" || true
  fi

  # Judge by the result: a photo may only be missing if its owner deleted it meanwhile.
  photos_in "$1" >"$2/copied"
  comm -23 "$2/wanted" "$2/copied" | cut -d ' ' -f 3- | while read -r photo; do
    [ ! -e "$MEDIA_DIR/$photo" ] || fail "not copied: $photo" || exit 1
  done
}

# Never deletes the newest backup of a kind: while backups fail, it is the only one left.
delete_old() {
  keep=$(newest "$1")
  backups "$1" -mmin +$((BACKUP_RETENTION_DAYS * 1440)) ! -path "$keep" -exec rm -rf {} +
}

backup_once() {
  (
    # One run at a time, so that no run removes the unfinished files of another.
    flock 9
    rm -rf "$BACKUP_DIR"/db/*.tmp "$BACKUP_DIR"/media/*.tmp
    stamp=$(date -u +%Y%m%dT%H%M%SZ)
    # A name for each run: a folder moved to one that exists would end up inside it.
    while [ -e "$BACKUP_DIR/db/diyarak-$stamp.dump" ] || [ -e "$BACKUP_DIR/media/media-$stamp" ]; do
      sleep 1
      stamp=$(date -u +%Y%m%dT%H%M%SZ)
    done
    status=0
    backup_database "$stamp" || status=1
    backup_media "$stamp" || status=1
    delete_old db || status=1
    delete_old media || status=1
    record_state || log "the backup state could not be recorded"
    exit $status
  ) 9>"$BACKUP_DIR/.lock"
}

sql() { psql --quiet --no-align --tuples-only --set=ON_ERROR_STOP=1 --dbname="$1" --command="$2"; }

# Adds the deleted accounts that a database knows to the file, and those of the file to the database, where
# the API deletes the ones that came back (ADR-0164). Fails without the table: before the migrations have
# run, and for a dump of an earlier release, whose turn comes after its migrations.
share_erased() {
  touch "$ERASED"
  sql "$1" "SELECT user_id FROM identity.erased_accounts" >"$ERASED.new" &&
    sort -u -o "$ERASED.new" "$ERASED.new" "$ERASED" && mv "$ERASED.new" "$ERASED" &&
    psql --quiet --set=ON_ERROR_STOP=1 --single-transaction --dbname="$1" \
      --command="CREATE TEMP TABLE file (user_id uuid)" \
      --command="\\copy file FROM '$ERASED'" \
      --command="INSERT INTO identity.erased_accounts (user_id) SELECT DISTINCT user_id FROM file ON CONFLICT DO NOTHING"
}

# Signing out a lost phone and removing a moderator must outlast a restore. For everybody whom the current
# database knows, takes over their sign-ins as they are now, which also spares them a new code, and drops
# moderators who no longer are. People it does not know, as on a new server, are left as in the dump.
keep_access() { # <current database> <restored database>
  lists=$(mktemp -d)
  columns=$(sql "$1" "SELECT string_agg(quote_ident(column_name), ',' ORDER BY column_name)
    FROM information_schema.columns WHERE table_schema = 'identity' AND table_name = 'user_sessions'") &&
    sql "$1" "COPY (SELECT DISTINCT user_id FROM identity.email_accounts) TO STDOUT" >"$lists/people" &&
    sql "$1" "COPY (SELECT user_id FROM market.moderators) TO STDOUT" >"$lists/moderators" &&
    sql "$1" "COPY (SELECT $columns FROM identity.user_sessions) TO STDOUT" >"$lists/sessions" &&
    psql --quiet --set=ON_ERROR_STOP=1 --single-transaction --dbname="$2" \
      --command="CREATE TEMP TABLE people (user_id uuid)" --command="\\copy people FROM '$lists/people'" \
      --command="CREATE TEMP TABLE moderators_now (user_id uuid)" --command="\\copy moderators_now FROM '$lists/moderators'" \
      --command="CREATE TEMP TABLE sessions_now (LIKE identity.user_sessions)" \
      --command="\\copy sessions_now ($columns) FROM '$lists/sessions'" \
      --command="DELETE FROM market.moderators WHERE user_id IN (SELECT user_id FROM people)
        AND user_id NOT IN (SELECT user_id FROM moderators_now)" \
      --command="DELETE FROM identity.user_sessions WHERE user_id IN (SELECT user_id FROM people)" \
      --command="INSERT INTO identity.user_sessions ($columns) SELECT $columns FROM sessions_now
        WHERE user_id IN (SELECT user_id FROM identity.email_accounts) ON CONFLICT DO NOTHING" &&
    done=1 || done=
  rm -rf "$lists"
  [ -n "$done" ]
}

# Tells the API the newest backup of each kind and when the next one is due, for the review panel
# (ADR-0119). Missing until the migrations have run, so it is repeated while waiting. Never fails a run.
record_state() {
  for kind in db media; do
    backup=$(newest "$kind")
    [ -n "$backup" ] || continue
    time=$(stat -c %Y "$backup")
    psql --quiet --set=ON_ERROR_STOP=1 --command="
      INSERT INTO market.backup_states (kind, succeeded_at, due_at)
      VALUES ('$kind', to_timestamp($time), to_timestamp($((time + (BACKUP_INTERVAL_HOURS + 2) * 3600))))
      ON CONFLICT (kind) DO UPDATE SET succeeded_at = excluded.succeeded_at, due_at = excluded.due_at" || return 1
  done
  record_verified || return 1
  record_offsite || return 1
  share_erased "$PGDATABASE"
}

# When a dump was last restored to try it (ADR-0308). One that fails is tried again with the next backup, so the next one is due after
# a week and two backups. Until the first one, the time is the epoch.
record_verified() {
  if [ -e "$VERIFIED" ]; then
    time=$(stat -c %Y "$VERIFIED")
    sql "$PGDATABASE" "INSERT INTO market.backup_states (kind, succeeded_at, due_at)
      VALUES ('verify', to_timestamp($time), to_timestamp($((time + (VERIFY_DAYS * 24 + BACKUP_INTERVAL_HOURS * 2 + 2) * 3600))))
      ON CONFLICT (kind) DO UPDATE SET succeeded_at = excluded.succeeded_at, due_at = excluded.due_at"
  else
    sql "$PGDATABASE" "INSERT INTO market.backup_states (kind, succeeded_at, due_at)
      VALUES ('verify', to_timestamp(0), now() + interval '$((BACKUP_INTERVAL_HOURS * 2 + 2)) hours') ON CONFLICT (kind) DO NOTHING"
  fi
}

# The same for the copies outside the server (ADR-0271). Until the first one has arrived, its time is the epoch.
record_offsite() {
  if [ -z "${OFFSITE_REPOSITORY:-}" ]; then
    sql "$PGDATABASE" "DELETE FROM market.backup_states WHERE kind = 'offsite'"
  elif [ -e "$BACKUP_DIR/.offsite-sent" ]; then
    time=$(stat -c %Y "$BACKUP_DIR/.offsite-sent")
    sql "$PGDATABASE" "INSERT INTO market.backup_states (kind, succeeded_at, due_at)
      VALUES ('offsite', to_timestamp($time), to_timestamp($((time + (BACKUP_INTERVAL_HOURS + 6) * 3600))))
      ON CONFLICT (kind) DO UPDATE SET succeeded_at = excluded.succeeded_at, due_at = excluded.due_at"
  else
    sql "$PGDATABASE" "INSERT INTO market.backup_states (kind, succeeded_at, due_at)
      VALUES ('offsite', to_timestamp(0), now() + interval '6 hours') ON CONFLICT (kind) DO NOTHING"
  fi
}

wait_minutes() {
  left=$1
  while [ "$left" -gt 0 ]; do
    step=$((left < 10 ? left : 10))
    sleep $((step * 60))
    left=$((left - step))
    record_state 2>/dev/null || true
  done
}

# Two hours of grace: a run takes time, and a failed one is repeated after an hour.
check() {
  for kind in db media; do
    [ "$kind" = db ] || [ -d "$MEDIA_DIR" ] || continue
    recent=$(backups "$kind" -mmin -$(((BACKUP_INTERVAL_HOURS + 2) * 60)))
    [ -n "$recent" ] || fail "no $kind backup in the last $((BACKUP_INTERVAL_HOURS + 2)) hours"
  done
}

# Restores into a new database, so that nothing of the current one is touched until the dump is in.
restore_into() {
  dropdb --if-exists "$2"
  createdb "$2"
  pg_restore --exit-on-error --no-owner --dbname="$2" "$1" || { dropdb "$2"; fail "restoring ${1##*/} FAILED"; }
}

verify() {
  exec 8>"$BACKUP_DIR/.verify-lock"
  flock 8
  dump=$(newest db)
  [ -n "$dump" ] || fail "no database backup found"
  # It is on the disk twice for a moment, with its log. A full disk would stop the site.
  size=$(sql "$PGDATABASE" "SELECT pg_database_size(current_database()) / 1024")
  free=$(df -Pk / | awk 'NR == 2 { print $4 }')
  [ "$free" -gt $((size * 2 + 1048576)) ] || fail "${dump##*/} was not tried: too little free space"
  restore_into "$dump" "${PGDATABASE}_verify"
  # The first backup of a new server may come before its tables, and says nothing about later ones.
  tables=$(sql "${PGDATABASE}_verify" "SELECT to_regclass('market.backup_states')")
  dropdb "${PGDATABASE}_verify"
  log "${dump##*/} can be restored"
  [ -n "$tables" ] || return 0
  touch "$VERIFIED"
  record_state || log "the backup state could not be recorded"
}

verify_is_due() { [ -z "$(find "$VERIFIED" -mmin -$((VERIFY_DAYS * 1440)) 2>/dev/null)" ]; }

restore() {
  [ -f "$1" ] || fail "no such file: $1"
  replaced="${PGDATABASE}_replaced_$(date -u +%Y%m%d%H%M%S)"
  restore_into "$1" "${PGDATABASE}_restoring"
  share_erased "$PGDATABASE" || log "WARNING: the current database has no list of deleted accounts; accounts deleted since this backup may come back"
  keep_access "$PGDATABASE" "${PGDATABASE}_restoring" ||
    log "WARNING: signed-out devices and removed moderators are as in the backup; see the guide to end all sign-ins"
  # In one transaction. It fails, and changes nothing, while the API is still connected.
  psql --quiet --set=ON_ERROR_STOP=1 --dbname=postgres --single-transaction \
    --command="ALTER DATABASE \"$PGDATABASE\" RENAME TO \"$replaced\"" \
    --command="ALTER DATABASE \"${PGDATABASE}_restoring\" RENAME TO \"$PGDATABASE\""
  log "${1##*/} restored; the previous database is kept as $replaced"
  record_state || log "the backup state could not be recorded"
}

mkdir -p "$BACKUP_DIR/db" "$BACKUP_DIR/media"

case "${1:-}" in
  "")
    minutes=$((BACKUP_INTERVAL_HOURS * 60))
    if ! backup_once; then
      minutes=$BACKUP_RETRY_MINUTES
    elif verify_is_due; then
      # A process of its own, in which every error counts.
      /bin/sh "$0" verify || log "the backup could not be restored to try it; the next one will be tried"
    fi
    wait_minutes "$minutes"
    # Start over from the file, which an update may have replaced.
    exec /bin/sh "$0"
    ;;
  once) backup_once ;;
  check) check ;;
  verify) verify ;;
  restore) restore "${2:?usage: backup.sh restore <file>}" ;;
  *) fail "unknown command: $1" ;;
esac
