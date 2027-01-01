#!/bin/sh
# Tests backup.sh in the image production uses. Needs Docker; CI runs it. Takes less than a minute.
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
  --volume "$here:/scripts:ro" --entrypoint sleep "$image" 600 >/dev/null

run() { docker exec "$runner" "$@"; }
sql() { docker exec "$server" psql -U diyarak -h localhost -d "${2:-diyarak}" -qtAc "$1"; }
count() { run sh -c "find /backups/$1 -mindepth 1 -maxdepth 1 -name '$2' | wc -l"; }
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
      mkdir /backups/media/media-\$stamp; echo old > /backups/db/diyarak-\$stamp.dump; echo old > /backups/media/media-\$stamp/old.jpg
      touch -d @\$time /backups/db/diyarak-\$stamp.dump /backups/media/media-\$stamp"
  done
}
day=1440

tries=0
until sql 'select 1' >/dev/null 2>&1; do
  tries=$((tries + 1)); [ $tries -lt 60 ] || { echo "PostgreSQL does not start"; exit 1; }; sleep 1
done
sql 'create schema market; create table market.backup_states (kind text primary key, succeeded_at timestamptz not null, due_at timestamptz not null)'
sql 'create table listings (id int); insert into listings select generate_series(1, 1000)'

seed $((13 * day)) $((14 * day + 5)) $((20 * day))
expect "a run succeeds" ok "$(result run sh /scripts/backup.sh once)"
expect "a day of the retention is kept, older dumps go" 2 "$(count db '*.dump')"
expect "the same for photos" 2 "$(count media '*')"
expect "the photo is in the backup, and deleted ones are not" a.jpg "$(run sh -c 'ls "$(ls -d /backups/media/* | tail -n 1)"')"
expect "recent backups are healthy" ok "$(result run sh /scripts/backup.sh check)"
expect "the newest dump can be restored" ok "$(result run sh /scripts/backup.sh verify)"
expect "verifying leaves no database behind" 0 "$(sql "select count(*) from pg_database where datname like 'diyarak_%'")"

# A dump is restored once a week to try it (ADR-0308).
tried() { sql "select case when succeeded_at > now() - interval '1 minute' then 'now' when succeeded_at = to_timestamp(0) then 'never' else 'earlier' end || case when due_at > now() then '' else ' late' end from market.backup_states where kind = 'verify'"; }
loop() { docker exec "$@" timeout 8 sh /scripts/backup.sh >/tmp/backup-test.log 2>&1 || true; }
expect "the panel learns that it was tried" now "$(tried)"
expect "and the next time is due after a week and two backups" "9 days 02:00:00" "$(sql "select due_at - succeeded_at from market.backup_states where kind = 'verify'")"
loop "$runner"
expect "it is not tried again in the same week" 0 "$(grep -c 'can be restored' /tmp/backup-test.log)"
run sh -c 'touch -d "@$(($(date +%s) - 8 * 86400))" /backups/.verified; mkdir /tmp/broken; printf "#!/bin/sh\nexit 1\n" > /tmp/broken/pg_restore
  printf "#!/bin/sh\necho head; echo disk 9 9 900000 9 /\n" > /tmp/df; chmod +x /tmp/broken/pg_restore /tmp/df'
loop --env PATH=/tmp/broken:/usr/local/bin:/usr/bin:/bin "$runner"
expect "a dump that cannot be restored is reported" 1 "$(grep -c 'could not be restored to try it' /tmp/backup-test.log)"
expect "and not taken for a good one" earlier "$(tried)"
expect "nor is its database left behind" 0 "$(sql "select count(*) from pg_database where datname like 'diyarak_%'")"
run sh -c 'mkdir /tmp/full; mv /tmp/df /tmp/full/df'
expect "a disk that is almost full is left alone" error "$(result run sh -c 'PATH=/tmp/full:$PATH sh /scripts/backup.sh verify')"
expect "and that is said" 1 "$(grep -c 'too little free space' /tmp/backup-test.log)"
loop "$runner"
expect "the next backup is tried" now "$(tried)"
run rm /backups/.verified
sql "delete from market.backup_states where kind = 'verify'"
run sh /scripts/backup.sh once >/dev/null 2>&1
expect "until the first time nothing is late" never "$(tried)"

# Whether the recorded backup of a kind is current, late or missing.
state() { sql "select case when due_at > now() and succeeded_at > now() - interval '1 minute' then 'current' else 'late' end from market.backup_states where kind = '$1'"; }
expect "the dump is recorded for the review panel" current "$(state db)"
expect "and the photos" current "$(state media)"
expect "the next one is due after the interval and two hours" "1 day 02:00:00" "$(sql "select due_at - succeeded_at from market.backup_states where kind = 'db'")"

# The reminder to update (ADR-0304).
updated() { sql "select (due_at - succeeded_at) || case when succeeded_at > now() - interval '1 minute' then ' now' else ' earlier' end from market.backup_states where kind = 'update'"; }
expect "a first start counts as an update" ok "$(result run sh /scripts/record-update.sh first)"
expect "and the next one is due after 40 days" "40 days now" "$(updated)"
sql "update market.backup_states set succeeded_at = now() - interval '50 days', due_at = now() - interval '10 days' where kind = 'update'"
run sh /scripts/record-update.sh first
expect "a start again with other settings is no update" "40 days earlier" "$(updated)"
run sh /scripts/record-update.sh
expect "an update is" "40 days now" "$(updated)"
run sh /scripts/backup.sh once >/dev/null 2>&1
expect "and a backup leaves it as it is" "40 days now" "$(updated)"

outside() { sql "select extract(epoch from succeeded_at)::bigint || case when due_at > now() then ' current' else ' late' end from market.backup_states where kind = 'offsite'"; }
once() { docker exec --env "OFFSITE_REPOSITORY=$1" "$runner" sh /scripts/backup.sh once >/dev/null 2>&1; }
expect "nothing is said about copies outside the server that nobody set up" "" "$(outside)"
once s3:https://storage.example/copies
expect "the first one may take a while" "0 current" "$(outside)"
run touch -d @1700000000 /backups/.offsite-sent
once s3:https://storage.example/copies
expect "then its time is recorded" "1700000000 late" "$(outside)"
once ""
expect "until they are turned off" "" "$(outside)"

seed
run sh -c 'for i in 1 2 3; do sh /scripts/backup.sh once; done' >/dev/null 2>&1 || true
expect "backups right after one another each have their own" "3 3 0" "$(count db '*.dump') $(count media '*') $(run find /backups/media -mindepth 2 -type d | wc -l)"

seed $((15 * day)) $((16 * day))
expect "a failed dump fails the run" error "$(result docker exec --env PGPASSWORD=wrong "$runner" sh /scripts/backup.sh once)"
expect "the last good dump stays while dumps fail" 1 "$(count db '*.dump')"
expect "it is the newest one" 1 "$(count db "*-$((15 * day)).dump")"
sql 'alter table market.backup_states rename to hidden'
expect "a backup succeeds before the table exists" ok "$(result run sh /scripts/backup.sh once)"
sql 'alter table market.hidden rename to backup_states'
seed $((15 * day))
run sh -c 'mkdir -p /tmp/dump; printf "#!/bin/sh\nexit 1\n" > /tmp/dump/pg_dump; chmod +x /tmp/dump/pg_dump'
result run sh -c 'PATH=/tmp/dump:$PATH sh /scripts/backup.sh once' >/dev/null
expect "while dumps fail, the last good one is recorded and late" late "$(state db)"
expect "photos are still backed up" 1 "$(count media '*')"
expect "no recent dump is unhealthy" error "$(result run sh /scripts/backup.sh check)"

seed $((15 * day))
run sh -c 'head -c 30000000 /dev/urandom > /media/large.jpg; echo unfinished > /backups/db/diyarak-crashed.dump.tmp'
expect "a full disk fails the run" error "$(result run sh /scripts/backup.sh once)"
expect "it says so" 1 "$(grep -c 'media backup FAILED' /tmp/backup-test.log)"
expect "the last good copy stays" 1 "$(count media "*-$((15 * day))")"
expect "no unfinished files are left" 0 "$(run sh -c 'find /backups -name "*.tmp" | wc -l')"

seed
run sh -c 'for i in $(seq 1 200); do head -c 50000 /dev/urandom > /media/$i.jpg; done
  (while [ ! -s "$(ls /backups/media/*.tmp 2>/dev/null)" ]; do :; done; rm -f /media/1??.jpg) & sh /scripts/backup.sh once' >/tmp/backup-test.log 2>&1 &&
  outcome=ok || outcome=error
expect "photos deleted meanwhile do not spoil the backup" ok "$outcome"
expect "the other photos are in it" 100 "$(run sh -c 'cd /backups/media/*/; for i in $(seq 1 99) 200; do cmp /media/$i.jpg $i.jpg && echo same; done | wc -l')"

seed $((15 * day))
run sh -c 'mkdir /tmp/bin; printf "#!/bin/sh\necho \"tar: ./a.jpg: read error: I/O error\" >&2; exit 1\n" > /tmp/bin/tar; chmod +x /tmp/bin/tar'
expect "a photo that cannot be read fails the run" error "$(result run sh -c 'PATH=/tmp/bin:$PATH sh /scripts/backup.sh once')"
expect "and writes no backup" 1 "$(count media '*')"

seed
run sh -c 'mkdir -p /media/x; echo one > /media/x/1.jpg; echo two > /media/x/2.jpg; echo same > /media/x/5.jpg; echo half > /media/x/3.jpg.0f.tmp; chown -R 1654:1654 /media/x'
run sh /scripts/backup.sh once >/dev/null
run sh -c 'rm /media/x/1.jpg; echo longer > /media/x/2.jpg; echo new > /media/x/4.jpg; mv /backups/media/* /backups/media/media-1
  touch -d "@$(($(date +%s) - 3 * 86400))" /backups/media/media-1'
run sh /scripts/backup.sh once >/dev/null
second='$(ls -d /backups/media/* | tail -n 1)'
expect "the next backup counts as recent" ok "$(result run sh /scripts/backup.sh check)"
expect "an unchanged photo is stored once" 2 "$(run sh -c "stat -c %h $second/a.jpg")"
expect "the next backup has exactly the current photos" "a.jpg x/2.jpg x/4.jpg x/5.jpg" "$(run sh -c "cd $second; find . -type f | sort | cut -c3- | xargs")"
expect "a changed photo is copied" longer "$(run sh -c "cat $second/x/2.jpg")"
expect "and stays as it was in the earlier backup" "one two" "$(run sh -c 'cd /backups/media/media-1/x; cat 1.jpg 2.jpg | xargs')"
expect "owners are kept" 1654 "$(run sh -c "stat -c %u $second/x/2.jpg")"
run sh -c 'rm -r /backups/media/media-1'
expect "deleting the earlier backup leaves the next one whole" photo "$(run sh -c "cat $second/a.jpg")"

# Archives written before ADR-0118.
seed
run sh -c 'for i in 15 16; do echo old > /backups/media/media-2020-$i.tar.gz; touch -d "2020-01-$i" /backups/media/media-2020-$i.tar.gz; done'
expect "an old archive is kept while copying fails" error "$(result run sh -c 'PATH=/tmp/bin:$PATH sh /scripts/backup.sh once')"
expect "only the newest" "media-2020-16.tar.gz" "$(run ls /backups/media)"
result run sh /scripts/backup.sh once >/dev/null
expect "and goes after the first copy" 0 "$(count media '*.tar.gz')"

seed
sql "update market.backup_states set due_at = '2020-01-01'"
run sh /scripts/backup.sh once >/dev/null
sql 'create table added_by_a_later_release (id int); delete from listings'
dump=$(run sh -c 'ls /backups/db/*.dump')
echo broken | docker exec --interactive "$runner" sh -c 'cat > /backups/db/broken.dump'
expect "a broken dump is refused" error "$(result run sh /scripts/backup.sh restore /backups/db/broken.dump)"
expect "and leaves the database alone" 0 "$(sql 'select count(*) from listings')"
expect "a dump is restored" ok "$(result run sh /scripts/backup.sh restore "$dump")"
expect "the state is recorded again" current "$(state db)"
expect "with its rows" 1000 "$(sql 'select count(*) from listings')"
expect "without tables of a later release" "" "$(sql "select to_regclass('added_by_a_later_release')")"
expect "the replaced database is kept" 1 "$(sql "select count(*) from pg_database where datname like 'diyarak_replaced_%'")"

# Deleted accounts, signed-out devices and removed moderators must outlast a restore (ADR-0164).
person() { echo "00000000-0000-0000-0000-00000000000$1"; }
sql "create schema identity; create table identity.email_accounts (email text primary key, user_id uuid not null);
  create table identity.user_sessions (id uuid primary key, user_id uuid not null, current_token_hash text not null, revoked_at timestamptz);
  create table market.moderators (user_id uuid primary key); create table identity.erased_accounts (user_id uuid primary key);
  insert into identity.email_accounts values ('1', '$(person 1)'), ('2', '$(person 2)');
  insert into identity.user_sessions values ('$(person 1)', '$(person 1)', 'old', null), ('$(person 2)', '$(person 2)', 'old', null);
  insert into market.moderators values ('$(person 1)'), ('$(person 2)')"
sessions() { sql "select coalesce(string_agg(right(user_id::text, 1) || current_token_hash || case when revoked_at is null then '' else '-ended' end, ' ' order by user_id), '') from identity.user_sessions"; }
erased() { sql "select coalesce(string_agg(right(user_id::text, 1), ' ' order by user_id), '') from identity.erased_accounts"; }
moderators() { sql "select coalesce(string_agg(right(user_id::text, 1), ' ' order by user_id), '') from market.moderators"; }
seed
run sh /scripts/backup.sh once >/dev/null
dump=$(run sh -c 'ls /backups/db/*.dump')
sql "delete from identity.email_accounts where email = '2'; delete from identity.user_sessions where user_id = '$(person 2)';
  delete from market.moderators; insert into identity.erased_accounts values ('$(person 2)');
  update identity.user_sessions set current_token_hash = 'new', revoked_at = now();
  insert into identity.email_accounts values ('3', '$(person 3)'); insert into identity.user_sessions values ('$(person 3)', '$(person 3)', 'new', null)"
sleep 1 # The replaced database is named after the second.
expect "a dump from before a deletion is restored" ok "$(result run sh /scripts/backup.sh restore "$dump")"
expect "nothing went wrong on the way" 0 "$(grep -c WARNING /tmp/backup-test.log)"
expect "the API learns whose account to delete again" 2 "$(erased)"
expect "a signed-out device stays signed out" "1new-ended 2old" "$(sessions)"
expect "a removed moderator stays removed" 2 "$(moderators)"

# A new server: its database knows nobody, but the list came along with the dump.
sql "truncate identity.email_accounts, identity.user_sessions, identity.erased_accounts, market.moderators"
sleep 1 # The replaced database is named after the second.
expect "a dump is restored on a new server" ok "$(result run sh /scripts/backup.sh restore "$dump")"
expect "with its sign-ins" "1old 2old" "$(sessions)"
expect "and its moderators" "1 2" "$(moderators)"
expect "and the deleted accounts of the list" 2 "$(erased)"

# A dump of a release without the table: the list waits for the migrations.
sql "drop table identity.erased_accounts"
run sh /scripts/backup.sh once >/dev/null
dump=$(run sh -c 'ls /backups/db/*.dump | tail -n 1')
sleep 1 # The replaced database is named after the second.
expect "a dump without the table is restored" ok "$(result run sh /scripts/backup.sh restore "$dump")"
sql "create table identity.erased_accounts (user_id uuid primary key)"
run sh /scripts/backup.sh once >/dev/null
expect "and the list arrives after the migrations" 2 "$(erased)"

exit $failed
