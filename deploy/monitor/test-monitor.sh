#!/usr/bin/env bash
# Tests the site monitor against a local HTTPS server and a stand-in for the GitHub CLI.
set -euo pipefail

here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d)
server=
trap '[ -z "$server" ] || kill "$server"; rm -r "$work"' EXIT
cd "$work"
failed=0

expect() {
  if [ "$2" = "$3" ]; then echo "ok      $1"; else
    echo "FAILED  $1: expected '$2', got '$3'"
    failed=1
  fi
}

certificate() {
  openssl req -x509 -newkey rsa:2048 -nodes -days "$1" -subj /CN=localhost -addext subjectAltName=DNS:localhost \
    -keyout "$2.key" -out "$2.pem" 2> /dev/null
}
certificate 60 long
certificate 5 short
cat long.pem short.pem > trusted.pem

cat > server.py <<'PY'
import http.server, os, ssl, sys, threading

class Handler(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        with open("requests", "a") as log:
            log.write(self.path + "\n")
        with open("agents", "a") as log:
            log.write(self.headers.get("User-Agent", "") + "\n")
        # A file named after the path holds how many more requests fail.
        name = self.path.strip("/").replace("/", "-")
        left = int(open(name).read()) if os.path.exists(name) else 0
        if left:
            open(name, "w").write(str(left - 1))
        self.send_response(503 if left else 200)
        self.end_headers()

    def log_message(self, *_):
        pass

servers = []
for kind in ("long", "short"):
    context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    context.load_cert_chain(kind + ".pem", kind + ".key")
    server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Handler)
    server.socket = context.wrap_socket(server.socket, server_side=True)
    servers.append(server)
with open("ports.new", "w") as ports:
    ports.write(" ".join(str(server.server_port) for server in servers) + "\n")
os.rename("ports.new", "ports")
threading.Thread(target=servers[0].serve_forever, daemon=True).start()
servers[1].serve_forever()
PY
python3 server.py &
server=$!
timeout 20 sh -c 'until [ -f ports ]; do sleep 0.1; done'
read -r long short < ports
site=localhost:$long

check() {
  env NO_PROXY=localhost CURL_CA_BUNDLE="$work/trusted.pem" CHECK_ATTEMPTS=3 CHECK_PAUSE_SECONDS=0 \
    bash "$here/check-site.sh" "$@"
}

expect "a site that works has no problems" "" "$(check "$site" "$site")"
expect "the portal, the readiness of the API and the sign-in are asked" "/api/health /health/ready /health/sign-in" "$(xargs < requests)"
expect "each time by the name that the API records (ADR-0305)" diyarak-site-monitor "$(sort -u agents)"
expect "which is the name that the API knows" 1 \
  "$(grep -cF "Agent = \"$(sort -u agents)\";" "$here/../../src/Hosts/Diyarak.Api/SiteMonitorVisits.cs")"

echo 2 > api-health
expect "a short restart is no problem" "" "$(check "$site" "$site")"

echo 3 > api-health
expect "a portal that stays down is named" "- الموقع \`$site\` لا يفتح." "$(check "$site" "$site")"

echo 3 > health-ready
expect "an API that is not ready is named" \
  "- الـAPI على \`$site\` لا يعمل أو لا يصل إلى قاعدة البيانات، فلا تظهر الإعلانات." "$(check "$site" "$site")"

echo 1 > health-sign-in
expect "codes that do not go out are named, with the command that says why" 1 "$(check "$site" "$site" | grep -c 'رموز الدخول لا تُرسل.*test-email')"

echo 3 > health-ready
echo 9 > health-sign-in
expect "but not when the API itself is down" 1 "$(check "$site" "$site" | grep -c '^- ')"
echo 0 > health-sign-in

expect "a server that does not answer is two problems" 2 "$(check localhost:1 localhost:1 | grep -c 'localhost:1')"

expect "a certificate that ends soon is named" \
  "- شهادة الأمان للنطاق \`localhost:$short\` تنتهي خلال أقل من 14 يوماً ولم تتجدد." "$(check "localhost:$short" "$site")"

expect "an untrusted certificate counts as down" 1 \
  "$(CURL_CA_BUNDLE='' NO_PROXY=localhost CHECK_ATTEMPTS=1 bash "$here/check-site.sh" "$site" "$site" | grep -c 'لا يفتح')"

# The stand-in keeps one issue in the file "issue" (its newest list) and logs what it is asked to do.
mkdir bin
cat > bin/gh <<'GH'
#!/usr/bin/env bash
case "$1 $2" in
  "issue list") [ ! -f issue ] || echo 7 ;;
  "issue view") cat issue ;;
  "label create") echo "label" >> log ;;
  "issue create")
    shift 2
    while [ $# -gt 0 ]; do
      case "$1" in --body) printf '%s\n' "$2" > issue ;; --assignee) echo "create for $2" >> log ;; esac
      shift 2
    done ;;
  "issue comment") echo "comment $3" >> log; printf '%s\n' "$5" > issue ;;
  "issue close") echo "close $3" >> log; rm issue ;;
  *) echo "unexpected: $*" >> log; exit 1 ;;
esac
GH
chmod +x bin/gh

report() {
  : > log
  printf '%s' "$1" | PATH="$work/bin:$PATH" bash "$here/report.sh" someone > /dev/null
  xargs < log
}

one="- الأولى"
two="- الأولى
- الثانية"
expect "no problem and no issue: nothing happens" "" "$(report "")"
expect "the first problem opens an issue for the owner" "label create for someone" "$(report "$one
")"
expect "the issue names the problem" "$one" "$(head -1 issue)"
expect "the same problem is not told again" "" "$(report "$one
")"
expect "a further problem is told in the same issue" "comment 7" "$(report "$two
")"
expect "and not told again" "" "$(report "$two
")"
expect "the issue is closed when all is well" "close 7" "$(report "")"
expect "and stays closed" "" "$(report "")"

# The job that keeps the schedule on runs once a day, on a schedule of the workflow itself (ADR-0305).
workflow="$here/../../.github/workflows/site-monitor.yml"
daily=$(sed -n 's/^ *- cron: "\(.*\)"$/\1/p' "$workflow" | sed -n 2p)
expect "the schedule is kept on once a day" 1 "$(grep -cF "github.event.schedule == '$daily'" "$workflow")"

exit "$failed"
