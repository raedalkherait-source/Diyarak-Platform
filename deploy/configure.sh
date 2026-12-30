#!/usr/bin/env bash
# Asks for what only the owner knows and writes it to deploy/.env and deploy/api.env (ADR-0284). Safe to repeat: Enter keeps
# what is there. What is typed for a secret is not shown. Ends with deploy/setup.sh, which checks everything.
set -euo pipefail
cd "$(dirname "$0")/.."

env=deploy/.env
api=deploy/api.env
[ -e "$env" ] && [ -e "$api" ] || bash deploy/setup.sh > /dev/null 2>&1 || true
[ -e "$env" ] && [ -e "$api" ] || { echo "✗ لم يُنشأ ملفا الإعداد. لترى السبب: bash deploy/setup.sh"; exit 1; }

# value <file> <key>: the last one counts, without the quotes around it.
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

# replace <file> <key pattern> [line]: takes out the lines of these keys, and puts the new one where the first of them was.
replace() {
  local new
  new=$(mktemp "$1.XXXXXX")
  PATTERN="^($2)=" LINE="${3:-}" awk '
    $0 ~ ENVIRON["PATTERN"] { if (!done && ENVIRON["LINE"] != "") print ENVIRON["LINE"]; done = 1; next }
    { print }
    END { if (!done && ENVIRON["LINE"] != "") print ENVIRON["LINE"] }' "$1" > "$new"
  chmod 600 "$new"
  mv "$new" "$1"
}

# save <file> <key> <value>: in single quotes, in which Docker changes nothing, unless it is a plain word.
save() {
  if [[ "$3" =~ ^[A-Za-z0-9@.+:/_-]*$ ]]; then replace "$1" "$2" "$2=$3"; else replace "$1" "$2" "$2='$3'"; fi
}

# ask <question> <pattern> <what is wrong> [current]: the answer goes to $answer; empty when the current one stays.
ask() {
  while true; do
    echo
    echo "$1"
    [ -z "${4:-}" ] || echo "  الآن: $4 (اضغط Enter لإبقائه)"
    IFS= read -r ${hidden:+-s} answer || { echo; echo "توقفت الأسئلة. حُفظ ما أجبت عنه. للمتابعة: bash deploy/configure.sh"; exit 1; }
    [ -z "${hidden:-}" ] || echo "  (لا يظهر ما كتبته)"
    answer=${answer%$'\r'}
    answer="${answer#"${answer%%[![:space:]]*}"}"; answer="${answer%"${answer##*[![:space:]]}"}"
    if [ -z "$answer" ] && [ -n "${4:-}" ]; then return; fi
    [ -z "${phone:-}" ] || answer=$(international "$answer")
    if [[ "$answer" =~ $2 ]] && [[ "$answer" != *"'"* ]]; then return; fi
    echo "✗ $3"
  done
}

# international <number>: as people write it, with 09 or 00 in front, in Arabic digits, or with spaces.
international() {
  local number=$1 digit=0 arabic
  # One by one: a new server may not know Arabic, and tr or sed then see bytes.
  for arabic in ٠ ١ ٢ ٣ ٤ ٥ ٦ ٧ ٨ ٩; do number=${number//$arabic/$digit}; digit=$((digit + 1)); done
  number=${number//[!0-9+]/}
  case "$number" in
    00*) number="+${number#00}" ;;
    09*) number="+963${number#0}" ;;
  esac
  printf '%s' "$number"
}

# real <value>: empty when it is still that of the example.
real() { case "$1" in *XXX* | *'<'* | *sms-provider.example*) ;; *) printf '%s' "$1" ;; esac; }

echo "أجب عن الأسئلة، ويُكتب الجواب في ملفي الإعداد على هذا الخادم فقط."

ask "بريدك، لتصلك تنبيهات شهادة الأمان:" '^[^@[:space:]]+@[^@[:space:]]+\.[^@[:space:]]+$' "هذا ليس عنوان بريد كاملاً." "$(value "$env" ACME_EMAIL)"
[ -z "$answer" ] || save "$env" ACME_EMAIL "$answer"

key=Moderation__ModeratorPhoneNumbers__0
phone=1 ask "رقم هاتفك. به تدخل صفحة الإدارة /admin، مثل 0944123456 أو +49151…:" '^\+[1-9][0-9]{7,14}$' "اكتب الرقم كاملاً. لغير سوريا ابدأ بـ+ ورمز البلد." "$(real "$(value "$api" $key)")"
[ -z "$answer" ] || save "$api" $key "$answer"

