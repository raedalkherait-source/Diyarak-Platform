# Development Runbook

1. Install the SDK specified by `global.json`.
2. Copy `docker/.env.example` to `docker/.env` and change local passwords.
3. Run `./scripts/bootstrap.sh`.
4. Start dependencies with `docker compose --env-file docker/.env up -d` when needed.
5. Run `./scripts/verify.sh` before every pull request.

## Windows API startup

From PowerShell, start the existing PostgreSQL service and the Development API
with one command (Docker Desktop must already be running):

```powershell
.\scripts\start-api-dev.cmd
```

The Windows `.cmd` launcher invokes the adjacent PowerShell script with
`-NoProfile -ExecutionPolicy Bypass` for that child process only. It forwards
arguments and the script exit code; no persistent execution policy is changed.
This also works when direct `.ps1` execution is disabled.

The script locates the repository from its own path, requires the existing
`docker/.env`, checks Docker/Compose and the selected .NET SDK, starts only the
`postgres` service, waits up to 120 seconds for its configured health check,
then runs the API's `http` launch profile. The frontend is available at
`http://localhost:5227/app/` after the API reports it is listening.

To start/check PostgreSQL without launching a second API process:

```powershell
.\scripts\start-api-dev.cmd -DatabaseOnly
```

For a slower initial startup, override the bounded wait:

```powershell
.\scripts\start-api-dev.cmd -DatabaseOnly -DatabaseWaitSeconds 240
```

A missing environment file, unavailable Docker engine, failed Compose startup,
stopped/unhealthy container, or wait timeout stops the script before API launch.
It does not create or modify `.env`, display its contents, change credentials,
run migrations, or delete volumes. Existing PostgreSQL data is retained.
Stopping the API with Ctrl+C leaves PostgreSQL running for the next session.
If an API process is already running on port 5227, stop it first or use
`-DatabaseOnly`; the script does not stop another process.

## Read-only API readiness check

Once the Development API is listening, use a second PowerShell window:

```powershell
.\scripts\check-api-dev.cmd
$LASTEXITCODE
```

The check issues anonymous GET requests to the local frontend HTML, JavaScript,
CSS and public listing collection (`page=1&pageSize=1`). It reports HTTP status
and duration, verifies collection pagination metadata and, if an item exists,
checks its detail endpoint and matching identifier. An empty collection is a
successful check and skips the detail request. It prints no response bodies,
credentials or environment-file contents.

The check does not start/stop services, build the application, run migrations,
or change data. Success returns 0; HTTP, connection, timeout or invalid-response
errors return a nonzero exit code. It is not a replacement for browser/keyboard
checks or the full automated test suite. As with the startup launcher, the
Windows wrapper uses a child-process-only execution policy.

Optional local port and request timeout:

```powershell
.\scripts\check-api-dev.cmd -Port 5227 -TimeoutSeconds 30
```

## Full Windows verification

With the selected .NET SDK and Node.js (including `node --test`) installed:

```powershell
.\scripts\verify.cmd
$LASTEXITCODE
```

The Windows verifier resolves the repository from the script path, checks
required commands, then runs frontend behavior tests, .NET restore, formatting
verification, Release build and Release .NET tests. Every native command's exit
code is checked; the first failure stops later steps and yields a nonzero exit
code. The final success message is printed only after every step passes.
Node.js is required; frontend tests are not silently skipped. No npm install
or additional frontend dependencies are needed for these tests.

The existing generated `artifacts` cleanup is scoped to the repository. The
caller's working directory is restored afterward. Stop a running Development
API before the Release build to avoid file locking. The `.cmd` wrapper uses the
same process-only PowerShell execution policy as the other Windows launchers.
This verifier does not start services or invoke the live readiness check.

## Full Bash verification

With Bash, the selected .NET SDK and Node.js (including `node --test`) installed:

```bash
bash scripts/verify.sh
```

The Bash verifier runs the same frontend behavior tests, .NET restore,
formatting verification, Release build and Release .NET tests as the Windows
verifier. Required commands are checked before generated `artifacts` cleanup.
It resolves the repository from the script path, so an absolute script path
also works from another directory. Cleanup stays within the repository.

The first failing command stops verification with a nonzero exit code; the
final success message appears only after all steps pass. Frontend tests require
no npm install. The verifier does not start services or run live readiness checks.

## Phone sign-in in Development

Phone sign-in (ADR-0052) is disabled by default. To try it locally, store the settings as user
secrets so the signing key never lands in source control:

