#!/usr/bin/env bash
# Prepares and checks a server before the platform is started (ADR-0187). Safe to run again at any time:
# it creates deploy/.env and deploy/api.env only when they are missing, changes nothing else, and never
# prints a secret. Ends with 1 while something still has to be put right.
set -euo pipefail
cd "$(dirname "$0")/.."

env=deploy/.env
api=deploy/api.env
compose="docker compose -f deploy/compose.production.yaml --env-file deploy/.env"
errors=0
warnings=0

error() { echo "✗ $1"; errors=$((errors + 1)); }
warning() { echo "! $1"; warnings=$((warnings + 1)); }

# value <file> <key>: as docker reads it, the last one counts and quotes around it do not.
value() {
  local line
  line=$(grep -E "^$2=" "$1" | tail -n 1 || true)
  line=${line#*=}
  case "$line" in
    \"*\") line=${line#\"}; line=${line%\"} ;;
    \'*\') line=${line#\'}; line=${line%\'} ;;
  esac
  printf '%s' "$line"
}

# create <file> <key>: from its example, with a new secret in that key.
create() {
  [ ! -e "$1" ] || return 0
  (
    umask 077
    secret=$(openssl rand -base64 32)
    awk -v key="$2=" -v secret="$secret" '$0 == key { print key secret; next } { print }' "$1.example" > "$1.new"
  )
  mv "$1.new" "$1"
  echo "+ أُنشئ $1، وفيه $2 جديد."
}

for program in openssl docker getent; do
  command -v "$program" > /dev/null || { echo "✗ البرنامج $program غير موجود على الخادم. ثبّته ثم أعد هذا الأمر."; exit 1; }
done
create "$env" POSTGRES_PASSWORD
create "$api" Authentication__Email__SigningKey

for file in "$env" "$api"; do
  mode=$(stat -c %a "$file")
  [ "${mode: -2}" = 00 ] || error "$file يقرؤه غيرك على الخادم. نفّذ: chmod 600 $file"
  ! grep -q $'\r' "$file" || error "$file محفوظ بأسطر Windows. نفّذ: sed -i 's/\\r\$//' $file"
done

# --- deploy/.env ---
# domain <key>: empty when it is not one.
domain() {
  local name
  name=$(value "$env" "$1")
  [[ ! "$name" =~ ^[a-z0-9-]+(\.[a-z0-9-]+)+$ ]] || printf '%s' "$name"
}
portal_domain=$(domain PORTAL_DOMAIN)
api_domain=$(domain API_DOMAIN)
for key in PORTAL_DOMAIN API_DOMAIN; do
  [ -n "$(domain "$key")" ] || error "$key في $env يجب أن يكون اسم النطاق وحده بأحرف صغيرة، مثل diyarak.app، دون https:// أو /."
done
[[ "$(value "$env" ACME_EMAIL)" =~ ^[^@[:space:]]+@[^@[:space:]]+\.[^@[:space:]]+$ ]] ||
  error "ACME_EMAIL في $env: اكتب بريدك، لتصلك تنبيهات شهادة الأمان."
password=$(value "$env" POSTGRES_PASSWORD)
if [ "${#password}" -lt 16 ]; then error "POSTGRES_PASSWORD في $env قصيرة أو فارغة. أنشئها بالأمر: openssl rand -base64 32"
elif [[ ! "$password" =~ ^[A-Za-z0-9+/=_.-]+$ ]]; then
  error "POSTGRES_PASSWORD في $env فيها رمز يفسد عنوان قاعدة البيانات. أنشئها بالأمر: openssl rand -base64 32"
fi

offsite=$(value "$env" OFFSITE_REPOSITORY)
if [ -n "$offsite" ] || [ "$(value "$env" COMPOSE_PROFILES)" = offsite ]; then
  [[ "$offsite" =~ ^s3:https://[^/]+/.+ ]] || error "OFFSITE_REPOSITORY في $env: اكتبه هكذا: s3:https://<عنوان-مزوّد-التخزين>/<اسم-الحاوية>."
  for key in OFFSITE_ACCESS_KEY OFFSITE_SECRET_KEY; do
    [ -n "$(value "$env" "$key")" ] || error "$key في $env فارغ. خذه من مزوّد التخزين."
  done
  offsite=$(value "$env" OFFSITE_PASSWORD)
  [ "${#offsite}" -ge 16 ] || error "OFFSITE_PASSWORD في $env قصيرة أو فارغة. أنشئها بالأمر: openssl rand -base64 32"
  [ "$(value "$env" COMPOSE_PROFILES)" = offsite ] || error "النسخ إلى خارج الخادم معدّ ولا يعمل. اكتب في $env: COMPOSE_PROFILES=offsite"
  warning "احفظ OFFSITE_PASSWORD خارج الخادم أيضاً. دونها لا يفتح أحد النسخ، ولا أنت."
fi

# --- deploy/api.env ---
address() {
  [ -z "$2" ] || [ "$(value "$api" "$1")" = "https://$2" ] || error "$1 في $api يجب أن يكون https://$2، كما في $env."
}
address Authentication__Email__Issuer "$api_domain"
for feature in SavedSearchAlerts OwnerNotices ModeratorReminders; do
  [ "$(value "$api" "${feature}__Enabled")" != true ] || address "${feature}__PortalUrl" "$portal_domain"
done
bytes=$(value "$api" Authentication__Email__SigningKey | openssl base64 -d -A 2> /dev/null | wc -c)
[ "$bytes" -ge 32 ] || error "Authentication__Email__SigningKey في $api غير صالح. أنشئه بالأمر: openssl rand -base64 32"

mail=Messaging__Email__
[[ "$(value "$api" ${mail}Host)" =~ ^[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)+$ ]] ||
  error "${mail}Host في $api: ضع اسم خادم البريد الصادر (SMTP). دونه لا يصل رمز الدخول إلى أحد."
case "$(value "$api" ${mail}Port) $(value "$api" ${mail}Security)" in
  "587 StartTls" | "465 Tls") ;;
  *) error "${mail}Port و${mail}Security في $api لا يتفقان. اكتب 587 مع StartTls، أو 465 مع Tls." ;;
esac
[[ "$(value "$api" ${mail}From)" =~ ^[^@[:space:]\<]+@[^@[:space:]]+\.[^@[:space:]]+$ ]] || error "${mail}From في $api: اكتب عنوان الصندوق الذي يرسل منه الموقع."
username=$(value "$api" ${mail}Username)
[[ -n "$username" && "$username" != *"<"* ]] || error "${mail}Username في $api: اكتب اسم الدخول إلى صندوق البريد، وهو غالباً عنوانه كاملاً."
for period in Daily:اليوم Hourly:الساعة; do
  limit=$(value "$api" "${mail}${period%%:*}Limit")
  [[ "${limit:-0}" =~ ^(0|[1-9][0-9]{1,5})$ ]] || error "${mail}${period%%:*}Limit في $api: اكتب عدد الرسائل المسموح بها في ${period#*:}، 10 أو أكثر، أو 0 إن لم تعرفه."
done
[ -n "$(value "$api" ${mail}Password)" ] || error "${mail}Password في $api فارغة. ضع كلمة مرور صندوق البريد."

moderators=0
while IFS= read -r key; do
  email=$(value "$api" "$key")
  moderators=$((moderators + 1))
  [[ "$email" =~ ^[^@[:space:]\<]+@[^@[:space:]]+\.[^@[:space:]]+$ ]] || error "$key في $api: اكتب بريد المشرف كاملاً."
done < <(grep -oE '^Moderation__ModeratorEmails__[0-9]+' "$api" | sort -u)
[ "$moderators" -gt 0 ] || error "لا يوجد بريد مشرف في $api، فلن يستطيع أحد فتح /admin."

# The values as the API reads them (ReviewBeforePublicationSetting), which does not start with another one.
review=$(value "$api" Moderation__ReviewBeforePublication)
case "${review,,}" in
  newpublishers | all) ;;
  off | "") warning "كل إعلان يُنشر فوراً دون أن يراه مشرف. الموصى به عند الإطلاق: Moderation__ReviewBeforePublication=NewPublishers في $api، فيراجع المشرف أول إعلان لكل ناشر جديد." ;;
  *) error "Moderation__ReviewBeforePublication في $api قيمته غير معروفة، ولن تعمل المنصة بها. اكتب NewPublishers أو All أو Off." ;;
