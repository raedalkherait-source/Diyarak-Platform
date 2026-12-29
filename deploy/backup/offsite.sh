#!/bin/sh
# Sends the newest backup, encrypted, to a place outside the server (ADR-0271). Runs inside restic/restic, and only when
# deploy/.env names a place.
#
#   offsite.sh                 send every new backup; a failed run is repeated after an hour
#   offsite.sh once            send the newest backup now, with an error if anything failed
#   offsite.sh list            show the copies
#   offsite.sh fetch [<id>]    write a copy as the file that restore-server.sh reads, the newest one unless named
set -eu

: "${BACKUP_RETENTION_DAYS:=14}"
BACKUP_DIR=/backups
# Has the time of the newest backup that was sent. backup.sh tells the review panel.
SENT=$BACKUP_DIR/.offsite-sent
# The copies are of this server: it created the place, or restore-server.sh brought them back.
OURS=$BACKUP_DIR/.offsite-ours

log() { echo "$(date -u) $*" >&2; }
fail() { log "$*"; return 1; }
# The newest folder or file of a kind. Unfinished ones end in .tmp.
newest() { (cd "$BACKUP_DIR" && find "$1" -mindepth 1 -maxdepth 1 ! -name '*.tmp' | sort | tail -n 1); }

# Creates the place at the first run, and only when it is certain that nothing is there.
open_place() {
  [ -n "${RESTIC_REPOSITORY:-}" ] && [ -n "${RESTIC_PASSWORD:-}" ] || fail "OFFSITE_REPOSITORY or OFFSITE_PASSWORD is missing in deploy/.env" || return 1
  code=0
  # It would try again for a quarter of an hour, also when the storage does not know the name.
  timeout 60 restic cat config >/dev/null || code=$?
  case $code in
    0) ;;
    10) restic init >&2 && touch "$OURS" ;;
    12) fail "the copies were encrypted with another OFFSITE_PASSWORD" ;;
    *) fail "the place outside the server cannot be opened" ;;
  esac
}

# A new server has nobody in it. Its empty backup must not become the newest copy of the lost one.
belongs_here() {
  [ -e "$OURS" ] || fail "this place has copies of another server. Bring them back first with deploy/fetch-backup.sh and deploy/restore-server.sh, or choose an empty place"
}

send() {
  (
    flock 9
    dump=$(newest db)
    photos=$(newest media)
    [ -n "$dump" ] && [ -n "$photos" ] || fail "there is no backup to send yet" || exit 1
    open_place && belongs_here || exit 1
    restic unlock >&2 || exit 1
    cd "$BACKUP_DIR"
    set -- "$dump" "$photos"
    [ ! -e erased-accounts ] || set -- "$@" erased-accounts
    restic backup --quiet --host diyarak "$@" >&2 || fail "sending ${dump##*/} FAILED" || exit 1
    # Without grouping, as the folder of every backup has another name, which would keep each of them for ever.
    restic forget --quiet --group-by '' --keep-within "${BACKUP_RETENTION_DAYS}d" --prune >&2 &&
      restic check --quiet >&2 || fail "the copies could not be tidied up or checked" || exit 1
    touch -r "$dump" "$SENT"
    log "${dump##*/} is outside the server"
  ) 9>"$BACKUP_DIR/.offsite-lock"
}

waiting() {
  dump=$(newest db)
  [ -n "$dump" ] && { [ ! -e "$SENT" ] || [ "$BACKUP_DIR/$dump" -nt "$SENT" ]; }
}

case "${1:-}" in
  "")
    minutes=10
    if waiting; then send || minutes=60; fi
    sleep $((minutes * 60))
    # Start over from the file, which an update may have replaced.
    exec /bin/sh "$0"
    ;;
  once) send ;;
  list) open_place && restic snapshots --compact ;;
  fetch)
    open_place
    restic dump "${2:-latest}" /
    ;;
  *) fail "unknown command: $1" ;;
esac
