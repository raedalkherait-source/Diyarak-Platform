#!/usr/bin/env bash
# Installs the production stack with the commands of docs/runbooks/launch.md and visits it, then goes through
# what docs/runbooks/production-deployment.md says about updates and backups. For CI only: it writes deploy/.env and
# deploy/api.env (ADR-0171, ADR-0286).
set -euo pipefail
cd "$(dirname "$0")/.."

[ "${CI:-}" = true ] || { echo "Only for CI: this would replace the settings of a real server."; exit 1; }
for file in deploy/.env deploy/api.env; do
  [ ! -e "$file" ] || { echo "$file exists already."; exit 1; }
done

# Some of GitHub's machines have a program of their own on port 443 of 127.0.0.2.
ports=$(mktemp)
cat > "$ports" <<YAML
services:
  caddy:
    ports: !override ["127.0.0.1:80:80", "127.0.0.1:443:443"]
YAML
compose() { docker compose -f deploy/compose.production.yaml -f "$ports" --env-file deploy/.env "$@"; }

finish() {
  local status=$?
  if [ "$status" != 0 ]; then
    compose ps --all || true
    compose logs --tail 40 || true
  fi
  compose down --volumes || true
  rm -f deploy/.env deploy/api.env
  exit "$status"
}
trap finish EXIT

# A clone on main, as a server has it, with the ports as above. Committed, since an update refuses files that were changed.
clone=$(mktemp -d)
server=$clone/server
git clone -q --bare . "$clone/github"
git -C "$clone/github" branch -f main HEAD
git clone -q --branch main "$clone/github" "$server"
sed -i 's|ports: \["80:80", .*|ports: ["127.0.0.1:80:80", "127.0.0.1:443:443"]|' "$server/deploy/compose.production.yaml"
git -C "$server" -c user.name=ci -c user.email=ci@diyarak.example commit -qam "Ports of the test"
git -C "$server" push -q origin main

# The questions (ADR-0284): two addresses, the mailbox with its server, port, password and two limits, review, two prices, three ways to pay. The check
# that follows them says that the rest is still to be done.
printf '%s\n' ops@diyarak.example admin@diyarak.example site@diyarak.example mail.invalid 587 ci-only-password 500 50 نعم "" "" "حوّل إلى الحساب 12345" - "" | bash "$server/deploy/configure.sh" || true
# What this owner writes by hand: names for which Caddy issues its own certificates.
sed -i -e 's|=diyarak.app$|=diyarak.localhost|' -e 's|=api.diyarak.app$|=api.diyarak.localhost|' "$server/deploy/.env"
sed -i -e 's|https://api.diyarak.app$|https://api.diyarak.localhost|' -e 's|https://diyarak.app$|https://diyarak.localhost|' "$server/deploy/api.env"
cp "$server/deploy/.env" "$server/deploy/api.env" deploy/
echo "127.0.0.1 diyarak.localhost www.diyarak.localhost api.diyarak.localhost" | sudo tee -a /etc/hosts > /dev/null

# One command starts it (ADR-0285). Nobody trusts the certificates of Caddy here, and the program on 127.0.0.2 is not in the way.
aside=$(mktemp -d)
echo insecure > "$aside/.curlrc"
printf '#!/bin/sh\n' > "$aside/ss"
chmod +x "$aside/ss"
CURL_HOME=$aside PATH=$aside:$PATH bash "$server/deploy/start.sh"

# visit <address> <expected status> <expected text>
visit() {
  local answer="" i
  for i in $(seq 30); do
    answer=$(curl -sk --max-time 10 --write-out '\n%{http_code}' "$1" || true)
    if [ "${answer##*$'\n'}" = "$2" ] && [[ "$answer" == *"$3"* ]]; then
      echo "ok: $1"
      return
    fi
    sleep 2
  done
  echo "$1 did not answer with $2 and \"$3\", but with:"
  echo "${answer: -600}"
  return 1
}

