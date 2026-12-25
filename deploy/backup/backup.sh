#!/bin/sh
# PostgreSQL dumps and photo archives with retention (ADR-0117). Runs inside postgres:17-alpine.
#
#   backup.sh                  back up now, then every BACKUP_INTERVAL_HOURS; a failed run is repeated after an hour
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
MEDIA_DIR=/media

log() { echo "$(date -u) $*"; }
fail() { echo "$(date -u) $*" >&2; return 1; }

newest() { find "$BACKUP_DIR/$1" -type f -name "$2" | sort | tail -n 1; }

backup_database() {
  file="$BACKUP_DIR/db/diyarak-$1.dump"
  if pg_dump --format=custom --no-owner --file="$file.tmp" && mv "$file.tmp" "$file"; then
    log "database backup ${file##*/} written"
  else
    rm -f "$file.tmp"
    fail "database backup FAILED"
  fi
}

backup_media() {
  [ -d "$MEDIA_DIR" ] || return 0
  file="$BACKUP_DIR/media/media-$1.tar.gz"
  errors="/tmp/media-$1.log"
  tar_status="/tmp/media-$1.status"

  # The status of gzip says whether the archive was written, the one of tar whether every file was read.
  if { tar -cf - -C "$MEDIA_DIR" . 2>"$errors"; echo $? >"$tar_status"; } | gzip >"$file.tmp" && only_deleted_files_missing &&
    mv "$file.tmp" "$file"; then
    log "media backup ${file##*/} written"
    rm -f "$errors" "$tar_status"
  else
    tail -n 5 "$errors" >&2
    rm -f "$file.tmp" "$errors" "$tar_status"
    fail "media backup FAILED"
  fi
}

# A photo its owner deletes while the archive is written does not spoil the backup of the others.
only_deleted_files_missing() {
  [ "$(cat "$tar_status")" -eq 0 ] && return 0
  [ -s "$errors" ] || return 1
  ! grep -v -e 'No such file or directory$' -e 'error exit delayed from previous errors$' "$errors" >/dev/null
}

# Never deletes the newest backup of a kind: while backups fail, it is the only one left.
delete_old() {
  keep=$(newest "$1" "$2")
  find "$BACKUP_DIR/$1" -type f -name "$2" -mmin +$((BACKUP_RETENTION_DAYS * 1440)) ! -path "$keep" -delete
}

backup_once() {
  (
    # One run at a time, so that no run removes the unfinished files of another.
    flock 9
    rm -f "$BACKUP_DIR"/db/*.tmp "$BACKUP_DIR"/media/*.tmp
    stamp=$(date -u +%Y%m%dT%H%M%SZ)
    status=0
    backup_database "$stamp" || status=1
    backup_media "$stamp" || status=1
    delete_old db 'diyarak-*.dump' || status=1
    delete_old media 'media-*.tar.gz' || status=1
    exit $status
  ) 9>"$BACKUP_DIR/.lock"
}

# Two hours of grace: a run takes time, and a failed one is repeated after an hour.
check() {
  for kind in db media; do
    [ "$kind" = db ] || [ -d "$MEDIA_DIR" ] || continue
    recent=$(find "$BACKUP_DIR/$kind" -type f ! -name '*.tmp' -mmin -$(((BACKUP_INTERVAL_HOURS + 2) * 60)))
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
  dump=$(newest db 'diyarak-*.dump')
  [ -n "$dump" ] || fail "no database backup found"
  restore_into "$dump" "${PGDATABASE}_verify"
  dropdb "${PGDATABASE}_verify"
  log "${dump##*/} can be restored"
}

restore() {
  [ -f "$1" ] || fail "no such file: $1"
  replaced="${PGDATABASE}_replaced_$(date -u +%Y%m%d%H%M%S)"
  restore_into "$1" "${PGDATABASE}_restoring"
  # In one transaction. It fails, and changes nothing, while the API is still connected.
  psql --quiet --set=ON_ERROR_STOP=1 --dbname=postgres --single-transaction \
    --command="ALTER DATABASE \"$PGDATABASE\" RENAME TO \"$replaced\"" \
    --command="ALTER DATABASE \"${PGDATABASE}_restoring\" RENAME TO \"$PGDATABASE\""
  log "${1##*/} restored; the previous database is kept as $replaced"
}

mkdir -p "$BACKUP_DIR/db" "$BACKUP_DIR/media"

case "${1:-}" in
  "")
    while true; do
      if backup_once; then
        sleep $((BACKUP_INTERVAL_HOURS * 3600))
      else
        sleep $((BACKUP_RETRY_MINUTES * 60))
      fi
    done
    ;;
  once) backup_once ;;
  check) check ;;
  verify) verify ;;
  restore) restore "${2:?usage: backup.sh restore <file>}" ;;
  *) fail "unknown command: $1" ;;
esac
