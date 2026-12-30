#!/usr/bin/env bash
# Visits the platform on its real addresses after the first start, and says what is wrong and where to look (ADR-0250).
# Usage: check-live.sh [PORTAL_DOMAIN API_DOMAIN]; without them those in deploy/.env. Changes nothing, needs only curl,
# and runs on the server or on any other computer. Ends with 1 while something has to be put right.
set -uo pipefail
cd "$(dirname "$0")/.."

# value <key>
value() {
  local line
  line=$(grep -E "^$1=" deploy/.env 2> /dev/null | tail -n 1)
  line=${line#*=}
  printf '%s' "${line//[\"\']/}"
}
portal=${1:-$(value PORTAL_DOMAIN)}
api=${2:-$(value API_DOMAIN)}
if [ -z "$portal" ] || [ -z "$api" ]; then
  echo "اكتب النطاقين: bash deploy/check-live.sh diyarak.app api.diyarak.app"
  exit 1
fi
command -v curl > /dev/null || { echo "✗ البرنامج curl غير موجود. ثبّته ثم أعد هذا الأمر."; exit 1; }

compose="docker compose -f deploy/compose.production.yaml --env-file deploy/.env"
errors=0
ok() { echo "✓ $1"; }
error() { echo "✗ $1"; errors=$((errors + 1)); }

# visit <address>: sets status, location and body. Fails when no answer came, after saying why.
visit() {
  local answer result name=${1#*://}
  name=${name%%/*}
  answer=$(curl --silent --max-time 20 --write-out '\n%{http_code} %{redirect_url}' "$1")
  result=$?
  read -r status location <<< "${answer##*$'\n'}"
  body=${answer%$'\n'*}
  case $result in
    0) return 0 ;;
    6) error "النطاق $name لا يشير إلى أي خادم. أضف سجله عند مسجّل النطاق (القسم 2 من الدليل). إن أضفته الآن فقد يحتاج ساعات ليصل." ;;
    7) error "الخادم الذي يشير إليه $name يرفض الاتصال. تأكد أن المنصة تعمل: $compose ps" ;;
    28) error "لا رد من $name خلال 20 ثانية. تأكد أن سجل النطاق فيه عنوان خادمك، وأن جدار الحماية يفتح المنفذين 80 و443." ;;
    35) error "الخادم رد على $name دون شهادة أمان. يطلبها Caddy بعد أن يشير النطاق إلى الخادم، فانتظر دقائق ثم أعد. إن بقي ذلك فالسبب هنا: $compose logs --tail 50 caddy" ;;
    51 | 60) error "شهادة الأمان على $name ليست له أو لا يثق بها المتصفح. قد يشير النطاق إلى خادم آخر. راجع سجل النطاق، ثم: $compose logs --tail 50 caddy" ;;
    *) error "انقطع الاتصال مع $name (رمز curl: $result). أعد الأمر، ثم راجع: $compose logs --tail 50 caddy" ;;
  esac
  return 1
}

echo "الموقع $portal"
if visit "https://$portal/api/health"; then
  if [ "$status" != 200 ]; then
    error "رد $portal بالرمز $status، فالموقع لا يعمل خلف Caddy. راجع: $compose logs --tail 50 portal"
  else
    ok "يفتح بشهادة أمان صالحة."
    if visit "https://$portal/"; then
      if [ "$status" = 200 ] && [[ "$body" == *ديارك* ]]; then ok "الصفحة الرئيسية تظهر."
      else error "الصفحة الرئيسية ردت بالرمز $status أو ليست صفحة ديارك."; fi
    fi
    # Search engines and shared links follow this address.
    if visit "https://$portal/robots.txt"; then
      if [[ "$body" == *"https://$portal/sitemap.xml"* ]]; then ok "الروابط لمحركات البحث تحمل النطاق الصحيح."
      else error "روابط الموقع لمحركات البحث لا تحمل النطاق $portal. راجع PORTAL_DOMAIN في deploy/.env ثم أعد تشغيل المنصة."; fi
    fi
    if visit "https://$portal/sitemap.xml"; then
      if [ "$status" = 200 ] && [[ "$body" == *"https://$portal"* ]]; then ok "خريطة الموقع جاهزة: https://$portal/sitemap.xml"
      else error "خريطة الموقع ردت بالرمز $status. راجع: $compose logs --tail 50 portal"; fi
    fi
  fi
  if visit "http://$portal/"; then
    if [[ "$status" == 30? && "$location" == "https://$portal/"* ]]; then ok "العنوان بلا https يحوّل إليه."
    else error "http://$portal لا يحوّل إلى https. قد يستخدم المنفذ 80 برنامج آخر على الخادم."; fi
  fi
fi

echo "العنوان www.$portal"
if visit "https://www.$portal/"; then
  if [[ "$status" == 30? && "$location" == "https://$portal/"* ]]; then ok "يحوّل إلى $portal."
  else error "www.$portal لا يحوّل إلى $portal، بل رد بالرمز $status. قد يشير إلى خادم آخر."; fi
fi

echo "الـAPI على $api"
if visit "https://$api/health/ready"; then
  if [ "$status" = 200 ]; then ok "يعمل ويصل إلى قاعدة البيانات."
  else error "رد $api بالرمز $status، فهو لا يعمل أو لا يصل إلى قاعدة البيانات. راجع: $compose logs --tail 50 api"; fi
fi

echo
if [ "$errors" -gt 0 ]; then
  echo "بقي ما يجب إصلاحه: $errors. أصلحه ثم أعد: bash deploy/check-live.sh"
  exit 1
fi
cat <<TEXT
الموقع يعمل من الخارج. بقي ما لا يراه هذا الفحص:
1. ادخل ببريد مشرف وافتح https://$portal/admin. إن لم يصلك الرمز: bash deploy/test-email.sh
2. من هاتف آيفون وهاتف أندرويد: انشر إعلاناً مع صور، وافتحه، ثم احذفه.
3. فعّل التنبيه عند توقف الموقع في GitHub (القسم 7 من الدليل): PORTAL_DOMAIN=$portal وAPI_DOMAIN=$api
4. أضف الموقع إلى Google Search Console وأرسل إليه خريطة الموقع.
TEXT