```bash
cd src/Hosts/Diyarak.Api
dotnet user-secrets set "Authentication:Phone:Enabled" "true"
dotnet user-secrets set "Authentication:Phone:Issuer" "https://localhost/diyarak"
dotnet user-secrets set "Authentication:Phone:Audience" "diyarak-api"
dotnet user-secrets set "Authentication:Phone:OtpSender" "DevelopmentLog"
dotnet user-secrets set "Authentication:Phone:SigningKey" "$(openssl rand -base64 32)"
```

Apply migrations, start the API, then:

1. `POST /api/auth/phone/request` with `{ "phoneNumber": "+963912345678" }`.
2. Read the code from the API log line starting with `DEVELOPMENT ONLY: verification code`.
3. `POST /api/auth/phone/verify` with `{ "phoneNumber": "+963912345678", "code": "<code>" }`.
4. Send the returned `accessToken` as `Authorization: Bearer <token>` to the management routes.

The `DevelopmentLog` sender is refused outside the Development environment. Production needs a
real SMS/WhatsApp `IOtpSender` adapter.

## Listing photo storage

Listing photos (ADR-0053) are stored on the local file system under
`<API content root>/App_Data/media` unless `Media:FileSystem:RootPath` is set. The directory is
git-ignored. Upload a photo for a Draft Listing you own with the raw image as the request body:

```bash
curl -X POST "http://localhost:5000/api/market/listings/<listingId>/photos" \
  -H "Authorization: Bearer <token>" \
  -H "Content-Type: image/jpeg" \
  --data-binary @photo.jpg
```

## Running the portal against the API

Per-client rate limits see the portal server as one client unless the API trusts it as a proxy.
When the portal and API run on the same machine:

```bash
export ReverseProxy__KnownProxies__0=127.0.0.1
export ReverseProxy__KnownProxies__1=::1
```

Only list addresses of proxies you operate. Forwarded headers from any other address are ignored.

## Moderators

Moderation (ADR-0058) is available to users whose verified phone number is listed in
configuration:

```bash
export Moderation__ModeratorPhoneNumbers__0=+963912345678
```

Sign in to the portal with that number, then open `/admin`.

## SMS gateway

Production phone sign-in uses the configurable HTTP gateway (ADR-0059). Two common shapes, as
environment variables (keep `ApiKey` in your secret store):

Query-string GET API with the key in a parameter:

```bash
Authentication__Phone__OtpSender=HttpGateway
Messaging__Sms__Http__Endpoint=https://sms-provider.example/api/send
Messaging__Sms__Http__Method=GET
Messaging__Sms__Http__Encoding=Query
Messaging__Sms__Http__Parameters__to={phoneLocal}
Messaging__Sms__Http__Parameters__text={message}
Messaging__Sms__Http__Parameters__key={apiKey}
Messaging__Sms__Http__ApiKey=<secret>
```

JSON POST API with a bearer token:

```bash
Authentication__Phone__OtpSender=HttpGateway
Messaging__Sms__Http__Endpoint=https://api.sms-provider.example/v1/messages
Messaging__Sms__Http__Method=POST
Messaging__Sms__Http__Encoding=Json
Messaging__Sms__Http__Headers__Authorization=Bearer {apiKey}
Messaging__Sms__Http__Parameters__recipient={phone}
Messaging__Sms__Http__Parameters__body={message}
Messaging__Sms__Http__ApiKey=<secret>
```

Form POST API with HTTP Basic authentication, for example Twilio. `BasicAuthUsername` is the API
key SID (`SK...`) and `ApiKey` is that key's secret; `From` is a Twilio phone number (or use
`Parameters__MessagingServiceSid=MG...` instead of `From`):

```bash
Authentication__Phone__OtpSender=HttpGateway
Messaging__Sms__Http__Endpoint=https://api.twilio.com/2010-04-01/Accounts/<AccountSid>/Messages.json
Messaging__Sms__Http__Method=POST
Messaging__Sms__Http__Encoding=Form
Messaging__Sms__Http__Parameters__To={phone}
Messaging__Sms__Http__Parameters__From=<twilio-number>
Messaging__Sms__Http__Parameters__Body={message}
Messaging__Sms__Http__BasicAuthUsername=<SK...>
Messaging__Sms__Http__ApiKey=<api-key-secret>
```

Twilio does not deliver to Syria since 2025-09-15 (ADR-0287), so it serves numbers of other countries
only. A Twilio trial account sends only to verified caller IDs and prefixes messages with a trial
notice. Check Twilio's country guidelines for coverage of the numbers you need to reach.

If the provider returns HTTP 200 for errors, set `Messaging__Sms__Http__SuccessBodyContains` to
text that appears only in successful responses. Check the provider's documentation for parameter
names and the number format it expects (`{phone}`, `{phoneDigits}` or `{phoneLocal}`).
