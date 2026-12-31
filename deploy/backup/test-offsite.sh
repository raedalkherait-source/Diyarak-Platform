#!/bin/sh
# Tests offsite.sh in the image production uses, with a folder as the place outside the server. Needs Docker; CI runs it.
set -eu

here=$(cd "$(dirname "$0")" && pwd)
image=$(sed -n '/^  offsite:/,$ s/^    image: //p' "$here/../compose.production.yaml" | head -n 1)
runner=diyarak-offsite-test
cleanup() { docker rm --force "$runner" >/dev/null 2>&1 || true; }
trap cleanup EXIT
cleanup
bash "$here/../get-images.sh" "$image" >/dev/null
docker run --detach --name "$runner" --tmpfs /backups --tmpfs /place --env RESTIC_REPOSITORY=/place/copies --env RESTIC_PASSWORD=secret \
  --volume "$here:/scripts:ro" --entrypoint sleep "$image" 600 >/dev/null

run() { docker exec "$runner" "$@"; }
offsite() { run sh /scripts/offsite.sh "$@"; }
failed=0
expect() { # <what> <expected> <actual>
  if [ "$2" = "$3" ]; then echo "ok      $1"; else echo "FAILED  $1: expected '$2', got '$3'"; failed=1; fi
}
result() { "$@" >/tmp/offsite-test.log 2>&1 && echo ok || echo error; }
says() { grep -c "$1" /tmp/offsite-test.log || true; }
copies() { run sh -c 'restic snapshots --json | grep -o "\"short_id\"" | wc -l'; }
# A backup of this server, as backup.sh leaves it.
backup() { # <number> <photo>
  run sh -c "mkdir -p /backups/db /backups/media/media-$1/listings; echo dump-$1 > /backups/db/diyarak-$1.dump
    echo $2 > /backups/media/media-$1/listings/one.jpg; chown -R 1654:1654 /backups/media/media-$1; echo id > /backups/erased-accounts"
}

run mkdir -p /backups/db /backups/media
expect "nothing is sent before the first backup" error "$(result offsite once)"
backup 1 photo
run sh -c 'echo half > /backups/db/diyarak-2.dump.tmp; mkdir /backups/media/media-2.tmp'
expect "the first run creates the place and sends the newest backup" ok "$(result offsite once)"
expect "it can be told how old the copy is" same "$(run sh -c '[ "$(stat -c %Y /backups/.offsite-sent)" = "$(stat -c %Y /backups/db/diyarak-1.dump)" ] && echo same')"
expect "nobody can read it there" 0 "$(run sh -c 'grep -rl "dump-1\|diyarak-1" /place | wc -l')"

files() { offsite fetch "$@" 2>/dev/null | tar -tf - | grep -v '/$' | sort | xargs; }
expect "it comes back as the file that restore-server.sh reads" "db/diyarak-1.dump erased-accounts media/media-1/listings/one.jpg" "$(files)"
expect "with the owners of the photos" 1654/1654 "$(offsite fetch 2>/dev/null | tar --numeric-owner -tvf - | grep one.jpg | awk '{ print $2 }')"

sleep 1
backup 2 photo
expect "the next backup is sent too" ok "$(result offsite once)"
expect "and is the one that comes back" "db/diyarak-2.dump erased-accounts media/media-2/listings/one.jpg" "$(files)"
first=$(run sh -c 'restic snapshots --json | grep -o "\"short_id\":\"[0-9a-f]*" | head -n 1 | cut -d \" -f 4')
expect "an earlier one can be named" "db/diyarak-1.dump erased-accounts media/media-1/listings/one.jpg" "$(files "$first")"

# Copies of 20 and of 13 days ago: the page about privacy promises 14 days.
for days in 20 13; do
  run sh -c "cd /backups && restic backup --quiet --host diyarak --time \"\$(date -d @\$((\$(date +%s) - $days * 86400)) '+%Y-%m-%d %H:%M:%S')\" db/diyarak-1.dump"
done
expect "four copies" 4 "$(copies)"
expect "a run deletes what is older than 14 days" ok "$(result offsite once)"
expect "and nothing else" 4 "$(copies)"

expect "another password is refused" error "$(result docker exec --env RESTIC_PASSWORD=other "$runner" sh /scripts/offsite.sh once)"
expect "and says so" 1 "$(says 'another OFFSITE_PASSWORD')"
expect "a place that cannot be reached is an error" error "$(result docker exec --env RESTIC_REPOSITORY=s3:http://127.0.0.1:9/x --env AWS_ACCESS_KEY_ID=x --env AWS_SECRET_ACCESS_KEY=x "$runner" timeout 20 sh /scripts/offsite.sh once)"
expect "missing settings are an error" error "$(result docker exec --env RESTIC_REPOSITORY= "$runner" sh /scripts/offsite.sh once)"

# A new server with the settings of the lost one, before anything was brought back.
run sh -c 'rm -r /backups/* /backups/.offsite-*'
backup 3 empty
expect "a new server does not send its empty backup" error "$(result offsite once)"
expect "and says what to do" 1 "$(says 'copies of another server')"
expect "the copies of the lost one are still the newest" "db/diyarak-2.dump erased-accounts media/media-2/listings/one.jpg" "$(files)"
run touch /backups/.offsite-ours
expect "after restore-server.sh it goes on" ok "$(result offsite once)"

exit $failed
