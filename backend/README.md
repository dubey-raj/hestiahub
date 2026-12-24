# Smart Society backend

The .NET 10 solution contains the API, Application, Domain, and Infrastructure projects.
It includes PostgreSQL configuration, Identity, and a society-access foundation. The owner
confirmed the production authentication checks on 2026-12-06. Active-membership society selection,
a deny-by-default authorization core, society-profile access, and Phase 3 society, premises,
membership, and permission management exist. Other resident and financial record policies remain
available through their dedicated modules; complaints and notices remain deferred.
Structured error responses and audit storage exist. Authentication and society-selection handler
outcomes, bearer challenges, and pre-handler rejections on endpoints with audit metadata are
audited after rate limiting. Rate-limit rejections are logged without database writes; requests
rejected upstream or before routing can bypass application audit. Resident, billing, payment, report, export, and notification operations integrate audit with
their protected workflows. If a response has already started, an audit persistence
failure cannot replace its HTTP status, and the connection is aborted instead.
Do not deploy this work until production configuration and the remaining security controls have
been verified.

The financial transaction foundation stores a server-computed SHA-256 request fingerprint and
the resulting status and JSON body, scoped by society, authenticated actor, operation, and
submission identifier. It rechecks authorization before execution or replay, rejects conflicting
reuses, and commits the financial changes, outcome, and audit together. Financial endpoints
must use a fresh scoped database context, derive the actor and operation on the server, supply
a read-only authorization callback and canonical request fingerprint, and make all changes
through that same context without committing their own transaction or performing external side
effects. Discard the context after a failed transaction. Feature implementations must additionally
enforce record visibility and serialize conflicting operations on a flat. Billing and payment
endpoints now use this foundation. Invoice and payment notifications are attempted only after
commit and are best-effort: failures are logged and cannot roll back or change a committed
financial response. Replayed submissions do not resend notifications.

## Build and publish hosts independently

The backend has two API hosts:

- `SmartSociety.Api` remains `net10.0` and is the existing IIS/container host.
- `SmartSocietynet48.Api` is an additive `net48` IIS host.
- `SmartSociety.Domain` and `SmartSociety.Application` are shared
  `netstandard2.0` assemblies consumed by both dependency graphs.
- `SmartSociety.Infrastructure` remains the EF Core 10 and migration owner;
  `SmartSocietynet48.Infrastructure` contains only net48-specific adapters and
  performs no schema migration.

Prerequisites for the full solution build are the .NET 10 SDK plus the .NET
Framework 4.8 targeting/reference support and ASP.NET build support on the
machine producing the IIS artifact. The existing API can still be restored and
published directly with only its current .NET 10 dependency set.

From a Visual Studio Developer PowerShell in this directory:

```powershell
dotnet tool restore
msbuild SmartSociety.sln -restore -p:Configuration=Release
dotnet publish .\SmartSociety.Api\SmartSociety.Api.csproj `
  -c Release -o ..\artifacts\SmartSociety.Api
msbuild .\SmartSocietynet48.Api\SmartSocietynet48.Api.csproj `
  -p:Configuration=Release -p:DeployOnBuild=true -p:PublishProfile=Compatibility
```

The net48 `Compatibility` profile places its independent IIS output at
`artifacts\SmartSocietynet48.Api`; the .NET 10 publish must remain separate.
Use Visual Studio MSBuild for the classic net48 web application. The live
manual host checks remain separate from build and publish results.

Provide the `ConnectionStrings__Society` environment variable through secure
configuration before starting either API or invoking EF tooling. The existing API also
requires `Authentication__Issuer`, `Authentication__Audience`, a high-entropy
`Authentication__SigningKey` of at least 32 UTF-8 bytes, and `AllowedOrigins__0` (an exact
HTTPS origin without a trailing slash). Do not commit connection strings,
signing keys, passwords, or other credentials.