visit https://api.diyarak.localhost/health/ready 200 ""
visit https://diyarak.localhost/ 200 "ديارك"
# From the database, through the API.
visit https://diyarak.localhost/search 200 "</html>"
visit https://www.diyarak.localhost/faq 301 ""

# The first start counts as an update, and so does each update, for the reminder in the review panel (ADR-0304).
recorded() { compose exec -T backup psql -qtA -v ON_ERROR_STOP=1 -c "SELECT due_at > now() + interval '39 days' FROM market.backup_states WHERE kind = 'update'"; }
[ "$(recorded)" = t ] || { echo "The first start was not recorded as an update."; exit 1; }
compose exec -T backup psql -q -v ON_ERROR_STOP=1 -c "UPDATE market.backup_states SET succeeded_at = now() - interval '50 days', due_at = now() - interval '10 days' WHERE kind = 'update'"

# The API records the visits of the monitor outside the server, for the review panel (ADR-0305).
visit https://api.diyarak.localhost/health/live 200 ""
curl -sk --max-time 10 --output /dev/null --user-agent diyarak-site-monitor https://api.diyarak.localhost/health/sign-in
[ "$(compose exec -T backup psql -qtA -v ON_ERROR_STOP=1 -c "SELECT due_at > now() + interval '5 hours' FROM market.backup_states WHERE kind = 'monitor'")" = t ] ||
  { echo "The visit of the monitor was not recorded."; exit 1; }
echo "ok: the visit of the monitor is recorded"

# The message that the owner tries first (ADR-0266). The provider of the example does not exist.
! trial=$(bash deploy/test-email.sh 2>&1) || { echo "A message was sent to nobody."; exit 1; }
[[ "$trial" == *"لا يوجد خادم بالاسم mail.invalid"* ]] || { echo "$trial"; exit 1; }
echo "ok: a message that cannot be sent says why"

# An update (section 4, ADR-0263).
bash "$server/deploy/update.sh"
visit https://diyarak.localhost/search 200 "</html>"
[ "$(recorded)" = t ] || { echo "The update was not recorded."; exit 1; }
echo "ok: the first start and the update are recorded for the reminder"
# A release that does not start. The site goes back by itself, and the next update is taken (ADR-0309).
git clone -q --branch main "$clone/github" "$clone/writer"
release() { git -C "$clone/writer" -c user.name=ci -c user.email=ci@diyarak.example commit -qam "$1"; git -C "$clone/writer" push -q origin main; }
good=$(git -C "$server" rev-parse HEAD)
sed -i 's|^ENTRYPOINT .*Diyarak.Api.dll.*|ENTRYPOINT ["dotnet", "Missing.dll"]|' "$clone/writer/deploy/Dockerfile.api"
release "A release that does not start"
! taken=$(bash "$server/deploy/update.sh" 2>&1) || { echo "A release that does not start was accepted."; exit 1; }
echo "$taken"
[[ "$taken" == *"ورجع الموقع كما كان ويعمل الآن"* ]] && [ "$(git -C "$server" rev-parse HEAD)" = "$good" ] || { echo "The site did not go back."; exit 1; }
grep -q "Missing.dll" "$server/deploy/failed-update.log" || { echo "The reason was not kept:"; cat "$server/deploy/failed-update.log"; exit 1; }
visit https://api.diyarak.localhost/health/ready 200 ""
visit https://diyarak.localhost/search 200 "</html>"
git -C "$clone/writer" checkout -q "$good" -- deploy/Dockerfile.api
release "And its correction"
bash "$server/deploy/update.sh"
visit https://api.diyarak.localhost/health/ready 200 ""
echo "ok: a release that does not start is taken back, and its correction is not"
compose up -d
rm -rf "$clone"

