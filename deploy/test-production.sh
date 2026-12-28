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

# The owner's own check, with the names from deploy/.env. Nobody trusts the certificates of Caddy here (ADR-0250).
settings=$(mktemp -d)
echo insecure > "$settings/.curlrc"
CURL_HOME=$settings bash deploy/check-live.sh

compose exec -T backup sh /scripts/backup.sh once
compose exec -T backup ls /backups/db
echo "node $(compose exec -T portal node --version), $(compose exec -T postgres postgres --version), caddy $(compose exec -T caddy caddy version)"