The net48 host uses the protected configuration named in
[`docs/net48-api-deployment.md`](../docs/net48-api-deployment.md), including a
separate `Authentication__AntiforgeryKey`. Follow
[`docs/deployment-operations.md`](../docs/deployment-operations.md) for
independent deployment and rollback; only `SmartSociety.Infrastructure` owns
EF migrations.

Gmail email delivery is optional per society and enabled only when that society has a
`Notifications:Email:Societies:<society-id>:SenderEmail` entry and corresponding
`AppPassword`. Supply these values through environment variables or the deployment secret
store only, for example
`Notifications__Email__Societies__<society-id>__SenderEmail` and
`Notifications__Email__Societies__<society-id>__AppPassword`. The optional sender display name
uses `Notifications__Email__Societies__<society-id>__SenderName`. Global host settings are
`Notifications__Email__Host` (`smtp.gmail.com`), `Notifications__Email__Port` (`587`), and
`Notifications__Email__EnableSsl` (`true`). Only Gmail TLS settings are accepted. App passwords
are never persisted, logged, or returned by the API. Delivery failures are persisted and exposed
only through the society administrator's authorized email-failure endpoint.
Invoice-issued emails use the maintenance-bill template and attach the generated invoice PDF.
Payment-recorded emails use the payment-receipt template and attach the generated receipt PDF.

Phase 9 endpoints are society-scoped under `/api/v1/societies/{societyId}`:
`GET /dashboard`, `GET /reports/{reportType}`, `GET /reports/{reportType}/export`, and
`GET /notifications/email-failures`. The authenticated user's inbox is available at
`GET /api/v1/me/notifications`; it derives the recipient from the authenticated identity and
includes the unread count. Use `PATCH /api/v1/me/notifications/{notificationId}/read` to mark
one notification read, or `PATCH /api/v1/me/notifications/read` to mark all of the current
user's notifications read. The notifications page can delete read entries with
`DELETE /api/v1/me/notifications/{notificationId}`; unread entries cannot be deleted.
Supported report types are
`collection`, `dues`, `payment-history`, and `occupancy`. Report and export filters are
`from`, `to`, `page`, `pageSize`, `sort`, and `direction`; exports additionally require
`format=pdf|xlsx`. Exports use the same page, filters, sort, and permissions as the JSON report.

### Local launch profile

The `SmartSociety` launch profile in `SmartSociety.Api\Properties\launchSettings.json` starts
the API at `https://localhost:5197` in Development and allows the frontend origin
`https://localhost:5173`. Replace `<SET_PASSWORD>` with the local PostgreSQL password and
`<SET_SIGNING_KEY>` with a securely generated signing key of at least 32 bytes. For example,
generate a key locally with:

```powershell
[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
```

Resident and document operations additionally require `Documents__RootDirectory`. It must be an
absolute, already-existing private directory outside the application and public web roots.
Create it with access restricted to the API service identity and no execute permission for
documents. Development launch profiles may point to a local restricted directory; production
must configure persistent protected storage. Upload endpoints remain unavailable when this path
is absent or invalid. Files are not malware-scanned in the MVP and must not be represented as
malware-free.

Paste the result directly into the local profile; do not share it. The profile's database name,
username, and origin may be changed to match your local setup. If PostgreSQL uses the existing
local `trust` configuration, remove the `Password` part of the connection string; use only
synthetic data because a password does not secure `trust` authentication.

The local launch settings file is Git-ignored because it can contain secrets. Never commit or
share the filled-in file. If it is missing, copy
`SmartSociety.Api\Properties\launchSettings.template.json` to
`SmartSociety.Api\Properties\launchSettings.json` and fill in the placeholders. This profile
is for local development only, not production.

Ensure an ASP.NET Core HTTPS development certificate is trusted, then run from `backend`:

```powershell
dotnet dev-certs https --check --trust
dotnet run --project .\SmartSociety.Api\SmartSociety.Api.csproj --launch-profile SmartSociety
```

If the certificate is not trusted, run `dotnet dev-certs https --trust` and approve the
local trust prompt.

