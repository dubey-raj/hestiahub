# SmartSocietynet48.Api deployment

## Purpose

`SmartSocietynet48.Api` is an additive IIS/.NET Framework 4.8 host. The existing
`SmartSociety.Api` remains the .NET 10 deployment. EF Core migrations are for
development; production schema changes are applied using reviewed one-time SQL
scripts.

## Prerequisites

- Windows Server with IIS and a dedicated .NET Framework 4.8 application pool.
- A build machine with Visual Studio and its ASP.NET and web development
  workload, the .NET 10 SDK, and the .NET Framework 4.8 targeting pack.
  Building the full solution requires all current
  project toolchains even though the published IIS artifact is net48-compatible.
- A valid HTTPS certificate and an exact allowed frontend origin.
- SQL Server 2022 or newer at database compatibility level 150 or newer,
  using a least-privileged SQL login and the supported Microsoft.Data.SqlClient driver.
- A persistent document root outside the IIS application directory.
- Protected process configuration for issuer, audience, JWT signing key,
  antiforgery key, connection string, document root, allowed origins, and optional
  SMTP credentials.
- A database schema compatible with the release, prepared using reviewed
  one-time SQL scripts in production.

## Safety boundaries

- Do not install or publish `SmartSociety.Api` assemblies into the net48 application.
- Do not apply EF Core migrations from `SmartSocietynet48.Api`.
- Keep antiforgery and host-specific protection material separate.
- Use HTTPS and database transport security in production. Remote SQL Server
  connections require encryption and validated server certificates.
- Production remains blocked until the separately approved behavioral and
  concurrency verification phase and all deployment prerequisites are complete.

## Build and publish

### Frontend-only update

When the API is already published, build only the same-origin frontend:

```powershell
.\scripts\publish-iis-frontend.ps1 -OutputPath C:\deploy\smart-society\frontend-001
```

The script creates a clean production build with inherited `VITE_*` values removed,
so the browser calls `/api/v1` on the current HTTPS host. Copy the contents of the
generated frontend directory into the IIS application's published root. Preserve
the API's `Web.config`, `bin` and `Global.asax`; do not replace the backend
configuration with a frontend `Web.config`.

The net48 API's request fallback already serves `index.html` for frontend routes
while leaving `/api` routes for Web API.

### Combined build

From a Visual Studio Developer PowerShell at the repository root:

```powershell
.\scripts\publish-iis-net48.ps1 -OutputPath C:\deploy\smart-society\release-001
```

Use Visual Studio Developer PowerShell for the classic .NET Framework web
application; `dotnet publish` does not supply its web application targets. The
script restores frontend dependencies, creates a clean Vite production build,
publishes the net48 API, and combines both in a new IIS directory. Binaries are
under `bin`; `Web.config`, `Global.asax`, `index.html`, and frontend assets are at
the application root. API requests use the same origin through `/api`, so no
production `VITE_API_ORIGIN` is required.

Choose a new output path for every release. The script refuses to overwrite an
existing directory and rejects local Vite environment files. After publishing,
replace protected placeholders only in the staged `Web.config`, inspect the
package, and upload that package to IIS. Do not combine this directory with a
`SmartSociety.Api` .NET 10 publish.

Build and publish results alone do not demonstrate a configured IIS site or live
SQL Server interoperability.

## Run locally in Visual Studio

Open `backend\SmartSociety.sln`, set `SmartSocietynet48.Api` as the startup
project, and select IIS Express. The project uses `https://localhost:44377/`;
trust the IIS Express development certificate if prompted. Supply the protected
configuration below to the Visual Studio process before launching it, including
an existing document directory outside the project. Restart Visual Studio after
changing process environment variables. Endpoints are enabled in the committed
configuration and require a compatible SQL Server schema. Set
`Authentication__EnableEndpoints=false` until the host is ready.

Swagger is enabled in the committed configuration. Open
`https://localhost:44377/swagger` after configuring the host and enabling
endpoints. Set `Swagger__Enabled=false` to disable it; Swagger is also
unavailable when endpoints are disabled. Swagger exposes API metadata without
authentication, so restrict access at the server or network in production.
The Web API 2 Swagger UI expects `Bearer <access-token>` in its authorization field.
Its assets and API requests are restricted to the same origin; the external
Swagger validator is disabled.
For login, refresh, and logout, first call `GET /api/v1/auth/antiforgery` in
the same browser session and supply its request token as `X-CSRF-TOKEN`.

## Protected configuration

Configuration values whose names are shown with `:` are read with the
`System.Configuration` key. Environment-variable equivalents use `__` instead
of `:` and take precedence where supported.

