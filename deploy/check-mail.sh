#!/usr/bin/env bash
# Reads the DNS records that decide whether messages of the platform arrive, and says what is missing (ADR-0294).
# Usage: check-mail.sh [domain]; without it the domain of the mailbox in deploy/api.env. Changes nothing, sends nothing, needs
# only dig, and runs on the server or on any other computer. Ends with 1 while something has to be put right.
set -uo pipefail
cd "$(dirname "$0")/.."

domain=${1:-}
if [ -z "$domain" ]; then
  domain=$(grep -E '^Messaging__Email__From=' deploy/api.env 2> /dev/null | tail -n 1)
  domain=${domain#*=}
fi
domain=${domain//[\"\' ]/}
domain=${domain##*@}
domain=${domain%.}
if ! [[ "$domain" =~ ^[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)+$ ]]; then
  echo "اكتب نطاق البريد: bash deploy/check-mail.sh diyarak.app"
  exit 1
fi
command -v dig > /dev/null || { echo "✗ البرنامج dig غير موجود. ثبّته بالأمر: sudo apt install dnsutils"; exit 1; }

errors=0
ok() { echo "✓ $1"; }
warning() { echo "! $1"; }
error() { echo "✗ $1"; errors=$((errors + 1)); }

# ask <type> <name>: sets records, one in a line, and exists. A name that is not there is an answer; no answer ends the check.
ask() {
  local answer
  answer=$(dig +time=5 +tries=2 +noall +comments +answer "$1" "$2" 2> /dev/null)
  exists=yes
  case "$answer" in
    *"status: NOERROR"*) ;;
    *"status: NXDOMAIN"*) exists=no ;;
    *) echo "✗ لا جواب عن سجلات $2 الآن. تأكد من الاتصال بالإنترنت، ثم أعد الأمر بعد دقائق."; exit 1 ;;
  esac
  # A long text comes in several quoted parts that belong together.
  records=$(awk -v type="$1" '!/^;/ && $4 == type { $1 = $2 = $3 = $4 = ""; sub(/^ +/, ""); print }' <<< "$answer")
  [ "$1" != TXT ] || records=$(sed -e 's/" "//g' -e 's/^"//' -e 's/"$//' <<< "$records")
}
# with <pattern>: the records that begin with it.
with() { grep -iE "^$1([ ;]|\$)" <<< "$records"; }
count() { grep -c . <<< "$1"; }

echo "بريد النطاق $domain"

ask NS "$domain"
if [ "$exists" = no ]; then
  error "النطاق غير موجود. تأكد من كتابته، ومن أنه محجوز وساري."
  exit 1
fi

ask MX "$domain"
if [ -z "$records" ]; then
  error "لا يوجد سجل MX، فلا يصل بريد إلى هذا النطاق. أضف القيم التي يعطيك إياها مزوّد البريد."
elif [[ "$records" =~ ^[0-9]+\ \.$ ]]; then
  error "سجل MX يقول إن هذا النطاق لا يستقبل بريداً. ضع مكانه القيم التي يعطيك إياها مزوّد البريد."
else
  ok "يستقبل البريد (MX): $(awk '{ print $2 }' <<< "$records" | sed 's/\.$//' | sort | paste -sd ' ')"
fi

ask TXT "$domain"
spf=$(with 'v=spf1')
case $(count "$spf") in
  0) error "لا يوجد سجل SPF، فقد تُرفض الرسائل أو تصل إلى غير المرغوب فيه. أضف سجل TXT على النطاق نفسه بالقيمة التي يعطيك إياها مزوّد البريد، وتبدأ بـ v=spf1." ;;
  1)
    if [[ " ${spf,,} " =~ \ \+?all\  ]]; then
      error "سجل SPF يسمح لأي خادم بالإرسال باسمك: $spf. ضع ~all مكان all في آخره."
    else
      ok "SPF: $spf"
    fi
    ;;
  *) error "للنطاق أكثر من سجل SPF، وهذا يبطلها كلها. اجمعها في سجل واحد يبدأ بـ v=spf1 مرة واحدة." ;;
esac

# The records have names that only the provider knows. While none is there, the name above them is not there either.
ask TXT "_domainkey.$domain"
if [ "$exists" = no ]; then
  error "لا يوجد أي سجل DKIM، فالرسائل بلا توقيع. فعّله عند مزوّد البريد، وأضف السجل الذي يعطيك إياه."
else
  warning "قد يوجد سجل DKIM، ولا يمكن التأكد من هنا. أرسل رسالة تجربة إلى Gmail، ثم افتح «عرض الأصل» وتأكد أن SPF وDKIM وDMARC كلها PASS."
fi

# Without a record of its own a subdomain follows the domain above it.
name=$domain
while ask TXT "_dmarc.$name"; dmarc=$(with 'v=DMARC1'); [ -z "$dmarc" ] && [[ "$name" == *.*.* ]]; do name=${name#*.}; done
case $(count "$dmarc") in
  0) error "لا يوجد سجل DMARC. أضف سجل TXT باسم _dmarc وقيمته: v=DMARC1; p=none" ;;
  1)
    if [[ "${dmarc,,}" =~ \;\ *p\ *=\ *(none|quarantine|reject)\ *(\;|$) ]]; then ok "DMARC: $dmarc"
    else error "سجل DMARC ناقص: $dmarc. أبسط قيمة صحيحة: v=DMARC1; p=none"; fi
    ;;
  *) error "للنطاق أكثر من سجل DMARC، وهذا يبطلها كلها. أبقِ واحداً." ;;
esac

echo
if [ "$errors" -gt 0 ]; then
  echo "أصلح ما سبق حيث تدير سجلات النطاق، ثم أعد هذا الأمر. قد يحتاج السجل الجديد ساعات ليظهر."
  exit 1
fi
echo "سجلات البريد موجودة. جرّب الإرسال: bash deploy/test-email.sh"