Launch-profile environment variables override matching variables in the parent shell. Use
`--no-launch-profile` when supplying configuration through the shell instead.

### Swagger UI

Swagger is enabled in the committed configuration. Open `https://localhost:5197/swagger`
for interactive API documentation, or set `Swagger__Enabled=false` to disable it.
Swagger exposes API metadata without authentication; restrict access at the server or network
in production. To call protected endpoints, use **Authorize** and enter an access token from
login; do not share the token.

Login, refresh, and logout also require antiforgery protection. In the same Swagger browser
session, first execute `GET /api/v1/auth/antiforgery`, then copy its `requestToken` into the
`X-CSRF-TOKEN` header field when calling those endpoints. Login sets the refresh cookie used
by refresh and cookie-only logout. Swagger uses cookie-only logout; other clients that send a
bearer token with logout must obtain the antiforgery token with that same bearer identity.

Successful login and refresh responses contain a signed access token with a 15-minute lifetime.
In addition to subject and session identifiers, the token contains `platform_admin` as the
lowercase string `true` or `false`, derived from the Identity `PlatformAdministrator` role.
It also contains `society_roles` as a compact JSON object keyed by society UUID. Each value is
an effective, distinct list of society role strings from active memberships whose assignment
range includes the current India-local date. The assignment bounds are inclusive, and
`PlatformAdministrator` is never emitted as a society role. For example:

```text
platform_admin: "true"
society_roles: "{\"6f33c6f1-bc55-4e86-b38d-87b61e3f42d8\":[\"SocietyAdministrator\",\"Treasurer\"]}"
```

These claims are refreshed at login and token refresh for client navigation only. They are never
used as an API authorization boundary: every protected request continues to verify current
server-side membership, effective role, permissions, and record visibility.

The API requires HTTPS, including for local authentication. Configure an HTTPS listener and
certificate before starting it, for example with `ASPNETCORE_URLS=https://localhost:5187`.
Authentication cookies use `SameSite=Strict`, so the frontend must be served from a same-site
HTTPS origin. Proxy deployments must preserve the original HTTPS scheme through a trusted
proxy configuration.

Authentication endpoints are enabled in the committed configuration. Set
`Authentication__EnableEndpoints=false` until deployment and security review are complete.
For local development only, `Authentication__EnableUnverifiedEndpoints=true` is also
available when `ASPNETCORE_ENVIRONMENT=Development`; production refuses that option.

The owner selected direct HTTPS, metadata-only application logs, and a single-server general
limit of 120 requests per IP per minute. Authentication routes retain their stricter limit of
20 per IP per minute. Do not place the application behind a proxy without first configuring and
verifying trusted forwarded headers and rate-limit client identification.

Production application logs contain severity, component, event ID/name, exception type, and, where available,
trace ID and status. They do not include log messages, SQL, parameter values, or exception stacks.
Development logging may contain message and exception details and must be treated as sensitive.
Database error-detail and parameter logging connection settings are rejected. EF migration tooling
and operating-system or hosting diagnostics are separate from the application logger and must be
handled as potentially sensitive.

### Production authentication configuration

The production opt-in `Authentication__EnableEndpoints=true` requires an explicit `AllowedHosts`
list, a base64 signing key containing at least 32 randomly generated bytes, a PostgreSQL password,
and a persistent data-protection key directory with a password-protected certificate. Set
`DataProtection__KeyDirectory`, `DataProtection__CertificatePath`, and
`DataProtection__CertificatePassword` through secure configuration. Paths must be absolute and
already exist. Restrict the directory, certificate, and configuration to the service identity;
back up the encrypted key ring and certificate according to the operator's recovery policy.
Protect the TLS listener with a valid certificate and verify direct HTTPS before enabling access.
Use a private PostgreSQL connection; remote hosts require `SSL Mode=VerifyFull` and a trusted
server certificate. Local PostgreSQL must also use secure authentication, not `trust`. A password
in the connection string does not prove that the server requires one: the operator must verify
the server's authentication rules independently.