esac

# The prices of the example are real numbers, so only the owner knows whether they are meant.
while IFS= read -r line; do
  key=${line%%=*}
  if [ "$(value "$api" "$key")" = "$(value "$api.example" "$key")" ]; then
    warning "$key في $api ما زال سعر المثال: $(value "$api" "$key"). إن كان هذا سعرك فلا تغيّر شيئاً."
  fi
done < <(grep -E '^Payments__Products__[A-Za-z0-9]+__Amount=' "$api")

# What is still as in the example. People would be told to pay to an account that does not exist.
while IFS= read -r key; do
  case "$key" in Moderation__ModeratorEmails__* | Messaging__Email__*) continue ;; esac
  error "$key في $api ما زال فيه نص المثال. اكتب القيمة الحقيقية، أو ضع # أول السطر إن كنت لا تحتاجه."
done < <(grep -E '^[A-Za-z0-9_]+=.*(XXX|<[A-Za-z-]+>|=SK\.\.\.$|\.\.\.$)' "$api" | cut -d= -f1 | sort -u)

# --- the server ---
if ! docker info > /dev/null 2>&1; then
  error "Docker لا يستجيب. تأكد أنه يعمل وأن مستخدمك يستطيع استخدامه: docker info"
elif ! docker compose version > /dev/null 2>&1; then
  error "Docker Compose v2 غير موجود. ثبّت الحزمة docker-compose-plugin."
