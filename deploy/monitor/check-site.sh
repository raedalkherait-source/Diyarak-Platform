#!/usr/bin/env bash
# Checks the site as a visitor reaches it, and prints one line per problem; nothing when all is well.
# Usage: check-site.sh PORTAL_DOMAIN API_DOMAIN
set -uo pipefail

portal=$1
api=$2
# The API records when it last heard from the monitor, so that the review panel tells when it has stopped (ADR-0305).
agent=diyarak-site-monitor
# An update restarts the containers, which takes less than three attempts do.
attempts=${CHECK_ATTEMPTS:-4}
pause=${CHECK_PAUSE_SECONDS:-30}
# Caddy renews a certificate 30 days before it ends.
certificate_days=14

answers() {
  local status
  for ((attempt = 1; attempt <= attempts; attempt++)); do
    ((attempt == 1)) || sleep "$pause"
    status=$(curl --silent --user-agent "$agent" --output /dev/null --write-out '%{http_code}' --max-time 20 "$1")
    [ "$status" = 200 ] && return 0
  done
  return 1
}

certificate_lasts() {
  local host=${1%%:*} address=$1 certificate
  [ "$host" = "$address" ] && address="$host:443"
  certificate=$(timeout 20 openssl s_client -connect "$address" -servername "$host" < /dev/null 2> /dev/null)
  # A certificate that cannot be read is no news: the site did answer over HTTPS.
  openssl x509 -noout <<< "$certificate" 2> /dev/null || return 0
  openssl x509 -noout -checkend $((certificate_days * 86400)) <<< "$certificate" > /dev/null
}

check() {
  local domain=$1 path=$2 down=$3
  if ! answers "https://$domain$path"; then
    echo "- $down"
    return 1
  elif ! certificate_lasts "$domain"; then
    echo "- شهادة الأمان للنطاق \`$domain\` تنتهي خلال أقل من $certificate_days يوماً ولم تتجدد."
  fi
}

# The portal answers this address on its own, so it tells the portal and the API apart.
check "$portal" /api/health "الموقع \`$portal\` لا يفتح."
# Ready means that the API reaches its database.
check "$api" /health/ready "الـAPI على \`$api\` لا يعمل أو لا يصل إلى قاعدة البيانات، فلا تظهر الإعلانات." || exit 0
# Nobody can sign in without a code, so the review panel cannot tell the owner (ADR-0303). A server whose version does not know
# this address answers 404, which is no problem.
[ "$(curl --silent --user-agent "$agent" --output /dev/null --write-out '%{http_code}' --max-time 20 "https://$api/health/sign-in")" != 503 ] ||
  echo "- رموز الدخول لا تُرسل، فلا يستطيع أحد الدخول إلى حسابه. اعرف السبب على الخادم: \`bash deploy/test-email.sh\`"