These settings are safeguards, not proof of deployment readiness. Configure and verify the
production environment before enabling the opt-in. The local `trust` database is for synthetic
development data only.

For deployment configuration, one-time production SQL scripts, coordinated backups, and recovery, see
[`docs/deployment-operations.md`](../docs/deployment-operations.md). Deployment support does not
replace the required production-readiness and security review.

The owner chose manual database provisioning for the first platform administrator. The
command-line bootstrap below creates the identity using ASP.NET Core Identity password hashing.
The platform role permits access to society profiles but does not grant society-record access.

## Initial platform administrator

After applying the migration and configuring the settings above, an operator using the local
launch profile can provision the first identity manually from a terminal:

```powershell
dotnet run --project .\SmartSociety.Api\SmartSociety.Api.csproj --launch-profile "SmartSociety Provision First Administrator"
```

When configuration is supplied through environment variables instead, use:

```powershell
dotnet run --no-launch-profile --project .\SmartSociety.Api\SmartSociety.Api.csproj -- --provision-first-platform-admin
```

Run this command from `backend`. It prompts for an email and password; the password is hidden
when typed in an interactive terminal. Do not put credentials in command arguments, source
files, or chat. Identity validates the password and stores only its password hash. The
command creates the `PlatformAdministrator` Identity role and assigns it to the new user in a
single transaction. It refuses to run if any users or that role already exist, and it does not
start the HTTP server. Other administrator-management workflows are not implemented.

Provisioning the platform role does not grant access to resident, financial, or other protected
society records. Only use synthetic credentials on a development database that permits
`trust` access.

## Manual authentication check

These steps use PowerShell 7 (`pwsh`), the local development database and a synthetic account.
Do not use a real password or personal data: local PostgreSQL accepts passwordless connections.

In a PowerShell 7 terminal, run from `backend`:

```powershell
Set-Location C:\Raj\RnD\scm\backend
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = 'https://localhost:5197'
$env:ConnectionStrings__Society = 'Host=127.0.0.1;Port=5432;Database=smart_society_local;Username=smart_society_app'
$env:Authentication__Issuer = 'SmartSocietyDevelopment'
$env:Authentication__Audience = 'SmartSocietyDevelopment'
$env:Authentication__SigningKey = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
$env:Authentication__EnableUnverifiedEndpoints = 'true'
$env:AllowedOrigins__0 = 'https://localhost:5173'
```

If no user has been provisioned in this database, create a synthetic first administrator:

```powershell
dotnet run --no-launch-profile --project .\SmartSociety.Api\SmartSociety.Api.csproj -- --provision-first-platform-admin
```

Enter an email such as `local-admin@example.invalid` and a synthetic password meeting Identity's
password rules. Remember them for the next step. The command refuses to run again if users
already exist; in that case, use the existing synthetic account rather than rerunning it.
Then start the API in the same terminal:

```powershell
dotnet run --no-launch-profile --project .\SmartSociety.Api\SmartSociety.Api.csproj
```

Leave that terminal running. In a second PowerShell 7 terminal, enter the same synthetic email
and password when prompted:

```powershell
$base = 'https://localhost:5197/api/v1/auth'
$csrf = Invoke-RestMethod "$base/antiforgery" -SessionVariable web -SkipCertificateCheck
$email = Read-Host 'Synthetic administrator email'
$password = Read-Host 'Synthetic administrator password' -AsSecureString
$plain = [System.Net.NetworkCredential]::new('', $password).Password
$body = @{ email = $email; password = $plain } | ConvertTo-Json -Compress
$csrfHeader = @{ 'X-CSRF-TOKEN' = $csrf.requestToken }
$login = Invoke-RestMethod "$base/login" -Method Post -WebSession $web -Headers $csrfHeader -ContentType 'application/json' -Body $body -SkipCertificateCheck
Remove-Variable password, plain, body
$authHeader = @{ Authorization = "Bearer $($login.accessToken)" }
$active = Invoke-WebRequest "$base/session" -Headers $authHeader -SkipCertificateCheck
Write-Host "Active session: $($active.StatusCode) (expected 204)"
$societies = Invoke-RestMethod 'https://localhost:5197/api/v1/me/societies' -Headers $authHeader -SkipCertificateCheck
Write-Host "Active society memberships: $($societies.total) (expected 0 for a new account)"
$refresh = Invoke-RestMethod "$base/refresh" -Method Post -WebSession $web -Headers $csrfHeader -SkipCertificateCheck
Write-Host "Refresh returned a token: $(-not [string]::IsNullOrWhiteSpace($refresh.accessToken)) (expected True)"
$logout = Invoke-WebRequest "$base/logout" -Method Post -WebSession $web -Headers $csrfHeader -SkipCertificateCheck
Write-Host "Logout: $($logout.StatusCode) (expected 204)"
$revoked = Invoke-WebRequest "$base/session" -Headers $authHeader -SkipCertificateCheck -SkipHttpErrorCheck
Write-Host "Signed-out session: $($revoked.StatusCode) (expected 401)"
Remove-Variable login, refresh, authHeader, web
```

`-SkipCertificateCheck` is only for this loopback development check; never use it for production
connections. The signing key above is temporary, so restarting the API invalidates prior access
tokens. Stop the API with Ctrl+C when finished. Do not send passwords, cookies or tokens in chat.

The frontend uses a bearer token when signing out. If a bearer token is supplied to logout,
the API requires it to match the refresh-cookie session, and the antiforgery request token must
be obtained with that same bearer identity. Existing cookie-only logout remains supported.

`GET /api/v1/me/societies` returns only active memberships for the authenticated user. It
does not grant access to other society records. Society-profile `GET` and `PATCH` require
either the platform administrator role or an active, effective society administrator role with
the exact `SocietyProfile` / `Read` or `SocietyProfile` / `Update` grant. Unauthorized and
missing profiles return 404. The owner approved editing name, address and financial-year
definition, and deferred initial society-administrator assignment. Resident, billing, payment,
report, and export policies are registered; other records remain denied. Future policies must
load the resource within its society and enforce the approved role and visibility restrictions.

Phase 3 adds platform-only society registration and society-scoped building, wing, floor, flat,
membership, and permission operations. A society administrator needs active membership,
effective dates, an exact resource/action grant, and a registered policy for every operation.
The platform role alone cannot read or manage society records. Parent references are constrained
within the same society. Self-role assignment, grants the actor does not hold, and expansion of a
role the actor holds are rejected. Successful and denied operations are audited.

The platform administrator can list registered societies and create the initial society
administrator from the Phase 3 profile screen. This is allowed only while that society has no
SocietyAdministrator assignment. The operation creates the Identity account with ASP.NET Core
password hashing, membership, effective role assignment, and the approved Phase 3 default grants
in one database transaction with its audit event. Later society users must be assigned through
the memberships workflow. `POST /api/v1/societies/{societyId}/users` creates a new Identity
account and atomically assigns one membership role for an active, effective SocietyAdministrator
holding `SocietyMembership` / `Create`. Its request contains `email`, `password`, `role`,
`effectiveFrom`, and optional `effectiveUntil`; the response never contains the password.
Identity validates the password and unique email. A role must be in `SocietyRoleNames.Assignable`,
and actor self-role assignment is rejected. The Identity user, membership, assignment, and audit
event use the same database context and transaction, so any failed step rolls all writes back.
A platform administrator remains unable to manage premises unless explicitly given a society
role.

Resident operations enforce the role matrix and deny by default. Society administrators manage
the resident register and contacts; treasurers receive resident names only; owners and tenants
can see their own linked resident record and authorized flat history. Directory visibility can
expose only approved non-sensitive fields to an explicit assignable role. Emergency contacts
and resident documents are never directory fields.

