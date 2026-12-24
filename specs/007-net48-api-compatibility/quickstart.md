# Quickstart: .NET Framework 4.8 Compatibility Validation

This guide validates the planned migration after implementation. It does not create
test cases or replace the separately approved automated-test planning phase.

## Prerequisites

- Visual Studio/MSBuild with the .NET Framework 4.8 targeting pack and ASP.NET web
  development workload.
- .NET 10 SDK for the existing API and shared assemblies.
- PostgreSQL with a restored Smart Society schema and synthetic verification data.
- Separate secure configuration for each host.
- HTTPS certificate, allowed origins, signing key, document root, and service account.
- A compatible schema prepared with reviewed one-time SQL scripts in production;
  EF Core migrations may be used for development databases.
- Approved constitutional exception recorded before implementing or enabling the
  net48 production path.

## 1. Build shared assets and both hosts

From a Visual Studio Developer PowerShell at the repository root:

```powershell
msbuild .\backend\SmartSociety.sln -restore -p:Configuration=Release
dotnet publish .\backend\SmartSociety.Api\SmartSociety.Api.csproj `
  -c Release -o .\artifacts\net10-api
msbuild .\backend\SmartSocietynet48.Api\SmartSocietynet48.Api.csproj `
  -p:Configuration=Release -p:DeployOnBuild=true -p:PublishProfile=Compatibility
```

Expected:

- The shared Domain/Application assemblies target .NET Standard 2.0.
- `SmartSociety.Api` remains .NET 10 and publishes independently.
- `SmartSocietynet48.Api` publishes only net48-compatible artifacts.
- No runtime or package version warning is accepted without an explicit
  compatibility decision.

### Static preservation evidence

An earlier verification completed the then-current build and publish commands.
Static review also confirmed:

- `SmartSociety.Api` remains `net10.0` and its project has no net48 project or
  assembly reference;
- Domain and Application remain single `netstandard2.0` assets, with CivilDate
  converters configured in the .NET 10 host and no `DateOnly` remaining in the
  compatibility surface;
- existing EF ports are registered through Application contracts without a new
  migration owner;
- all EF Core migration files remain only in
  `SmartSociety.Infrastructure/Persistence/Migrations`;
- the .NET 10 publish contains no `SmartSocietynet48.*` assembly;
- a publish repeated while both net48 source directories were temporarily absent
  produced the same 38-file path and SHA-256 set as the normal .NET 10 publish;
  and
- the 72 current and 72 net48 route registrations match the contract without an
  approved exception.

Configured-IIS, PostgreSQL shared-state, representative current-host,
cross-host rollback, and before/after latency observations were **not** performed.
They remain the separate T074, T081, T091, and T092 gates and must not be inferred
from the successful build/publish evidence.

## 2. Verify the current schema

For development databases, from `backend`:

```powershell
dotnet ef database update `
  --project .\SmartSociety.Infrastructure\SmartSociety.Infrastructure.csproj `
  --startup-project .\SmartSociety.Api\SmartSociety.Api.csproj
```

For production, an authorized operator applies and verifies the reviewed
one-time SQL scripts for the release. Neither host applies production schema
updates at startup, and the net48 host does not query EF migration history.

Expected:

- The database schema is compatible with the release.
- The net48 host is not used to apply migrations.

## 3. Start both hosts with equivalent configuration

Start the .NET 10 API using its existing launch instructions. Deploy the net48
application to IIS with a separate application pool and HTTPS binding. Supply:

- the same PostgreSQL endpoint and database;
- the same logical identity/JWT issuer, audience, and signing key;
- the same protected document root;
- the same permitted frontend origin;
- different host-specific protected antiforgery/data-protection material;
- host-specific secure logging and connection configuration.

Expected:

- Both hosts start independently.
- Schema compatibility is verified by the operator before enabling endpoints;
  the net48 host does not perform a startup schema check.
- No secrets appear in startup logs or client responses.

## 4. Validate authentication parity

For each host:

1. Obtain an antiforgery token.
2. Sign in with a synthetic authorized user.
3. Confirm the response token, `expiresAt`, and secure refresh cookie.
4. Call the authenticated session and society-list routes.
5. Refresh once and confirm rotation.
6. Revoke/logout and confirm the prior session is rejected.

Use the existing examples in [backend/README.md](../../backend/README.md), replacing
only the base URL.

Expected:

- Claims `sub`, `sid`, `platform_admin`, and `society_roles` are valid.
- Passwords created/verified by one host remain valid on the other.
- Revoked or locked sessions fail on both hosts.

## 5. Validate shared-state parity

With synthetic data:

1. Read a society/profile through the .NET 10 host.
2. Read the same record through the net48 host.
3. Create/update a permitted non-financial record through net48.
4. Read the updated record through .NET 10.
5. Upload and download an allowed document through different hosts.
6. Verify audit rows and notification visibility are consistent.

Expected:

- JSON field names, civil dates, status codes, and authorization decisions match.
- The persisted record is visible immediately to the other host.
- Unauthorized access is denied by both hosts.

## 6. Validate financial atomicity and replay

Use synthetic invoice/payment submissions:

1. Submit an identical financial request through net48 twice.
2. Confirm one financial change and one replayed response.
3. Reuse the submission identifier with changed content and confirm conflict.
4. Read the resulting invoice/payment/balance through .NET 10.
5. Confirm audit and notification effects do not roll back or duplicate a committed
   operation.

Expected:

- Database constraints and financial submission history prevent duplicate mutation.
- Financial data, audit, and stored outcome commit together.
- Post-commit notification failure does not change the financial result.

## 7. Validate the route contract

Use [contracts/http-api-compatibility.md](./contracts/http-api-compatibility.md) as
the route checklist. For representative requests in every module, compare:

- status and Problem Details;
- JSON field names and values;
- civil date and enum wire forms;
- pagination, sort, and filtering;
- file name, content type, and bytes;
- cache/security headers;
- audit outcome.

Expected:

- Every currently supported method/path exists on net48.
- No unresolved route difference is accepted without an approved contract exception.

## 8. Validate IIS deployment and rollback

1. Recycle the net48 application pool.
2. Repeat authentication and one authorized read.
3. Stop the net48 application without stopping the .NET 10 deployment.
4. Confirm the existing .NET 10 host remains available.
5. Re-enable the net48 application and verify protected document/database access.

Expected:

- Persistent records, files, sessions, and encrypted/protected material survive the
  net48 recycle.
- The existing API has no deployment dependency on the net48 application.
- Rollback removes only the new IIS application and its host-specific configuration.