sms=Messaging__Sms__Http__
current=
if [ -n "$(value "$api" "${sms}ApiKey")" ]; then current=$(real "$(value "$api" "${sms}Endpoint")"); fi
ask "مزوّد الرسائل الذي يرسل رمز الدخول. اكتب 1 إن كان BulkGate، أو 2 إن كان غيره. لا يوصل Twilio الرسائل إلى سوريا:" '^[12]$' "اكتب 1 أو 2." "$current"
case "$answer" in
  1)
    ask "رقم التطبيق (Application ID) من نوع API في حسابك لدى BulkGate:" '^[0-9]{1,12}$' "هو أرقام فقط."
    application=$answer
    hidden=1 ask "مفتاح هذا التطبيق (Application Token):" '^[^[:space:]]{16,}$' "انسخه كاملاً دون فراغات."
    secret=$answer
    ask "اسم المرسل بأحرف إنجليزية كما سجلته لدى BulkGate، أو - ليُرسل من رقم يختاره BulkGate:" '^(-|[A-Za-z0-9 ._-]{0,10}[A-Za-z][A-Za-z0-9 ._-]{0,10})$' "اكتب - أو اسماً بأحرف إنجليزية من 11 حرفاً على الأكثر."
    [ "${#answer}" -le 11 ] || { echo "! الاسم أطول من 11 حرفاً، فسيُرسل من رقم يختاره BulkGate."; answer=-; }
    # The keys of another provider would be sent along.
    replace "$api" "${sms}[A-Za-z_]+"
    save "$api" "${sms}Endpoint" https://portal.bulkgate.com/api/1.0/simple/transactional
    save "$api" "${sms}Method" POST
    save "$api" "${sms}Encoding" Form
    save "$api" "${sms}Parameters__application_id" "$application"
    save "$api" "${sms}Parameters__application_token" '{apiKey}'
    save "$api" "${sms}Parameters__number" '{phoneDigits}'
    save "$api" "${sms}Parameters__text" '{message}'
    # Without it Arabic arrives as question marks.
    save "$api" "${sms}Parameters__unicode" 1
    if [ "$answer" != - ]; then
      save "$api" "${sms}Parameters__sender_id" gText
      save "$api" "${sms}Parameters__sender_id_value" "$answer"
    fi
    save "$api" "${sms}ApiKey" "$secret"
    ;;
  2) echo "! اضبط سطور $sms في $api بنفسك حسب توثيق المزوّد." ;;
esac

review=$(value "$api" Moderation__ReviewBeforePublication)
case "${review,,}" in newpublishers) current=نعم ;; all) current="يراجع المشرف كل إعلان" ;; *) current= ;; esac
ask "هل يراجع المشرف أول إعلان لكل ناشر جديد قبل نشره؟ هذا هو الموصى به. اكتب نعم أو لا:" '^(نعم|لا)$' "اكتب نعم أو لا." "$current"
case "$answer" in
  نعم) save "$api" Moderation__ReviewBeforePublication NewPublishers ;;
  لا) save "$api" Moderation__ReviewBeforePublication Off ;;
esac

for days in 7 30; do
  key=Payments__Products__FeaturedListing${days}Days__Amount
  [ "$(value "$api" "Payments__Products__FeaturedListing${days}Days__Currency")" = SYP ] || continue
  ask "سعر تمييز الإعلان $days يوماً، بالليرة السورية الجديدة، بالأرقام فقط:" '^[1-9][0-9]{0,8}$' "اكتب رقماً مثل 500." "$(value "$api" "$key")"
  [ -z "$answer" ] || save "$api" "$key" "$answer"
done

echo
echo "طرق الدفع: اكتب لكل طريقة ما يراه من يريد تمييز إعلانه، مثل: حوّل إلى الرقم 0944123456 ثم أدخل رقم العملية."
for method in "BankTransfer:الحوالة المصرفية" "SyriatelCash:Syriatel Cash" "MtnCash:MTN Cash"; do
  key=Payments__Methods__${method%%:*}
  current=$(real "$(value "$api" "$key")")
  grep -q "^$key=" "$api" || current="غير مستخدمة"
  ask "${method#*:} (اكتب - إن كنت لا تستخدمها):" '^(-|.{10,900})$' "اكتب التعليمات كاملة دون علامة ' ، أو اكتب - وحدها." "$current"
  case "$answer" in
    "") ;;
    -) replace "$api" "$key" ;;
    *) save "$api" "$key" "$answer" ;;
  esac
done

echo
echo "حُفظت الإجابات. هذا فحص كل الإعدادات:"
echo
exec bash deploy/setup.sh
