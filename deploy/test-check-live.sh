#!/usr/bin/env bash
# Tests deploy/check-live.sh against local servers that curl reaches under the names of the platform.
set -euo pipefail

here=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d)
server=
trap '[ -z "$server" ] || kill "$server"; rm -r "$work"' EXIT
mkdir "$work/deploy"
cp "$here/check-live.sh" "$work/deploy/"
cd "$work"
failed=0

openssl req -x509 -newkey rsa:2048 -nodes -days 2 -subj /CN=site.test \
  -addext subjectAltName=DNS:site.test,DNS:www.site.test,DNS:api.site.test -keyout key.pem -out cert.pem 2> /dev/null

cat > server.py <<'PY'
import http.server, os, ssl, threading

class Handler(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        host, secure = self.headers["Host"], self.server.secure
        status, body, location = 200, "", None
        if not secure or host.startswith("www."):
            status, location = 308, "https://site.test" + self.path
        elif self.path == "/":
            body = "<title>ديارك</title>"
        elif self.path == "/robots.txt":
            body = "Sitemap: https://site.test/sitemap.xml"
        elif self.path == "/sitemap.xml":
            body = "<loc>https://site.test</loc>"
        # A file named after the host and the path holds another answer: its status, then its text.
        other = host + self.path.replace("/", "-")
        if secure and os.path.exists(other):
            status, body = open(other, encoding="utf-8").read().split(" ", 1)
            status, location = int(status), None
        self.send_response(status)
        if location:
            self.send_header("Location", location)
        # Without the length some versions of curl take the end of the answer for a lost connection.
        self.send_header("Content-Length", str(len(body.encode())))
        self.end_headers()
        self.wfile.write(body.encode())

    def log_message(self, *_):
        pass

def serve(kind):
    server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Handler)
    server.secure = kind != "plain"
    if server.secure:
        # Without a certificate the server gives up in the middle of the greeting, as Caddy does.
        context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
        if kind == "secure":
            context.load_cert_chain("cert.pem", "key.pem")
        server.socket = context.wrap_socket(server.socket, server_side=True, do_handshake_on_connect=False)
    threading.Thread(target=server.serve_forever).start()
    return server.server_port

ports = [serve(kind) for kind in ("secure", "plain", "bare")]
with open("ports.new", "w") as file:
    file.write(" ".join(map(str, ports)) + "\n")
os.rename("ports.new", "ports")
PY
python3 server.py 2> /dev/null &
server=$!
timeout 20 sh -c 'until [ -f ports ]; do sleep 0.1; done'
read -r secure plain bare < ports

# names [<name>:<port of https>]: where curl finds the names; one of them can lead elsewhere.
names() {
  echo 'noproxy = "*"' > .curlrc
  for name in site.test www.site.test api.site.test; do
    local port=$secure
    [ "${1%:*}" != "$name" ] || port=${1#*:}
    [ "$port" = nowhere ] || echo "connect-to = \"$name:443:127.0.0.1:$port\""
    echo "connect-to = \"$name:80:127.0.0.1:$plain\""
  done >> .curlrc
}
run() {
  status=0
  output=$(env CURL_HOME="$work" CURL_CA_BUNDLE="${trusted-$work/cert.pem}" bash deploy/check-live.sh "$@" 2>&1) || status=$?
}
# expect <what> <status> <number of ✗> <text that is there>
expect() {
  if [ "$status" = "$2" ] && [ "$(grep -c '^✗' <<< "$output")" = "$3" ] && [[ "$output" == *"$4"* ]]; then echo "ok      $1"; return; fi
  echo "FAILED  $1: ended with $status, and said:"
  echo "$output"
  failed=1
}
# answers <host-path> <status and text> <what> <text that is there>
answers() {
  printf '%s' "$2" > "$1"
  run
  expect "$3" 1 1 "$4"
  rm "$1"
}

names -; run
expect "without names it says how to give them" 1 0 "check-live.sh diyarak.app api.diyarak.app"
run site.test api.site.test
expect "a site that works" 0 0 "https://site.test/admin"
printf 'PORTAL_DOMAIN=site.test\nAPI_DOMAIN="api.site.test"\n' > deploy/.env
run
expect "the names come from the settings of the server" 0 0 "✓ يحوّل إلى site.test."

names www.site.test:nowhere; run; expect "a name that leads nowhere" 1 1 "✗ النطاق www.site.test لا يشير إلى أي خادم"
names api.site.test:1; run; expect "a server that refuses" 1 1 "✗ الخادم الذي يشير إليه api.site.test يرفض الاتصال"
names "site.test:$bare"; run; expect "no certificate yet" 1 1 "✗ الخادم رد على site.test دون شهادة أمان"
names -; trusted=/etc/ssl/certs/ca-certificates.crt run; expect "certificates that nobody trusts" 1 3 "✗ شهادة الأمان على api.site.test"

answers site.test-api-health "502 " "a portal that does not run" "logs --tail 50 portal"
answers site.test- "200 صفحة أخرى" "another page in its place" "ليست صفحة ديارك"
answers site.test-robots.txt "200 Sitemap: https://diyarak.app/sitemap.xml" "links to another domain" "لا تحمل النطاق site.test"
answers site.test-sitemap.xml "500 " "a broken sitemap" "✗ خريطة الموقع ردت بالرمز 500"
answers www.site.test- "200 parked" "www on another server" "✗ www.site.test لا يحوّل"
answers api.site.test-health-ready "503 " "an API without its database" "logs --tail 50 api"

exit "$failed"
