# Implementation Plan: Migrate Both APIs to SQL Server

**Branch**: `master` (active feature: `008-migrate-sql-server`; no feature branch created) | **Date**: 2026-12-24 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from [spec.md](spec.md)

## Summary

Replace PostgreSQL runtime persistence in both existing API hosts with one SQL Server
schema. Deliver a reviewed, self-contained script for execution in a SQL Server
Management Studio (SSMS) query window; it creates a fresh schema and, when rerun,
destroys and recreates application-owned tables and their data. Preserve existing
contracts, access controls, shared data semantics, and financial transaction behavior.
No existing data or administrator accounts are transferred; initial administrator
provisioning is external. See [research.md](research.md) and
[database-setup.md](contracts/database-setup.md).

## Technical Context

**Language/Version**: C#; .NET 10 API and infrastructure; .NET Framework 4.8 API and infrastructure; shared .NET Standard 2.0 Domain/Application.

**Primary Dependencies**: EF Core 10 SQL Server provider for the .NET 10 host; supported Microsoft.Data.SqlClient 6.1 LTS for the .NET Framework host; existing Dapper and shared application ports. Select compatible patched dependencies during implementation.

**Storage**: One shared SQL Server database; reported engine build `16.0.1230.4` corresponds to SQL Server 2022 GDR. Protected document files remain in their existing separate storage; no file or database data migration.

**Testing**: Constitution prohibits creating or planning test cases in this phase; use builds and documented non-test operational checks. A separately approved phase must plan and perform behavioral and concurrency testing before production release.

**Target Platform**: Existing independently deployed .NET 10 host and .NET Framework 4.8 IIS host; SSMS against the operator-selected SQL Server database.

**Project Type**: Two web API hosts with runtime-specific infrastructure and a shared business layer.

**Performance Goals**: Fresh setup and access verification within 60 minutes excluding infrastructure provisioning, per SC-001; preserve existing behavior and do not invent throughput targets.

**Constraints**: No PostgreSQL runtime dependency; SQL login/password in protected configuration; encrypted remote connections with certificate validation; no automatic destructive startup action; preserve transactions, society isolation, client contracts and existing retention policies. The target's actual engine, compatibility level, privileges, external administrator, and certificate must be verified before deployment.

**Scale/Scope**: Both hosts and all currently supported identity, society, resident, document, finance, notification, reporting and audit flows; a fresh shared database, not data transfer or dual-database operation.

## Constitution Check

*GATE: evaluated before research and rechecked after design.*

| Principle or gate | Assessment and required action |
|---|---|
| Accurate society records | Preserve current entity ownership, identifiers, relationships, and validation; no business feature or register definitions added. |
| Financial integrity | Keep amounts, dates, actor attribution, corrections, idempotency, atomic audit and cross-host serialization; see [data-model.md](data-model.md). |
| Asset management | Preserve existing supported records and access; no new asset lifecycle scope is introduced. |
| Privacy and access control | Preserve role/society checks, protected storage, existing retention/deletion rules, safe errors and secret handling; external provisioning must preserve identity contracts. |
| Simplicity and contracts | Reuse existing shared Domain/Application and infrastructure boundaries. [HTTP contract](contracts/http-api.md) and [setup contract](contracts/database-setup.md) define responsibilities. |
| Technology | The user explicitly requested SQL Server and confirmed or extended the existing net48 implementation exception for this migration on 2026-12-24. The .NET 10 host remains; production enablement requires separate approval. |
| Spec approval | The authorized requestor approved the specification for implementation on 2026-12-24. |
| Test-case prohibition | No test cases or unit-test plans are created here. Release verification requiring behavioral or concurrency cases is blocked until a later separately approved phase. |

**Pre-research result**: Planning may proceed. **Post-design result**: The specification
and scoped net48 exception are approved for implementation; environment checks,
separately approved verification and production authorization remain open gates.

## Project Structure

### Documentation (this feature)

```text
specs/008-migrate-sql-server/
├── spec.md
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
└── contracts/
    ├── database-setup.md
    └── http-api.md
```

### Source Code (repository root)

```text
backend/
├── SmartSociety.Api/                 # .NET 10 host and configuration
├── SmartSociety.Infrastructure/      # EF model, migrations, raw SQL and finance
├── SmartSocietynet48.Api/            # .NET Framework host and configuration
├── SmartSocietynet48.Infrastructure/ # Dapper stores, transactions and identity
├── SmartSociety.Application/        # Shared ports and workflows
├── SmartSociety.Domain/             # Shared models and invariants
└── README.md
docs/                                 # Deployment and operator guidance
```

**Structure Decision**: Retain the existing two hosts and their separate infrastructure
implementations. Place the delivered script under an existing suitable backend or
deployment scripts directory chosen during implementation; publish its exact path in
operator documentation. Do not create another API or duplicate business workflows.

## Design and Delivery Sequence

1. Inventory every PostgreSQL provider, SQL statement, model filter/check, schema
   assumption, type mapping, and deployment setting across both active hosts and tools.
   Record the existing live contract and compatibility gaps; do not assume route
   inventory alone proves behavioral parity.
2. Convert the .NET 10 provider and model to SQL Server, including SQL Server-compatible
   check constraints, filtered indexes, bounded indexed strings, collations, date/time
   handling, identity columns, delete behavior and precision. Establish one SQL Server
   baseline and future schema owner in the existing .NET 10 Infrastructure. Keep
   PostgreSQL migration history out of the active SQL Server migration path; do not
   replay provider-specific migrations or silently discard user history.
3. Generate or maintain a reviewed SSMS-ready script from the same authoritative
   baseline, including required non-user reference data and consistent migration
   bookkeeping if EF migrations are used. Preflight permissions, object ownership,
   external dependencies, server compatibility and target selection before destructive
   changes. Drop only the explicit application-owned object manifest in dependency
   order; never drop unrelated objects or the database. Make failure and recovery
   explicit, and never invoke the script from host startup.
4. Replace net48 Npgsql connectivity and all PostgreSQL-specific Dapper syntax and
   behavior with parameterized SQL Server equivalents. Port net10 raw PostgreSQL SQL
   and provisioning tooling where still exposed; make database errors privacy-safe.
   Preserve existing authentication, refresh-session, document and reporting behavior.
5. Replace PostgreSQL advisory locks and conflict inserts coherently across both
   hosts. Both must use the same transaction-owned SQL Server lock names, principal,
   lock ordering and conflict semantics. Handle lock failures and deadlocks explicitly;
   preserve unique constraints, idempotent replay, audit atomicity and transaction
   rollback. Details and hazards are in [research.md](research.md).
6. Update secure connection validation, deployment templates and operator guides for
   both hosts. Document external administrator provisioning and protect the setup
   script from accidental execution. No passwords, credentials or personal data in
   artifacts. Keep established HTTPS, rate limits and authorization gates unchanged.
7. Build both hosts and conduct permitted documentation/operational review. Obtain
   separate approval for later behavioral and concurrency test planning, run it before
   release, and record actual results rather than treating this plan as evidence.

## Complexity Tracking

| Constraint or exception | Why needed | Simpler alternative rejected because |
|---|---|---|
| Existing .NET Framework 4.8 host exception | User requires migration of both existing hosts. Verify existing approval and production gate. | Removing the host would not meet the request. |
| Two persistence adapters | EF Core 10 does not run on .NET Framework 4.8. | Sharing EF Core 10 with net48 is unsupported; keep existing shared business ports. |