else
  $compose config --quiet 2> /dev/null || error "Docker Compose لا يقبل الإعدادات. لترى السبب: $compose config --quiet"
  # A platform that runs already uses the ports itself.
  if [ -z "$($compose ps --quiet caddy 2> /dev/null || true)" ] && command -v ss > /dev/null; then
    for port in 80 443; do
      [ -z "$(ss -Hltn "sport = :$port")" ] || error "المنفذ $port يستخدمه برنامج آخر على الخادم، مثل nginx أو apache. أوقفه أولاً."
    done
  fi
fi
memory=$(awk '/^MemTotal/ { print int($2 / 1024) }' "${MEMINFO:-/proc/meminfo}")
[ "$memory" -ge 3500 ] || warning "ذاكرة الخادم $memory MB. الموصى به 4 GB، وقد يفشل بناء الموقع بأقل من ذلك."
free=$(df -Pm . | awk 'NR == 2 { print int($4 / 1024) }')
[ "$free" -ge 15 ] || warning "المساحة الحرة $free GB. أبقِ 15 GB على الأقل للبناء والصور والنسخ الاحتياطية."

# --- the names on the internet ---
own=" $(hostname -I 2> /dev/null || true) "
for name in $portal_domain ${portal_domain:+www.$portal_domain} $api_domain; do
  found=$(getent ahosts "$name" | awk '{ print $1 }' | sort -u || true)
  if [ -z "$found" ]; then
    error "النطاق $name لا يشير إلى أي خادم بعد. أضف سجله عند مسجّل النطاق (القسم 2 من الدليل)، وقد يحتاج ساعات ليصل."
    continue
  fi
  for ip in $found; do
    [[ "$own" == *" $ip "* ]] || warning "النطاق $name يشير إلى $ip، وهو ليس من عناوين هذا الخادم الظاهرة له. تأكد أنه عنوانه العام."
  done
done

echo
if [ "$errors" -gt 0 ]; then
  echo "بقي ما يجب إصلاحه: $errors. أصلحه ثم أعد: bash deploy/setup.sh"
  echo "لتعبئة الإعدادات بالإجابة عن أسئلة بدل تعديل الملفين: bash deploy/configure.sh"
  exit 1
fi
[ "$warnings" = 0 ] || echo "تنبيهات للمراجعة: $warnings. لا تمنع التشغيل."
echo "كل شيء جاهز. شغّل المنصة: bash deploy/start.sh"