Document uploads accept PDF, JPEG, PNG, DOCX, and XLSX up to 5 MB. The server validates the
declared extension/media type, file size, and binary signature, generates a storage name, and
stores each society in its own private subdirectory. Downloads require the document resource
policy and never expose the storage path. Uploaded and audited changes commit together; if the
database operation fails, the temporary or final file is removed. Files are retained and no
automatic deletion is performed. Malware scanning is not performed in the MVP.
The memberships endpoint is not account creation: it requires an existing Identity user ID and
is available only to an authorized society administrator. Use `POST
/api/v1/societies/{societyId}/initial-administrator` (the Profile screen form) for the first
account.

## Local PostgreSQL status

The initial Identity migration was applied to `smart_society_dev` and to the dedicated
`smart_society_local` development database owned by `smart_society_app` on 2026-12-06.
The society-access, membership-status, and society-premises migrations were also applied to
`smart_society_local`. Their tables store societies, premises, memberships, role assignments,
and permission definitions; they do not authorize requests on their own. The audit-foundation
migration has also been applied locally. The audit writer stages an event in the current
database unit of work; a caller must commit it, and financial operations must commit their
event together with the financial changes. Authentication and society-selection handlers record
their outcomes and bearer challenges are recorded; failed audit writes prevent successful
responses. Future callers must use
identity IDs and fixed action and resource names, never credentials, personal values, request
bodies, or arbitrary error details. Rate-limit rejections are logged as metadata rather than
written to the database so rejected traffic cannot bypass the limiter to generate audit writes.
Manual HTTPS checks using a temporary identity covered login, antiforgery,
refresh-token rotation and replay rejection, sign-out, and browser-origin restrictions.
The protected `GET /api/v1/auth/session` endpoint also verifies that a bearer token belongs
to an active session and an account permitted to sign in; it returns 204 without society data
and rejects revoked sessions and locked accounts.
The owner also confirmed the documented manual authentication check.
The automated verification's temporary identity and session were removed. The manual check
may leave a synthetic administrator in `smart_society_local`.
These checks do not make the authentication implementation production-ready.

The owner intentionally retained `trust` authentication for local development. Any local
process can impersonate PostgreSQL users, including the administrator. Use the local databases
only for disposable, non-sensitive development data. Do not put real credentials, resident
information, or financial information in them. This is not a deployment configuration; secure
authentication and a dedicated account are required for deployment.

To secure a local database, coordinate authentication changes with other users of the server.
The `postgres` and `smart_society_app` roles already exist locally with SCRAM password hashes.
For a new installation, in `psql` as the PostgreSQL administrator, set passwords using
interactive prompts and create a new development database:

```sql
SET password_encryption = 'scram-sha-256';
\password postgres
CREATE ROLE smart_society_app LOGIN;
\password smart_society_app
CREATE DATABASE smart_society_local OWNER smart_society_app;
SHOW hba_file;
```

Choose different names if the example role or database already exists; do not overwrite
existing objects. Update the applicable loopback rules in the displayed `pg_hba.conf` from
`trust` to `scram-sha-256`, respecting PostgreSQL's first-matching-rule order. Reload the
configuration with `SELECT pg_reload_conf();` and confirm that passwordless connections
are rejected and the dedicated role can connect with its password. This change can affect
other local users and applications.

Provide the dedicated connection string using secure configuration, then apply the migration
to the new database from `backend`:

```powershell
dotnet tool run dotnet-ef database update --project .\SmartSociety.Infrastructure\SmartSociety.Infrastructure.csproj --startup-project .\SmartSociety.Api\SmartSociety.Api.csproj
```

The EF command starts the API for configuration, so it also requires the authentication and
origin settings described above. Do not place passwords or keys in source files or chat.

Current-scope policy approvals are recorded in the feature artifacts. Complaints and notices
remain deferred under their separate specifications. Production readiness still requires the
deployment prerequisites and remaining risks documented in
`specs/001-smart-society-mvp/plan.md`.