# Backups and what the guide says about using them (section 6), with two accounts and a photo (ADR-0262).
sql() { compose exec -T backup psql -qtA -v ON_ERROR_STOP=1 -c "$1"; }
person() { echo "00000000-0000-0000-0000-00000000000$1"; }
people() { sql "SELECT coalesce(string_agg(email, ' ' ORDER BY email), '') FROM identity.email_accounts"; }
photo() { docker run --rm -v diyarak_media:/media public.ecr.aws/docker/library/postgres:17-alpine sh -c 'cat /media/listings/one.jpg 2> /dev/null || echo none'; }
migrated() { docker inspect --format '{{.State.StartedAt}}' "$(compose ps --all --quiet migrations)"; }
# expect <what> <expected> <command...>: also a little later, as the API deletes returned accounts right after its start.
expect() {
  local what=$1 expected=$2 actual="" i
  shift 2
  for i in $(seq 15); do
    actual=$("$@")
    [ "$actual" != "$expected" ] || { echo "ok: $what"; return; }
    sleep 2
  done
  echo "$what: expected '$expected', got '$actual'"
  return 1
}
sql "INSERT INTO identity.email_accounts VALUES ('user1@diyarak.example', '$(person 1)', now()), ('user2@diyarak.example', '$(person 2)', now())"
docker run --rm -v diyarak_media:/media public.ecr.aws/docker/library/postgres:17-alpine sh -c 'mkdir -p /media/listings && echo photo > /media/listings/one.jpg'
compose exec -T backup sh /scripts/backup.sh once
# The container does this itself once a week (ADR-0308).
compose exec -T backup sh /scripts/backup.sh verify
[ "$(sql "SELECT succeeded_at > now() - interval '5 minutes' FROM market.backup_states WHERE kind = 'verify'")" = t ] ||
  { echo "The restored backup was not recorded."; exit 1; }
echo "ok: the backup can be restored, and that is recorded"
dump=$(compose exec -T backup sh -c 'ls /backups/db/*.dump | tail -n 1')

# Somebody leaves and somebody comes after the backup. Then it is restored on the same server.
sql "DELETE FROM identity.email_accounts WHERE user_id = '$(person 2)'; INSERT INTO identity.erased_accounts VALUES ('$(person 2)');
  INSERT INTO identity.email_accounts VALUES ('user3@diyarak.example', '$(person 3)', now())"
before=$(migrated)
compose stop api portal
compose exec -T backup sh /scripts/backup.sh restore "$dump"
compose up -d
expect "the backup is back, without the account that was deleted after it" "user1@diyarak.example" people
[ "$(migrated)" != "$before" ] || { echo "The migrations did not run after the restore."; exit 1; }
visit https://diyarak.localhost/search 200 "</html>"

# The server is lost, and a new one gets the file that was kept elsewhere. Its database has another password.
sleep 1
backup=$(mktemp)
bash deploy/save-backup.sh "$backup"
compose down --volumes
sed -i "s|^POSTGRES_PASSWORD=.*|POSTGRES_PASSWORD=$(openssl rand -hex 24)|" deploy/.env
compose up -d
head -c 5000 "$backup" > "$backup.cut"
! bash deploy/restore-server.sh "$backup.cut" || { echo "A file that was cut off was accepted."; exit 1; }
expect "a new server knows nobody" "" people
sql "INSERT INTO identity.email_accounts VALUES ('user4@diyarak.example', '$(person 4)', now())"
! bash deploy/restore-server.sh "$backup" || { echo "A server with accounts was overwritten."; exit 1; }
expect "a server with accounts is left alone" "user4@diyarak.example" people
bash deploy/restore-server.sh "$backup" replace
expect "the accounts are on the new server" "user1@diyarak.example" people
expect "and the photo" photo photo
visit https://api.diyarak.localhost/health/ready 200 ""
visit https://diyarak.localhost/search 200 "</html>"
rm "$backup" "$backup.cut"
echo "node $(compose exec -T portal node --version), $(compose exec -T postgres postgres --version), caddy $(compose exec -T caddy caddy version)"
