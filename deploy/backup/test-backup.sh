#!/bin/sh
# Tests backup.sh in the image production uses. Needs Docker; CI runs it. Takes about half a minute.
set -eu

here=$(cd "$(dirname "$0")" && pwd)
image=$(sed -n '/^  backup:/,$ s/^    image: //p' "$here/../compose.production.yaml" | head -n 1)
net=diyarak-backup-test
server=$net-postgres
runner=$net-runner

cleanup() {
  docker rm --force "$server" "$runner" >/dev/null 2>&1 || true
  docker network rm "$net" >/dev/null 2>&1 || true
}
trap cleanup EXIT
cleanup

docker network create "$net" >/dev/null
docker run --detach --name "$server" --network "$net" \
  --env POSTGRES_DB=diyarak --env POSTGRES_USER=diyarak --env POSTGRES_PASSWORD=test "$image" >/dev/null
# A small volume for backups, so that a full disk can be tested.
docker run --detach --name "$runner" --network "$net" --tmpfs /backups:size=20m --tmpfs /media \
  --env PGHOST="$server" --env PGDATABASE=diyarak --env PGUSER=diyarak --env PGPASSWORD=test \
  --volume "$here/backup.sh:/backup.sh:ro" --entrypoint sleep "$image" 600 >/dev/null

run() { docker exec "$runner" "$@"; }
sql() { docker exec "$server" psql -U diyarak -h localhost -d "${2:-diyarak}" -qtAc "$1"; }
count() { run sh -c "find /backups/$1 -type f -name '$2' | wc -l"; }
failed=0
expect() { # <what> <expected> <actual>
  if [ "$2" = "$3" ]; then echo "ok      $1"; else echo "FAILED  $1: expected '$2', got '$3'"; failed=1; fi
}
result() { "$@" >/tmp/backup-test.log 2>&1 && echo ok || echo error; }
# Backups of the given ages in minutes.
seed() {
  run sh -c 'rm -rf /backups/* /media/*; mkdir -p /backups/db /backups/media; echo photo > /media/a.jpg'
  for age in "$@"; do
    run sh -c "time=\$((\$(date +%s) - $age * 60)); stamp=\$(date -u -d @\$time +%Y%m%dT%H%M%SZ)-$age
      for f in db/diyarak-\$stamp.dump media/media-\$stamp.tar.gz; do echo old > /backups/\$f; touch -d @\$time /backups/\$f; done"
  done
}
day=1440

tries=0
until sql 'select 1' >/dev/null 2>&1; do
  tries=$((tries + 1)); [ $tries -lt 60 ] || { echo "PostgreSQL does not start"; exit 1; }; sleep 1
done
sql 'create table listings (id int); insert into listings select generate_series(1, 1000)'

seed $((13 * day)) $((14 * day + 5)) $((20 * day))
expect "a run succeeds" ok "$(result run sh /backup.sh once)"
expect "a day of the retention is kept, older dumps go" 2 "$(count db '*.dump')"
expect "the same for photos" 2 "$(count media '*.tar.gz')"
expect "the photo is in the archive" photo "$(run sh -c 'tar -xzOf "$(ls /backups/media/* | tail -n 1)" ./a.jpg')"
expect "recent backups are healthy" ok "$(result run sh /backup.sh check)"
expect "the newest dump can be restored" ok "$(result run sh /backup.sh verify)"
expect "verifying leaves no database behind" 0 "$(sql "select count(*) from pg_database where datname like 'diyarak_%'")"

seed $((15 * day)) $((16 * day))
expect "a failed dump fails the run" error "$(result docker exec --env PGPASSWORD=wrong "$runner" sh /backup.sh once)"
expect "the last good dump stays while dumps fail" 1 "$(count db '*.dump')"
expect "it is the newest one" 1 "$(count db "*-$((15 * day)).dump")"
expect "photos are still backed up" 1 "$(count media '*.tar.gz')"
expect "no recent dump is unhealthy" error "$(result run sh /backup.sh check)"

seed $((15 * day))
run sh -c 'head -c 30000000 /dev/urandom > /media/large.jpg; echo unfinished > /backups/db/diyarak-crashed.dump.tmp'
expect "a full disk fails the run" error "$(result run sh /backup.sh once)"
expect "it says so" 1 "$(grep -c 'media backup FAILED' /tmp/backup-test.log)"
expect "the last good archive stays" 1 "$(count media "*-$((15 * day)).tar.gz")"
expect "no unfinished files are left" 0 "$(count . '*.tmp')"

seed
run sh -c 'for i in $(seq 1 200); do head -c 50000 /dev/urandom > /media/$i.jpg; done
  (while [ ! -s "$(ls /backups/media/*.tmp 2>/dev/null)" ]; do :; done; rm -f /media/1??.jpg) & sh /backup.sh once' >/tmp/backup-test.log 2>&1 &&
  outcome=ok || outcome=error
expect "photos deleted meanwhile do not spoil the archive" ok "$outcome"
expect "the archive is readable" ok "$(result run sh -c 'tar -tzf /backups/media/*.tar.gz')"

seed $((15 * day))
run sh -c 'mkdir /tmp/bin; printf "#!/bin/sh\necho \"tar: ./a.jpg: read error: I/O error\" >&2; exit 1\n" > /tmp/bin/tar; chmod +x /tmp/bin/tar'
expect "a photo that cannot be read fails the run" error "$(result run sh -c 'PATH=/tmp/bin:$PATH sh /backup.sh once')"
expect "and writes no archive" 1 "$(count media '*')"

seed
run sh /backup.sh once >/dev/null
sql 'create table added_by_a_later_release (id int); delete from listings'
dump=$(run sh -c 'ls /backups/db/*.dump')
echo broken | docker exec --interactive "$runner" sh -c 'cat > /backups/db/broken.dump'
expect "a broken dump is refused" error "$(result run sh /backup.sh restore /backups/db/broken.dump)"
expect "and leaves the database alone" 0 "$(sql 'select count(*) from listings')"
expect "a dump is restored" ok "$(result run sh /backup.sh restore "$dump")"
expect "with its rows" 1000 "$(sql 'select count(*) from listings')"
expect "without tables of a later release" "" "$(sql "select to_regclass('added_by_a_later_release')")"
expect "the replaced database is kept" 1 "$(sql "select count(*) from pg_database where datname like 'diyarak_replaced_%'")"

exit $failed
