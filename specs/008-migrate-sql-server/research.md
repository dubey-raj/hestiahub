# Phase 0 Research: SQL Server Migration

## Current implementation inventory

- The .NET 10 host registers Npgsql and checks PostgreSQL connection settings in
  `backend/SmartSociety.Api/Program.cs`; its initial administrator command and
  finance, billing and payment adapters contain PostgreSQL-specific SQL.
- The .NET Framework host validates Npgsql settings and handles Npgsql exceptions;
  `DatabaseScope` supplies Npgsql connections and transactions to Dapper stores.
  Identity, society, resident, notification, report, billing, payment, security and
  finance stores contain provider-specific statements or pagination syntax.
- The EF model in `SocietyDbContext.cs` contains PostgreSQL boolean expressions,
  filtered indexes and type assumptions; the historical migrations and snapshot
  contain Npgsql annotations and PostgreSQL-specific data backfills.
- The committed .NET and net48 launch/deployment templates and backend deployment
  guides describe PostgreSQL. The .NET 10 Infrastructure remains the sole owner of
  the SQL Server schema baseline; the net48 infrastructure consumes that shared schema.

## Server and compatibility

- **Decision**: Target SQL Server 2022, build `16.0.1230.4` as reported. Verify the
  connected server and database compatibility level before executing the script or
  enabling either host; choose and document a provider compatibility setting no higher
  than the actual database level. Do not change the database compatibility level
  implicitly.
- **Rationale**: Microsoft identifies this exact build as SQL Server 2022 GDR. Database
  compatibility level can differ from engine version, and EF's provider setting does
  not alter the database.
- **Alternatives considered**: Assume SQL Server 2016 from its major version number or
  assume the database level equals the engine version. Both are incorrect.
- **Sources**: [Microsoft build identification](https://support.microsoft.com/en-us/servicing/sql/sql-server-2022/general-distribution-release/kb5136059-december-2026),
  [EF SQL Server provider](https://learn.microsoft.com/en-us/ef/core/providers/sql-server/).

## Host-specific database providers

- **Decision**: Use `Microsoft.EntityFrameworkCore.SqlServer` matching the existing EF
  Core 10 line for the .NET 10 host, and a supported `Microsoft.Data.SqlClient` 6.1 LTS
  patch with existing Dapper for net48. Use a single logical schema and retain shared
  Domain/Application contracts.
- **Rationale**: EF Core 10 requires .NET 10; the SqlClient 6.1 line supports .NET
  Framework 4.8 and SQL Server 2022. Both adapters already exist and are independently
  deployable.
- **Alternatives considered**: Continue Npgsql, use EF Core 10 under net48, duplicate
  business logic, or maintain distinct host schemas. These conflict with hosting or
  shared-data requirements.
- **Sources**: [EF Core 10 requirements](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/whatsnew),
  [SqlClient lifecycle](https://learn.microsoft.com/en-us/sql/connect/ado-net/sqlclient-driver-support-lifecycle).

## Schema and setup script

- **Decision**: Rebaseline the current EF model for SQL Server and retain .NET 10
  Infrastructure as schema owner. Produce a single SSMS-ready, operator-executed
  script from the same baseline; include required non-user reference data and, if EF
  migration tracking is used, consistent history. Use an explicit application-owned
  object manifest, preflight dependencies and permissions, and stop if unrelated
  objects would need modification. Document rerun and failure recovery.
- **Rationale**: Existing migrations contain PostgreSQL types, annotations and SQL.
  Their business schema and permission behavior remain authoritative, but replaying
  them unchanged on SQL Server is invalid. The user explicitly accepts application
  data loss and requests an executable script.
- **Alternatives considered**: Transfer existing data, run PostgreSQL migrations
  unchanged, auto-apply a destructive script at startup, or drop the entire database.
  These violate the request or safety constraints.
- **Implementation caveats**: Inventory schema objects and associated foreign keys,
  triggers, functions, views and migration metadata. A name match alone is insufficient
  to claim ownership. Fail before destructive changes if external references or object
  ownership are ambiguous. A shared `__EFMigrationsHistory` may belong to another
  application and must not be blindly dropped or overwritten. Ensure SSMS batch
  boundaries and error handling cannot continue to success after a failed batch.

## SQL dialect and model semantics

- **Decision**: Convert PostgreSQL-specific statements in both implementations, not
  just the provider registration. Translate pagination, `RETURNING`, conflict
  handling, casts, booleans, date extraction, quoted identifiers and filtering while
  preserving result shapes, parameterization and transaction scope. Reconcile current
  check constraints, filtered indexes and all unique/indexed text lengths with SQL
  Server rules.
- **Rationale**: Existing Dapper stores contain PostgreSQL SQL, and EF's model includes
  PostgreSQL boolean/filter expressions; changing only drivers cannot work.
- **Alternatives considered**: Blind string substitutions or keeping provider-specific
  migration SQL. Neither preserves all semantics.
- **Data considerations**: Explicitly choose Unicode collation/comparison semantics
  compatible with existing unique identifiers, normalized identity values and business
  searches; compare case, accents, trailing spaces and null uniqueness. Preserve civil
  dates, offset-aware timestamps, decimal precision, GUIDs and shared JSON storage
  semantics across EF and Dapper.

## Financial concurrency and replay

- **Decision**: Use transaction-owned `sys.sp_getapplock` for equivalent cross-host
  financial locks. Define one canonical resource naming/normalization scheme, shared
  database principal and lock acquisition order for both hosts. Keep unique
  constraints and a transaction-safe insert-or-existing outcome for submission
  replay. Preserve existing authorization-before-replay and atomic mutation, outcome
  and audit behavior.
- **Rationale**: Both hosts currently use PostgreSQL advisory locks and conflict
  inserts; process-local locks or independently named locks cannot serialize operations
  across hosts.
- **Alternatives considered**: Remove locks, use independent in-process locks, or rely
  solely on a pre-insert existence check. These permit races.
- **Failure handling**: `sp_getapplock` names are binary-compared, truncated above 255
  characters and scoped by database and principal. Use bounded canonical names that
  do not expose sensitive payment references, and avoid truncation collisions. Check
  every return code; explicitly roll back on timeout, cancellation, deadlock or error.
  Avoid broad duplicate-key handling or `MERGE` shortcuts that can misclassify other
  failures. Financial effects and notifications must retain existing commit boundaries.
- **Source**: [Microsoft application lock documentation](https://learn.microsoft.com/en-us/sql/relational-databases/system-stored-procedures/sp-getapplock-transact-sql).

## Credentials and bootstrap

- **Decision**: Both hosts use SQL Server login/password from protected process
  configuration. Require encrypted remote connections and certificate validation;
  document trust-chain and hostname prerequisites. Initial administrator provisioning
  is external and the script creates no administrator or default credentials.
- **Rationale**: This preserves the clarified authentication choice and existing safe
  deployment posture; external provisioning is an explicit dependency.
- **Alternatives considered**: Embedded credentials, automatically trusting an
  unverified certificate, or seeding an administrator password. These weaken safety.
- **Source**: [Microsoft connection encryption guidance](https://learn.microsoft.com/en-us/sql/connect/ado-net/encryption-and-certificate-validation).

## Validation and governance

- **Decision**: Build each host independently and document operator-oriented startup
  checks; do not create or plan test cases in this phase. Obtain separate approval for
  behavioral and concurrency test planning and execution before production release.
- **Rationale**: The constitution explicitly defers test cases; runtime behavior cannot
  be claimed verified by a plan or build alone.
- **Alternatives considered**: Treat a successful build as sufficient proof or add a
  test suite now. Both violate project requirements.
