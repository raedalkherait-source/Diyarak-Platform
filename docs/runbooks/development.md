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

## Sign-in in Development

Sign-in with a code sent by email (ADR-0290) is disabled by default. To try it locally, store the settings as user
secrets so the signing key never lands in source control:

```bash
cd src/Hosts/Diyarak.Api
dotnet user-secrets set "Authentication:Email:Enabled" "true"
dotnet user-secrets set "Authentication:Email:Issuer" "https://localhost/diyarak"
dotnet user-secrets set "Authentication:Email:Audience" "diyarak-api"
dotnet user-secrets set "Authentication:Email:OtpSender" "DevelopmentLog"
dotnet user-secrets set "Authentication:Email:SigningKey" "$(openssl rand -base64 32)"
```

Apply migrations, start the API, then:

1. `POST /api/auth/email/request` with `{ "email": "name@example.com" }`.
2. Read the code from the API log line starting with `DEVELOPMENT ONLY: verification code`.
3. `POST /api/auth/email/verify` with `{ "email": "name@example.com", "code": "<code>" }`.
4. Send the returned `accessToken` as `Authorization: Bearer <token>` to the management routes.

The `DevelopmentLog` sender is refused outside the Development environment. Production uses the
`Smtp` sender, described below.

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

Moderation (ADR-0058) is available to users whose email address is listed in
configuration:

```bash
export Moderation__ModeratorEmails__0=name@example.com
```

Sign in to the portal with that address, then open `/admin`.

## Mail server

Production sends every message through one mailbox (ADR-0290). As environment variables, with the password in
your secret store:

```bash
Authentication__Email__OtpSender=Smtp
Messaging__Email__Host=smtp.example.com
Messaging__Email__Port=587
Messaging__Email__Security=StartTls
Messaging__Email__Username=name@example.com
Messaging__Email__Password=<secret>
Messaging__Email__From=name@example.com
Messaging__Email__FromName=ديارك
```

Port 465 goes with `Security=Tls`. `Security=None` works in Development only, for a mail server on the same
machine. `dotnet run -- test-email name@example.com` sends one message and says what the server answered.
