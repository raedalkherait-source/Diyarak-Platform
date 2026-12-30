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
    if [[ "$answer" =~ $2 ]] && [[ "$answer" != *"'"* ]]; then return; fi
    echo "✗ $3"
  done
}

# real <value>: empty when it is still that of the example.
real() { case "$1" in *XXX* | *'<'*) ;; *) printf '%s' "$1" ;; esac; }

echo "أجب عن الأسئلة، ويُكتب الجواب في ملفي الإعداد على هذا الخادم فقط."

ask "بريدك، لتصلك تنبيهات شهادة الأمان:" '^[^@[:space:]]+@[^@[:space:]]+\.[^@[:space:]]+$' "هذا ليس عنوان بريد كاملاً." "$(value "$env" ACME_EMAIL)"
[ -z "$answer" ] || save "$env" ACME_EMAIL "$answer"

mailbox='^[^@[:space:]]+@[^@[:space:]]+\.[^@[:space:]]+$'
key=Moderation__ModeratorEmails__0
current=$(real "$(value "$api" $key)")
ask "البريد الذي تدخل به إلى الموقع وإلى صفحة الإدارة /admin:" "$mailbox" "هذا ليس عنوان بريد كاملاً." "${current:-$(value "$env" ACME_EMAIL)}"
[ -n "$answer" ] || [ -n "$current" ] || answer=$(value "$env" ACME_EMAIL)
[ -z "$answer" ] || save "$api" $key "$answer"

mail=Messaging__Email__
echo
echo "صندوق البريد الذي يرسل منه الموقع رموز الدخول والتنبيهات. أنشئه عند مزوّد بريد نطاقك، ومن هناك أيضاً اسم الخادم والمنفذ."
ask "عنوان هذا الصندوق، مثل support@diyarak.app:" "$mailbox" "هذا ليس عنوان بريد كاملاً." "$(real "$(value "$api" "${mail}From")")"
if [ -n "$answer" ]; then
  save "$api" "${mail}From" "$answer"
  # Most providers sign in with the address. Whoever has another name writes it into the file.
  save "$api" "${mail}Username" "$answer"
fi
ask "اسم خادم البريد الصادر (SMTP)، مثل smtp.example.com:" '^[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)+$' "اكتب الاسم وحده، دون https:// أو منفذ." "$(real "$(value "$api" "${mail}Host")")"
[ -z "$answer" ] || save "$api" "${mail}Host" "$answer"
ask "منفذه: 587 أو 465:" '^(587|465)$' "اكتب 587 أو 465." "$(value "$api" "${mail}Port")"
case "$answer" in
  587) save "$api" "${mail}Port" 587; save "$api" "${mail}Security" StartTls ;;
  465) save "$api" "${mail}Port" 465; save "$api" "${mail}Security" Tls ;;
esac
current=
[ -z "$(value "$api" "${mail}Password")" ] || current="محفوظة"
hidden=1 ask "كلمة مرور هذا الصندوق:" '^.{8,}$' "انسخها كاملة. لا يصلح أن يكون فيها علامة ' ، فغيّرها عند المزوّد إن كانت فيها." "$current"
[ -z "$answer" ] || save "$api" "${mail}Password" "$answer"

current=$(value "$api" "${mail}DailyLimit")
[ "$current" != 0 ] || current=
ask "كم رسالة يسمح بها مزوّد البريد لهذا الصندوق في اليوم؟ اسأله، أو اكتب 0 إن لم تعرف:" '^(0|[1-9][0-9]{1,5})$' "اكتب رقماً مثل 500، أو 0." "$current"
[ -z "$answer" ] || save "$api" "${mail}DailyLimit" "$answer"
current=$(value "$api" "${mail}HourlyLimit")
[ "$current" != 0 ] || current=
ask "وكم رسالة في الساعة؟ الصندوق الجديد يُسمح له غالباً بعدد قليل، ثم يزيد. اكتب عدد اليوم الحاضر، أو 0 إن لم تعرف:" '^(0|[1-9][0-9]{1,5})$' "اكتب رقماً مثل 50، أو 0." "$current"
[ -z "$answer" ] || save "$api" "${mail}HourlyLimit" "$answer"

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
