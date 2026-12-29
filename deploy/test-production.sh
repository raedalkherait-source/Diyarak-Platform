#!/usr/bin/env bash
# Installs the production stack with the commands of docs/runbooks/production-deployment.md and
# visits it. For CI only: it writes deploy/.env and deploy/api.env (ADR-0171).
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

# Caddy issues its own certificates for names under localhost.
# The files and their secrets come from setup.sh, which says that the rest is still to be filled in (ADR-0187).
bash deploy/setup.sh || true
sed -i -e 's|=diyarak.app$|=diyarak.localhost|' -e 's|=api.diyarak.app$|=api.diyarak.localhost|' \
  -e 's|^ACME_EMAIL=$|ACME_EMAIL=ops@diyarak.example|' deploy/.env
sed -i -e 's|^Messaging__Sms__Http__ApiKey=$|Messaging__Sms__Http__ApiKey=ci-only|' \
  -e 's|+9639XXXXXXXX|+963900000000|' deploy/api.env

compose pull --ignore-buildable
compose build --pull
compose up -d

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

# The message that the owner tries first (ADR-0266). The provider of the example does not exist.
! trial=$(bash deploy/test-sms.sh 2>&1) || { echo "A message was sent to nobody."; exit 1; }
[[ "$trial" == *"لا يوجد خادم بالاسم sms-provider.example"* ]] || { echo "$trial"; exit 1; }
echo "ok: a message that cannot be sent says why"

# The owner's own check, with the names from deploy/.env. Nobody trusts the certificates of Caddy here (ADR-0250).
settings=$(mktemp -d)
echo insecure > "$settings/.curlrc"
CURL_HOME=$settings bash deploy/check-live.sh

# An update (section 4), in a clone on main, as a server has it (ADR-0263).
clone=$(mktemp -d)
git clone -q --bare . "$clone/github"
git -C "$clone/github" branch -f main HEAD
git clone -q --branch main "$clone/github" "$clone/server"
# The ports as above. Committed, since an update refuses files that were changed.
sed -i 's|ports: \["80:80", .*|ports: ["127.0.0.1:80:80", "127.0.0.1:443:443"]|' "$clone/server/deploy/compose.production.yaml"
git -C "$clone/server" -c user.name=ci -c user.email=ci@diyarak.example commit -qam "Ports of the test"
git -C "$clone/server" push -q origin main
cp deploy/.env deploy/api.env "$clone/server/deploy/"
bash "$clone/server/deploy/update.sh"
visit https://diyarak.localhost/search 200 "</html>"
compose up -d
rm -rf "$clone"

# Backups and what the guide says about using them (section 6), with two accounts and a photo (ADR-0262).
sql() { compose exec -T backup psql -qtA -v ON_ERROR_STOP=1 -c "$1"; }
person() { echo "00000000-0000-0000-0000-00000000000$1"; }
people() { sql "SELECT coalesce(string_agg(phone_number, ' ' ORDER BY phone_number), '') FROM identity.phone_accounts"; }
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
sql "INSERT INTO identity.phone_accounts VALUES ('+963900000001', '$(person 1)', now()), ('+963900000002', '$(person 2)', now())"
docker run --rm -v diyarak_media:/media public.ecr.aws/docker/library/postgres:17-alpine sh -c 'mkdir -p /media/listings && echo photo > /media/listings/one.jpg'
compose exec -T backup sh /scripts/backup.sh once
dump=$(compose exec -T backup sh -c 'ls /backups/db/*.dump | tail -n 1')

# Somebody leaves and somebody comes after the backup. Then it is restored on the same server.
sql "DELETE FROM identity.phone_accounts WHERE user_id = '$(person 2)'; INSERT INTO identity.erased_accounts VALUES ('$(person 2)');
  INSERT INTO identity.phone_accounts VALUES ('+963900000003', '$(person 3)', now())"
before=$(migrated)
compose stop api portal
compose exec -T backup sh /scripts/backup.sh restore "$dump"
compose up -d
expect "the backup is back, without the account that was deleted after it" "+963900000001" people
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
sql "INSERT INTO identity.phone_accounts VALUES ('+963900000004', '$(person 4)', now())"
! bash deploy/restore-server.sh "$backup" || { echo "A server with accounts was overwritten."; exit 1; }
expect "a server with accounts is left alone" "+963900000004" people
bash deploy/restore-server.sh "$backup" replace
expect "the accounts are on the new server" "+963900000001" people
expect "and the photo" photo photo
visit https://api.diyarak.localhost/health/ready 200 ""
visit https://diyarak.localhost/search 200 "</html>"
rm "$backup" "$backup.cut"
echo "node $(compose exec -T portal node --version), $(compose exec -T postgres postgres --version), caddy $(compose exec -T caddy caddy version)"
