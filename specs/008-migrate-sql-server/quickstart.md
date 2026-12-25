# Operator Quickstart: SQL Server Migration

Test-case planning and behavioral and concurrency verification are deferred until
separately approved under the project constitution.

## Implementation status

The SQL Server baseline and guarded setup script exist. GUID identity keys and their
mapped foreign keys use `uniqueidentifier`; Identity provider keys use the approved
128-character input limit. Both hosts' SQL and transaction-owned financial lock
paths have been converted. Cross-host semantic review is still in progress;
behavioral and concurrency verification has not been approved or performed.
Do not deploy either host as a completed migration.
The owner deferred planning the separate verification phase.
The in-progress review aligned net48 invoice cycle coverage, resident counts,
invoice list date filtering, and ownership checks with the .NET host; these
changes have been built and published but have not been behaviorally verified.
Invoice-generation response and audit parity, along with the remaining
cross-host comparison and authorization review, still require attention.

Binary collation alone does not preserve PostgreSQL trailing-space comparisons.
The Identity username and role-name indexes include their byte lengths, and the .NET
10 Identity lookups compare those lengths. Internal Identity external-login and token
keys use an EF-managed U+0001 suffix to preserve exact comparison; direct SQL writers
of those keys must use that encoding. Cross-host comparison review remains open.

## Prerequisites

- Owner approval of the feature and any required net48 constitutional exception.
- SQL Server access, SSMS, a provisioned target database, adequate script permissions,
  and access to an external administrator-provisioning process compatible with the
  existing identity and authorization requirements.
- A trusted server certificate for encrypted remote application connections and
  protected deployment settings for both hosts.
- The .NET 10 SDK and Visual Studio MSBuild with .NET Framework 4.8 web application
  targeting support, as described in [backend guidance](../../backend/README.md).

## Confirm the target

Local readiness recorded on 2026-12-24:

- The local default SQL Server service is running; a read-only integrated-authentication
  query reported engine build `16.0.1230.4`.
- SSMS 20 is installed.
- The authorized fresh `HestiaHub_SqlMigration_Verification` database was created at
  compatibility level 160. The setup script completed once; read-only metadata
  inspection found 40 application tables with ownership markers, one baseline
  migration record, and no initial users or societies. The script was subsequently
  strengthened with an unresolved-dependency preflight; that revision has not been run.
- The deployment target, SQL-login permissions, certificate trust, and external
  administrator-provisioning process remain unconfirmed. Deployment and any further
  destructive script execution remain blocked until an operator verifies and authorizes them.

In the intended database's SSMS query window, inspect the server and database settings:

```sql
SELECT SERVERPROPERTY('ProductVersion') AS ProductVersion,
       SERVERPROPERTY('Edition') AS Edition,
       SERVERPROPERTY('EngineEdition') AS EngineEdition;
SELECT name, compatibility_level FROM sys.databases WHERE name = DB_NAME();
```

The reported `16.0.1230.4` maps to SQL Server 2022 GDR. Compare the actual result and
database compatibility level against the final script and provider prerequisites.
Do not change the compatibility level without the database owner's approval.

## Prepare the database

**Destructive:** The delivered setup script deletes and recreates existing
application-owned tables and all their data. Confirm the selected database and the
script's ownership/dependency preflight before running it. It must leave unrelated
objects unchanged. Follow the final script header and operator guide for permissions,
failure recovery, and a successful completion indication.

Open [`sqlserver-setup.sql`](../../backend/db/sqlserver-setup.sql) in SSMS, set
`@ExpectedDatabase` and `@ConfirmDestructiveReset`, and execute the entire script
only in an explicitly authorized target. Follow the [backend guide](../../backend/README.md)
and [setup contract](contracts/database-setup.md) for permissions and recovery.

## Build and configure both hosts

From a Visual Studio Developer PowerShell in `backend`, after implementation:

```powershell
msbuild .\SmartSociety.sln -restore -p:Configuration=Release
dotnet publish .\SmartSociety.Api\SmartSociety.Api.csproj -c Release
msbuild .\SmartSocietynet48.Api\SmartSocietynet48.Api.csproj -p:Configuration=Release -p:DeployOnBuild=true -p:PublishProfile=Compatibility
```

The Release solution build and both independent publishes succeeded locally.
To avoid overwriting existing shared publish directories, this run redirected both
outputs to new session-only locations and disabled deletion of prior publish files.
The net48 build reports existing nullability warnings. These results do not verify
database-backed behavior.

Supply `ConnectionStrings__Society` and existing host-specific secrets through each
host's protected environment. Use a SQL Server login with encrypted remote connectivity
and a trusted, hostname-matching server certificate; do not put real passwords in
scripts, shell history, source files, or logs. Configure the external administrator
before authenticated access.
Existing ignored local launch profiles are not updated by this migration; update
them securely or use `--no-launch-profile` with protected SQL Server settings.

Start each host independently according to its deployment guide. Confirm startup and
access to the intended shared database, then use the externally provisioned account
for the established sign-in flow. The [HTTP contract](contracts/http-api.md) defines
the behavior to preserve. Production approval additionally requires the separately
approved behavioral and concurrency verification phase; a successful build or sign-in
alone is not sufficient.
