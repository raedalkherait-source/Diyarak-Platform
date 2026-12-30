#!/usr/bin/env bash
# Tests deploy/setup.sh in a copy of its files, with stand-ins for docker, the names and the ports.
set -euo pipefail

here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d)
trap 'rm -r "$work"' EXIT
mkdir -p "$work/bin" "$work/site/deploy"
cp "$here"/{setup.sh,.env.example,api.env.example,compose.production.yaml} "$work/site/deploy/"
cd "$work/site"
failed=0

stand_in() { printf '#!/bin/sh\n%s\n' "$2" > "$work/bin/$1"; chmod +x "$work/bin/$1"; }
stand_in docker '[ ! -e "$WORK/docker-off" ]'
stand_in getent '[ -e "$WORK/no-names" ] || echo "203.0.113.7 STREAM $2"'
stand_in hostname 'echo "203.0.113.7 172.17.0.1"'
stand_in ss '[ ! -e "$WORK/port-used" ] || echo LISTEN'
stand_in df 'printf "head\nx 90000 1 50000 1%% /\n"'
echo "MemTotal: 4000000 kB" > "$work/memory"
export WORK="$work" MEMINFO="$work/memory" PATH="$work/bin:$PATH"

run() { status=0; output=$(bash deploy/setup.sh 2>&1) || status=$?; }
# expect <what> <status> <text that is there>
expect() {
  if [ "$status" = "$2" ] && [[ "$output" == *"$3"* ]]; then echo "ok      $1"; return; fi
  echo "FAILED  $1: ended with $status, and said:"
  echo "$output"
  failed=1
}
set_value() { grep -v "^$2=" "$1" > "$1.x"; printf '%s=%s\n' "$2" "$3" >> "$1.x"; cat "$1.x" > "$1"; rm "$1.x"; }
# broken <what> <file> <key> <value> <text>: one wrong value, and it is right again afterwards.
broken() {
  cp -p "$2" "$work/kept"
  set_value "$2" "$3" "$4"
  run
  expect "$1" 1 "$5"
  [[ "$output" == *"بقي ما يجب إصلاحه: 1."* ]] || { echo "FAILED  $1: more than one error"; echo "$output"; failed=1; }
  cp -p "$work/kept" "$2"
}

run
expect "a new server gets its files" 1 "أُنشئ deploy/api.env"
for left in ACME_EMAIL Messaging__Email__Host Messaging__Email__From Messaging__Email__Username Messaging__Email__Password Moderation__ModeratorEmails__0 \
  Payments__Methods__BankTransfer Payments__Methods__SyriatelCash; do
  expect "the example is not taken for a value: $left" 1 "✗ $left"
done
[ "$(stat -c %a deploy/.env deploy/api.env | sort -u)" = 600 ] || { echo "FAILED  others can read the files"; failed=1; }
password=$(sed -n 's/^POSTGRES_PASSWORD=//p' deploy/.env)
key=$(sed -n 's/^Authentication__Email__SigningKey=//p' deploy/api.env)
[ "${#password}" = 44 ] && [ "${#key}" = 44 ] && [ "$password" != "$key" ] || { echo "FAILED  the secrets"; failed=1; }
[[ "$output" != *"$password"* && "$output" != *"$key"* ]] || { echo "FAILED  a secret was printed"; failed=1; }

set_value deploy/.env ACME_EMAIL ops@diyarak.example
set_value deploy/api.env Messaging__Email__Host mail.test
set_value deploy/api.env Messaging__Email__From site@diyarak.example
set_value deploy/api.env Messaging__Email__Username site@diyarak.example
set_value deploy/api.env Messaging__Email__Password password-of-the-mailbox
set_value deploy/api.env Moderation__ModeratorEmails__0 ops@diyarak.example
set_value deploy/api.env Payments__Methods__BankTransfer "حوّل إلى الحساب 12345"
set_value deploy/api.env Payments__Methods__SyriatelCash "أرسل إلى الرقم 0900000000"
run
expect "listings that nobody looks at are only a warning" 0 "! كل إعلان يُنشر فوراً"
expect "the prices of the example are only a warning" 0 "! Payments__Products__FeaturedListing30Days__Amount"
set_value deploy/api.env Moderation__ReviewBeforePublication NewPublishers
set_value deploy/api.env Payments__Products__FeaturedListing7Days__Amount 700
set_value deploy/api.env Payments__Products__FeaturedListing30Days__Amount 2000
before=$(cat deploy/.env deploy/api.env | sha256sum)
run
expect "a server that is ready" 0 "bash deploy/start.sh"
[[ "$output" != *"! "* ]] || { echo "FAILED  a warning on a server that is ready"; echo "$output"; failed=1; }
[ "$before" = "$(cat deploy/.env deploy/api.env | sha256sum)" ] || { echo "FAILED  it changed files that were there"; failed=1; }
[[ "$output" != *password-of-the-mailbox* ]] || { echo "FAILED  the password was printed"; failed=1; }

