# SmartSocietynet48.Api deployment

## Purpose

`SmartSocietynet48.Api` is an additive IIS/.NET Framework 4.8 host. The existing
`SmartSociety.Api` remains the .NET 10 deployment and continues to own EF Core
migrations.

## Prerequisites

- Windows Server with IIS and a dedicated .NET Framework 4.8 application pool.
- A build machine with the .NET 10 SDK, .NET Framework 4.8 targeting pack, and
  ASP.NET web build support. Building the full solution requires all current
  project toolchains even though the published IIS artifact is net48-compatible.
- A valid HTTPS certificate and an exact allowed frontend origin.
- PostgreSQL connectivity using a least-privileged application account.
- A persistent document root outside the IIS application directory.
- Protected process configuration for issuer, audience, JWT signing key,
  antiforgery key, connection string, document root, allowed origins, and optional
  SMTP credentials.
- The current EF Core migration version applied before enabling this host.

## Safety boundaries

- Do not install or publish `SmartSociety.Api` assemblies into the net48 application.
- Do not apply EF Core migrations from `SmartSocietynet48.Api`.
- Keep antiforgery and host-specific protection material separate.
- Use HTTPS and database transport security in production. Remote PostgreSQL
  connections require `SSL Mode=VerifyFull`.
- Verify password hashes, JWT sessions, financial replay, documents, and audit writes
  against the same synthetic test data before production enablement.

## Build and publish

From the repository root:

```powershell
dotnet build .\backend\SmartSociety.sln -c Release
dotnet publish .\backend\SmartSocietynet48.Api\SmartSocietynet48.Api.csproj `
  -c Release /p:PublishProfile=Compatibility
```

The `Compatibility` profile deletes the previous output and writes an IIS layout
to `artifacts\SmartSocietynet48.Api`. Binaries are under `bin`; `Web.config` and
`Global.asax` are at the application root. Do not combine this directory with the
`SmartSociety.Api` publish.

The verified 2026-12-24 build and publish completed without warnings. This is
artifact evidence only; it does not demonstrate a configured IIS site or live
PostgreSQL interoperability.

## Protected configuration

Configuration values whose names are shown with `:` are read with the
`System.Configuration` key. Environment-variable equivalents use `__` instead
of `:` and take precedence where supported.

| Value | Requirement |
|---|---|
| `ConnectionStrings__Society` | Supply only through the protected process environment. Use a least-privileged account and reject `Include Error Detail` or `Log Parameters`. Remote databases must use `SSL Mode=VerifyFull`. |
| `Authentication__Issuer`, `Authentication__Audience` | Exact JWT issuer and audience used by the existing host. Do not add wildcard values. |
| `Authentication__SigningKey` | Process-environment secret with at least 32 UTF-8 bytes. It must be the same logical key used for interoperable JWTs. |
| `Authentication__AntiforgeryKey` | Process-environment secret with at least 32 UTF-8 bytes. Keep this host-specific, separate from JWT signing and ASP.NET Core data-protection material. Preserve it during recycles to avoid invalidating valid in-flight tokens; rotating it requires a coordinated restart. |
| `Authentication__EnableEndpoints` | `false` fails closed with a 503. Set `true` only after HTTPS, configuration, schema, database, document and security review. |
| `Cors__AllowedOrigins` | Semicolon-separated exact HTTPS origins. No credentials, query, fragment, path, wildcard, or trailing slash are accepted. |
| `Documents__RootDirectory` | Absolute, existing directory outside the IIS content root. Grant the application-pool identity only required read/write access; do not expose it through a static-file mapping or grant execute rights for uploads. |
| `Payments__RecipientVpa` | The permitted recipient UPI VPA supplied through protected operational configuration when UPI requests are enabled. |
| `Smtp__Host`, `Smtp__Port`, `Smtp__EnableSsl`, `Smtp__UserName`, `Smtp__FromAddress` | Optional SMTP delivery settings. Require TLS when configured. |
| `Smtp__Password` | Optional process-environment secret. Never place it in `Web.config`, app content, command arguments, logs, or deployment transcripts. |

The committed `Web.config` contains placeholders and safe defaults only. Do not
replace them with production secrets in a source-controlled or published file.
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
- Verify the PostgreSQL server certificate chain and identity when using
  `SSL Mode=VerifyFull`; a successful local connection is not evidence that remote
  TLS is correctly configured.

## Logging and diagnostics

Application trace logging records request completion status and a request trace
identifier, not URLs, bodies, headers, actor data, tokens, SQL, connection
strings, stack traces, or exception details. Audit rows contain the actor and
business event needed for accountability and must be protected like other
personal data. Client errors are safe Problem Details responses without database
or stack detail.

IIS, Windows, ETW, Npgsql, and process-dump diagnostics are outside the
application's privacy-safe logger and can contain sensitive material. Restrict
their access, retention, and export. Investigate failures in those protected
channels; do not enable database error detail or parameter logging to solve a
production issue.

## Deployment and rollback

1. Apply the reviewed EF migration from `SmartSociety.Infrastructure` with the
   separately authorized schema identity. Never invoke the migration tool through
   the net48 deployment.
2. Publish and copy the net48 artifact to an inactive IIS site or versioned
   directory. Verify the schema compatibility check and protected configuration
   before enabling the site.
3. Create the HTTPS binding and dedicated application pool, and map the site to
   the published root. Enable `Authentication:EnableEndpoints` only after review.
4. Run the applicable sequence in
   [quickstart.md](../specs/007-net48-api-compatibility/quickstart.md).
5. To roll back, disable or remove this IIS site and its host-specific
   configuration only. Leave `SmartSociety.Api`, the shared database, migrations,
   identity/session data, and private document store intact. If both hosts wrote
   data, use the coordinated backup procedure rather than resetting state.
