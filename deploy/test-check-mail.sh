#!/usr/bin/env bash
# Tests deploy/check-mail.sh with a stand-in for dig that answers from files in its format.
set -euo pipefail

here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d)
trap 'rm -r "$work"' EXIT
mkdir -p "$work/bin" "$work/dns" "$work/site/deploy"
cp "$here/check-mail.sh" "$work/site/deploy/"
cat > "$work/bin/dig" <<'DIG'
#!/usr/bin/env bash
type=${*: -2:1} name=${*: -1}
[ ! -e "$DNS/silent" ] || { echo ";; communications error to 127.0.0.53#53: timed out"; exit 9; }
status=NXDOMAIN
# A name is there when it has a record, or when one below it has.
for file in "$DNS"/*; do [[ "$file" != *[/.]"$name"_* ]] || status=NOERROR; done
[ ! -e "$DNS/failing" ] || status=SERVFAIL
printf ';; Got answer:\n;; ->>HEADER<<- opcode: QUERY, status: %s, id: 1\n;; flags: qr rd ra; QUERY: 1\n\n' "$status"
[ ! -e "$DNS/${name}_$type" ] || while read -r value; do printf '%s.\t300\tIN\t%s\t%s\n' "$name" "$type" "$value"; done < "$DNS/${name}_$type"
DIG
chmod +x "$work/bin/dig"
export DNS="$work/dns" PATH="$work/bin:$PATH"
cd "$work/site"
failed=0

# is <type> <name> [record]...: what DNS says from now on; without a record nothing.
is() {
  local file="$DNS/$2_$1"
  shift 2
  if [ $# -eq 0 ]; then rm -f "$file"; else printf '%s\n' "$@" > "$file"; fi
}
# try <what> <status> <domain or nothing> <text>...
try() {
  local what=$1 expected=$2 domain=$3 status=0 output text good=yes
  shift 3
  output=$(bash deploy/check-mail.sh ${domain:+"$domain"} 2>&1) || status=$?
  [ "$status" = "$expected" ] || good=no
  for text in "$@"; do [[ "$output" == *"$text"* ]] || good=no; done
  if [ "$good" = yes ]; then echo "ok      $what"; return; fi
  echo "FAILED  $what: ended with $status, and said:"
  echo "$output"
  failed=1
}

try "a server without settings asks for the domain" 1 "" "اكتب نطاق البريد"
try "a domain that nobody has" 1 site.test "النطاق غير موجود"
is NS site.test ns1.host.test.
try "a new domain lacks everything" 1 site.test "لا يوجد سجل MX" "لا يوجد سجل SPF" "لا يوجد أي سجل DKIM" "لا يوجد سجل DMARC"

is MX site.test "20 mx2.host.test." "10 mx1.host.test."
is TXT site.test '"google-site-verification=x"' '"v=spf1 include:_spf" ".host.test ~all"'
is TXT s1._domainkey.site.test '"v=DKIM1; p=abc"'
is TXT _dmarc.site.test '"v=DMARC1; p=none;"'
try "a domain that is ready" 0 site.test "✓ يستقبل البريد (MX): mx1.host.test mx2.host.test" "✓ SPF: v=spf1 include:_spf.host.test ~all" "! قد يوجد سجل DKIM" "✓ DMARC: v=DMARC1; p=none;"
echo 'Messaging__Email__From="support@site.test"' > deploy/api.env
try "the domain of the mailbox in the settings" 0 "" "بريد النطاق site.test"
is NS mail.site.test ns1.host.test.
try "a subdomain follows the domain above it for DMARC only" 1 mail.site.test "لا يوجد سجل SPF" "✓ DMARC: v=DMARC1; p=none;"

is MX site.test "0 ."
try "a domain that takes no mail" 1 site.test "لا يستقبل بريداً"
is MX site.test "10 mx1.host.test."
is TXT site.test '"v=spf1 include:a.test ~all"' '"v=spf1 include:b.test -all"'
try "two SPF records" 1 site.test "أكثر من سجل SPF"
is TXT site.test '"v=spf1 +all"'
try "an SPF record that lets everybody send" 1 site.test "يسمح لأي خادم"
is TXT site.test '"v=spf10 -all"'
try "a record that only looks like SPF" 1 site.test "لا يوجد سجل SPF"
is TXT site.test '"v=spf1 mx -all"'
is TXT _dmarc.site.test '"v=DMARC1; sp=none"'
try "a DMARC record without a policy" 1 site.test "سجل DMARC ناقص"
is TXT _dmarc.site.test '"v=DMARC1; p=none"' '"v=DMARC1; p=reject"'
try "two DMARC records" 1 site.test "أكثر من سجل DMARC"
is TXT _dmarc.site.test '"v=DMARC1;p=quarantine"'
try "right again" 0 site.test "✓ DMARC: v=DMARC1;p=quarantine"

touch "$DNS/failing"
try "a failing name server is not taken for missing records" 1 site.test "لا جواب عن سجلات"
mv "$DNS/failing" "$DNS/silent"
try "nor is no answer" 1 site.test "لا جواب عن سجلات"
exit "$failed"
