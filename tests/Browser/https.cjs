// Stands in front of the portal as Caddy does on the server. Safari, unlike Chrome, does not take the
// cookies of a signed-in visitor from http://localhost (ADR-0172).
const { execFileSync } = require("node:child_process");
const { mkdtempSync, readFileSync, rmSync } = require("node:fs");
const http = require("node:http");
const https = require("node:https");
const { tmpdir } = require("node:os");
const { join } = require("node:path");

const [port, target] = process.argv.slice(2).map(Number);
const folder = mkdtempSync(join(tmpdir(), "diyarak-"));
const [key, cert] = [join(folder, "key.pem"), join(folder, "cert.pem")];
execFileSync("openssl", ["req", "-x509", "-newkey", "rsa:2048", "-nodes", "-days", "2", "-subj", "/CN=localhost", "-addext", "subjectAltName=DNS:localhost", "-keyout", key, "-out", cert], { stdio: "ignore" });
const certificate = { key: readFileSync(key), cert: readFileSync(cert) };
rmSync(folder, { recursive: true });

https
  .createServer(certificate, (request, response) => {
    const headers = { ...request.headers, "x-forwarded-proto": "https", "x-forwarded-host": request.headers.host, "x-forwarded-for": "127.0.0.1" };
    // As a browser once did of itself (ADR-0318).
    if (headers["x-test-without-cookies"]) delete headers.cookie;
    else if (headers["next-action"] && request.url.startsWith("/my") && !/diyarak_(session|refresh)=/.test(headers.cookie ?? ""))
      console.error(`${request.method} ${request.url} came without a session. Its cookies: ${(headers.cookie ?? "none").replace(/=[^;]*/g, "")}`);
    const forwarded = http.request({ host: "127.0.0.1", port: target, path: request.url, method: request.method, headers }, (answer) => {
      response.writeHead(answer.statusCode, answer.headers);
      answer.pipe(response);
    });
    forwarded.on("error", (error) => {
      // Somebody who left a page ends its requests too: that is no fault.
      if (!response.destroyed) console.error(`${request.method} ${request.url} got no answer from the portal: ${error.message}`);
      response.destroy();
    });
    response.on("close", () => forwarded.destroy());
    request.pipe(forwarded);
  })
  .listen(port, "127.0.0.1");
