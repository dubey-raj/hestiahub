# Smart Society backend

The .NET 10 solution contains the API, Application, Domain, and Infrastructure projects.
It includes Identity and a society-access foundation. The owner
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

Both hosts implement the same username-based account contract. Society
registration atomically creates `<society-prefix>_admin`, society role and unit
accounts use the documented prefix conventions, and email remains optional contact
data. Newly created or reset accounts require a password change before a normal
session is issued. The platform reset endpoint returns its generated temporary
password once and must never write it to audit or application logs.

The feature 009 SQL migration adds credential state, canonical household assignments,
tenant approval requests, unit prefixes/statuses, and immutable invoice recipient
snapshots. Apply it through the .NET 10 Infrastructure owner only; the net48 host uses
the resulting schema through its Dapper stores. Legacy Ownership and Occupancy records
are migration sources and compatibility projections, not parallel write paths.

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

## SQL Server database setup

The migration to SQL Server is in progress. Neither host is ready for deployment:
cross-host review and separately approved behavioral and concurrency verification
remain outstanding.

The schema owner is `SmartSociety.Infrastructure`; the net48 host must not apply
separate migrations. An operator prepares the database using
[`db/sqlserver-setup.sql`](db/sqlserver-setup.sql) in one SSMS query window. The script
requires SQL Server 2022 or newer, database compatibility level 150 or newer, and
database `CONTROL` permission. Confirm the selected database and an exclusive
maintenance window, then set `@ExpectedDatabase` and `@ConfirmDestructiveReset`
in the script before execution.

**Destructive:** Setup deletes and recreates its marked application tables and all
their data, including accounts and financial records. It transfers no existing data
and creates no administrator. Existing unmarked objects, incompatible ownership,
external dependencies, explicit object permissions, or active database DDL triggers
stop setup for review; do not remove unrelated objects to force a rerun. Obtain the
first administrator through the approved external provisioning process.

After schema setup, run [`db/sqlserver-seed-master-data.sql`](db/sqlserver-seed-master-data.sql)
to create the global `PlatformAdministrator` Identity role. The script can also be
rerun with an existing society ID to seed that society's default role-permission
matrix. Society roles are assignment values, not additional ASP.NET Identity roles.

Setup uses one transaction with visible errors. After a failure, inspect the error
and transaction state, resolve the cause with the database owner, and check the
schema and ownership markers before deciding whether to retry. If connectivity is
lost or the server is interrupted, reconnect and inspect the database instead of
assuming the outcome or immediately rerunning. A successful fresh setup prints
`HestiaHub SQL Server setup completed successfully.`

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
`https://localhost:5173`. Replace `<SET_PASSWORD>` with the SQL Server login password and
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
username, and origin may be changed to match your local setup. Remote SQL Server connections
require encryption and a trusted, hostname-matching certificate.

The local launch settings file is Git-ignored because it can contain secrets. Never commit or
share the filled-in file. If it is missing, copy
`SmartSociety.Api\Properties\launchSettings.template.json` to
`SmartSociety.Api\Properties\launchSettings.json` and fill in the placeholders. This profile
is for local development only, not production. An existing ignored profile is not updated
by the migration; replace any PostgreSQL connection setting with a protected SQL Server
connection, or run with `--no-launch-profile` and protected environment settings.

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
list, a base64 signing key containing at least 32 randomly generated bytes, a SQL Server password,
and a persistent data-protection key directory with a password-protected certificate. Set
`DataProtection__KeyDirectory`, `DataProtection__CertificatePath`, and
`DataProtection__CertificatePassword` through secure configuration. Paths must be absolute and
already exist. Restrict the directory, certificate, and configuration to the service identity;
back up the encrypted key ring and certificate according to the operator's recovery policy.
Protect the TLS listener with a valid certificate and verify direct HTTPS before enabling access.
Use a private SQL Server connection; remote hosts require `Encrypt=True`,
`TrustServerCertificate=False`, and a trusted, hostname-matching server certificate.
The operator must verify the server's authentication rules independently.

These settings are safeguards, not proof of deployment readiness. Configure and verify the
production environment before enabling the opt-in.

For deployment configuration, one-time production SQL scripts, coordinated backups, and recovery, see
[`docs/deployment-operations.md`](../docs/deployment-operations.md). Deployment support does not
replace the required production-readiness and security review.

## Initial platform administrator

After applying the migration, use
[`db/sqlserver-create-first-platform-admin.sql`](db/sqlserver-create-first-platform-admin.sql)
to provision the first identity. The script requires a precomputed ASP.NET Core Identity
password hash and runs only when the target database has no application users.
The platform role permits access to society profiles but does
not grant society-record access.

Keep the plaintext password outside the repository. The SQL script stores only the supplied
Identity hash. It creates the user and role assignment atomically and refuses to alter an
existing identity database.

Provisioning the platform role does not grant access to resident, financial, or other protected
society records. External provisioning remains an independently managed dependency.

## Authentication and society access

SQL Server authentication behavior requires the separately approved behavioral
verification phase before production use.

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

## SQL Server migration status

The local verification database was prepared once with the setup script; it is not
evidence of host interoperability or production readiness. See the
[migration quickstart](../specs/008-migrate-sql-server/quickstart.md) for status.

Current-scope policy approvals are recorded in the feature artifacts. Complaints and notices
remain deferred under their separate specifications. Production readiness still requires the
deployment prerequisites and remaining risks documented in
`specs/001-smart-society-mvp/plan.md`.
