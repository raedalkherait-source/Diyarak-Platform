#!/usr/bin/env bash
# Tests deploy/configure.sh in a copy of its files, with a stand-in for the check at its end. Docker reads the result.
set -euo pipefail

here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d)
trap 'rm -r "$work"' EXIT
mkdir -p "$work/deploy"
cp "$here"/{setup.sh,configure.sh,.env.example,api.env.example} "$work/deploy/"
# Only the part that creates the files; the check of a server has its own test.
sed -i '/^for file in /,$d' "$work/deploy/setup.sh"
echo 'echo checked' >> "$work/deploy/setup.sh"
cd "$work"
failed=0
ok() { if [ "$2" = "$3" ]; then echo "ok      $1"; else echo "FAILED  $1: '$2' and not '$3'"; failed=1; fi; }
run() { status=0; output=$(bash deploy/configure.sh 2>&1) || status=$?; }
# read_by_docker <file> <key>: as the containers get it. Docker doubles each $ only when it prints them.
read_by_docker() {
  printf 'services:\n  x:\n    image: x\n    env_file: %s\n' "$PWD/$1" > "$work/compose.yaml"
  docker compose -f "$work/compose.yaml" config --format json | python3 -c 'import json, sys; print(json.load(sys.stdin)["services"]["x"]["environment"].get(sys.argv[1], "(none)").replace("$$", "$"))' "$2"
}
api() { read_by_docker deploy/api.env "$1"; }

secret='a$HOME#b"c\d%s&e1234'
bank='حوّل إلى الحساب 12345 # باسم "ديارك" بمبلغ 500 $USD ثم أدخل الرقم'
run <<END
not-an-address
ops@diyarak.example
not-an-address
admin@diyarak.example
site@diyarak.example
https://mail.example
mail.diyarak.example
25
465
short
$secret
many
500
5
50
نعم
abc
750

$bank
it's not allowed here
أرسل إلى الرقم 0944123456
-
END
ok "every question is answered" "$status" 0
ok "the check follows" "${output##*$'\n'}" checked
ok "the address" "$(read_by_docker deploy/.env ACME_EMAIL)" ops@diyarak.example
ok "the administrator" "$(api Moderation__ModeratorEmails__0)" admin@diyarak.example
ok "the mail server" "$(api Messaging__Email__Host) $(api Messaging__Email__Port) $(api Messaging__Email__Security)" "mail.diyarak.example 465 Tls"
ok "the mailbox" "$(api Messaging__Email__From) $(api Messaging__Email__Username) $(api Messaging__Email__FromName)" "site@diyarak.example site@diyarak.example ديارك"
ok "what the mailbox may send" "$(api Messaging__Email__DailyLimit) $(api Messaging__Email__HourlyLimit)" "500 50"
ok "a secret with every kind of sign" "$(api Messaging__Email__Password)" "$secret"
[[ "$output" != *"$secret"* ]] && ok "the secret is not shown" 1 1 || ok "the secret is not shown" 0 1
ok "new publishers are reviewed" "$(api Moderation__ReviewBeforePublication)" NewPublishers
ok "a new price, and one that stays" "$(api Payments__Products__FeaturedListing7Days__Amount) $(api Payments__Products__FeaturedListing30Days__Amount)" "750 1500"
ok "what payers read" "$(api Payments__Methods__BankTransfer)" "$bank"
ok "a method that is not used is gone" "$(api Payments__Methods__MtnCash)" "(none)"
ok "nobody else reads the files" "$(stat -c %a deploy/.env deploy/api.env | sort -u)" 600
ok "nothing else has changed" "$(api ListingExpiry__AfterDays) $(api Authentication__Email__Enabled)" "60 true"
ok "no file is left behind" "$(find deploy -name '*.env.*' ! -name '*.example' | wc -l)" 0

before=$(cat deploy/.env deploy/api.env)
run <<< $'\n\n\n\n\n\n\n\n\n\n\n\n\n\n'
[ "$(cat deploy/.env deploy/api.env)" = "$before" ] && same=yes || same=no
ok "Enter keeps everything" "$status $same" "0 yes"

run <<END
new@diyarak.example
END
ok "answers may stop half-way" "$status" 1
ok "and the first is kept" "$(read_by_docker deploy/.env ACME_EMAIL)" new@diyarak.example
exit "$failed"