| Value | Requirement |
|---|---|
| `ConnectionStrings__Society` | Supply through the protected process environment or replace the placeholder in the deployed `Web.config` with a least-privileged SQL login and password. Remote connections require `Encrypt=True;TrustServerCertificate=False` and a trusted, hostname-matching certificate. |
| `Authentication__Issuer`, `Authentication__Audience` | Exact JWT issuer and audience used by the existing host. Do not add wildcard values. |
| `Authentication__SigningKey` | Protected value with at least 32 UTF-8 bytes. It may be supplied through the process environment or the deployed `Web.config`, and must match the logical key used for interoperable JWTs. |
| `Authentication__AntiForgeryKey` | Protected value with at least 32 UTF-8 bytes. It may be supplied through the process environment or the deployed `Web.config`. Keep it host-specific and separate from JWT signing and ASP.NET Core data-protection material. Preserve it during recycles; rotating it requires a coordinated restart. |
| `Authentication__EnableEndpoints` | The committed default is `true`. Override to `false` until HTTPS, configuration, schema, database, document and security review are complete. |
| `Swagger__Enabled` | The committed default is `true`, including production. Override to `false` to disable Swagger, or restrict access at the server or network. |
| `Diagnostics__DetailedErrors` | Defaults to `true` for IIS troubleshooting and writes exception and stack details to the IIS trace log and `App_Data\HestiaHubLogs\server-errors-YYYYMMDD.log`. Client responses remain sanitized. Restrict log access and set it to `false` after diagnosis if detailed server-side logging is no longer required. |
| `Cors__AllowedOrigins` | Semicolon-separated exact HTTPS origins. No credentials, query, fragment, path, wildcard, or trailing slash are accepted. |
| `Documents__RootDirectory` | The committed `Web.config` uses `uploaded-docs` beneath the IIS application root and creates it at startup when needed. IIS blocks direct requests to this hidden segment. An absolute external directory is also supported. Grant the application-pool identity only required read/write access and no execute rights for uploads. |
| `Payments__RecipientVpa` | The permitted recipient UPI VPA supplied through protected operational configuration when UPI requests are enabled. |
| `Smtp__Host`, `Smtp__Port`, `Smtp__EnableSsl`, `Smtp__UserName`, `Smtp__FromAddress` | Optional SMTP delivery settings. Require TLS when configured. |
| `Smtp__Password` | Optional process-environment secret. Never place it in `Web.config`, app content, command arguments, logs, or deployment transcripts. |

The committed `Web.config` uses the existing API's development issuer and
audience and contains placeholders for the protected values. Override both for
production with the deployed API's exact values. Process-environment values take
precedence over `Web.config`. Do not replace committed placeholders with secrets;
set actual values only in the separately managed deployed `Web.config` or protected
process configuration.
IIS process environment, machine/user environment, and server configuration are
privileged surfaces: restrict who can read them and protect backups and
deployment logs.

## TLS and IIS permissions

- Bind a valid certificate to the public HTTPS hostname. The application rejects
  non-HTTPS requests rather than redirecting them.
- Use a dedicated application pool with the minimum identity and no interactive
  login. Grant it read access to the deployed content and read/write access only
  to the private document root and any required protected host storage.
- Keep frontend static content outside or controlled separately from API
  authorization. The configured route fallback is only for navigation requests
  accepting HTML; `/api` paths remain API-only.
- Verify the SQL Server certificate chain and identity; a successful local connection is not evidence that remote
  TLS is correctly configured.

## Logging and diagnostics

Application trace logging records request completion status and a request trace
identifier, not URLs, bodies, headers, actor data, tokens, SQL, connection
strings, stack traces, or exception details. Audit rows contain the actor and
business event needed for accountability and must be protected like other
personal data. Client errors are safe Problem Details responses without database
or stack detail.

IIS, Windows, ETW, SqlClient, and process-dump diagnostics are outside the
application's privacy-safe logger and can contain sensitive material. Restrict
their access, retention, and export. Investigate failures in those protected
channels; do not enable database error detail or parameter logging to solve a
production issue.

## Deployment and rollback

1. Apply the reviewed one-time SQL scripts for the release with the separately
   authorized schema identity, and verify that the resulting schema is compatible
   with both hosts.
2. Publish and copy the net48 artifact to an inactive IIS site or versioned
   directory. Verify the schema and protected configuration before enabling the
   site. The net48 host does not check migration history or validate the schema
   at startup; database errors surface when an affected operation runs.
3. Create the HTTPS binding and dedicated application pool, and map the site to
   the published root. Keep `Authentication:EnableEndpoints` disabled until review.
4. Run the applicable sequence in
   [quickstart.md](../specs/007-net48-api-compatibility/quickstart.md).
5. To roll back, disable or remove this IIS site and its host-specific
   configuration only. Leave `SmartSociety.Api`, the shared database, migrations,
   identity/session data, and private document store intact. If both hosts wrote
   data, use the coordinated backup procedure rather than resetting state.