broken "a domain with https" deploy/.env API_DOMAIN https://api.diyarak.app "✗ API_DOMAIN"
broken "a password that breaks the connection" deploy/.env POSTGRES_PASSWORD 'abc;def$ghi jklmnopq' "رمز يفسد"
broken "a short signing key" deploy/api.env Authentication__Email__SigningKey c2hvcnQ= "SigningKey"
broken "an issuer of another domain" deploy/api.env Authentication__Email__Issuer https://api.other.app "✗ Authentication__Email__Issuer"
broken "notices that lead elsewhere" deploy/api.env OwnerNotices__PortalUrl http://diyarak.app "✗ OwnerNotices__PortalUrl"
broken "reminders that lead elsewhere" deploy/api.env ModeratorReminders__PortalUrl https://other.app "✗ ModeratorReminders__PortalUrl"
broken "a moderator without an address" deploy/api.env Moderation__ModeratorEmails__0 0900000000 "بريد المشرف"
broken "a port that does not go with its security" deploy/api.env Messaging__Email__Port 465 "لا يتفقان"
broken "a daily limit that is no number" deploy/api.env Messaging__Email__DailyLimit many "✗ Messaging__Email__DailyLimit"
broken "an hourly limit that is too low" deploy/api.env Messaging__Email__HourlyLimit 5 "✗ Messaging__Email__HourlyLimit"
broken "a mail server with https" deploy/api.env Messaging__Email__Host https://mail.test "✗ Messaging__Email__Host"
broken "a sender without an address" deploy/api.env Messaging__Email__From Diyarak "✗ Messaging__Email__From"
broken "a review the API does not know" deploy/api.env Moderation__ReviewBeforePublication New "✗ Moderation__ReviewBeforePublication"
broken "a way to pay left open" deploy/api.env Payments__Methods__MtnCash "أرسل إلى <number>" "Payments__Methods__MtnCash"

offsite() { set_value deploy/.env OFFSITE_REPOSITORY s3:https://storage.example/copies; set_value deploy/.env OFFSITE_ACCESS_KEY id
  set_value deploy/.env OFFSITE_SECRET_KEY key-of-the-storage; set_value deploy/.env OFFSITE_PASSWORD "$password"; set_value deploy/.env COMPOSE_PROFILES offsite; }
cp -p deploy/.env "$work/without"
offsite; run; expect "copies outside the server come with a word about their password" 0 "! احفظ OFFSITE_PASSWORD"
[[ "$output" != *"$password"* && "$output" != *key-of-the-storage* ]] || { echo "FAILED  a secret of the copies was printed"; failed=1; }
broken "copies that go nowhere" deploy/.env OFFSITE_REPOSITORY storage.example "✗ OFFSITE_REPOSITORY"
broken "copies without a key" deploy/.env OFFSITE_SECRET_KEY "" "✗ OFFSITE_SECRET_KEY"
broken "copies with a short password" deploy/.env OFFSITE_PASSWORD short "✗ OFFSITE_PASSWORD"
broken "copies that were not turned on" deploy/.env COMPOSE_PROFILES "" "COMPOSE_PROFILES=offsite"
cp -p "$work/without" deploy/.env

grep -v Moderation__ deploy/api.env > "$work/none"; cp -p deploy/api.env "$work/kept"; cat "$work/none" > deploy/api.env; run
expect "no moderator at all" 1 "لا يوجد بريد مشرف"; cp -p "$work/kept" deploy/api.env

chmod 644 deploy/api.env; run; expect "a file that others can read" 1 "chmod 600 deploy/api.env"; chmod 600 deploy/api.env
touch "$work/port-used"; run; expect "a port in use" 1 "المنفذ 443"; rm "$work/port-used"
touch "$work/no-names"; run; expect "names that lead nowhere" 1 "www.diyarak.app لا يشير"; rm "$work/no-names"
touch "$work/docker-off"; run; expect "docker does not run" 1 "Docker لا يستجيب"; rm "$work/docker-off"
echo "MemTotal: 1000000 kB" > "$work/memory"; run; expect "little memory is only a warning" 0 "! ذاكرة الخادم 976 MB"
stand_in hostname 'echo 10.0.0.5'; run; expect "an address the server does not know is only a warning" 0 "تأكد أنه عنوانه العام"

exit "$failed"
