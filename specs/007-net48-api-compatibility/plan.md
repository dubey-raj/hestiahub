# Implementation Plan: .NET Framework 4.8 API Compatibility

**Branch**: `007-net48-api-compatibility` | **Date**: 2026-12-24 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/007-net48-api-compatibility/spec.md`

**Implementation approval**: The project requestor explicitly invoked
`/speckit-implement` for this feature on 2026-12-24 after reviewing the conditional
gate. This records approval of the narrowly scoped exception that permits an
additional .NET Framework 4.8 backend host while preserving the required .NET 10
backend.

## Summary

Add an independent `SmartSocietynet48.Api` project for native IIS deployment on .NET
Framework 4.8 while preserving the existing .NET 10 `SmartSociety.Api`. Retarget the
Domain and Application layers to a .NET Standard 2.0-compatible shared core, replace
framework-only model primitives that prevent that target, and move runtime-neutral
authorization and business orchestration behind Application ports. Keep the current
EF Core 10 infrastructure for the .NET 10 host and add .NET Framework-specific
infrastructure adapters for PostgreSQL, identity, files, notifications, exports, and
transactions. Preserve all current routes, JSON shapes, authorization decisions,
financial invariants, and database schema.

## Technical Context

**Language/Version**: C# with the current SDK compiler; shared assemblies target
.NET Standard 2.0; `SmartSocietynet48.Api` targets .NET Framework 4.8.

**Primary Dependencies**: ASP.NET Web API 2 and native IIS hosting for the new host;
Npgsql ADO.NET and a lightweight data-access layer for .NET Framework Infrastructure;
existing EF Core 10/Npgsql remain in the current Infrastructure; System.Text.Json
compatibility for shared contracts, a compatible ASP.NET Core Identity password
verifier, and a net48 JWT validation library.

**Storage**: Existing PostgreSQL schema and protected document filesystem. The .NET 10
EF Core migrations remain the schema authority; the net48 host does not create or
evolve schema independently.

**Testing**: No test projects or test-case planning in this phase. Phase 1 supplies
manual, executable build/start/contract checks. Automated unit, contract, and
integration test planning remains deferred per constitution.

**Target Platform**: Windows IIS with .NET Framework 4.8 for
`SmartSocietynet48.Api`; the current .NET 10 host remains independently deployable.

**Project Type**: Multi-project web service with shared libraries and two runtime hosts.

**Performance Goals**: Preserve current route behavior and establish a before/after
latency baseline for representative reads and writes; no new throughput target is
specified by the feature.

**Constraints**: Same PostgreSQL schema and documents; 72 current routed endpoints;
identical client contract; fail-closed authorization; atomic financial outcomes;
secret-safe errors and logs; HTTPS; no automatic schema changes; net48 implementation
must operate without installing the .NET 10 runtime on the restricted server.

**Scale/Scope**: All currently supported production business flows across
authentication, society administration, premises, residents, documents, billing,
payments, reports, notifications, authorization, audit, and file storage. Deferred
product features remain out of scope.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

### Pre-Research Gate

- **Society-Centered Records — PASS**: The plan keeps the existing society-scoped
  entities, ownership, permissions, and mutation paths. Contract parity is explicit.
- **Financial Integrity — PASS**: The net48 adapter must preserve the existing
  serializable/idempotency transaction boundary, request fingerprints, audit writes,
  rollback behavior, and PostgreSQL conflict handling.
- **Accountable Asset Management — PASS**: No change to document or asset lifecycle
  rules; shared storage remains authoritative and is validated by both hosts.
- **Privacy and Access Control — PASS**: JWT session validation, society authorization,
  resource policies, safe errors, and audit events are mandatory on every protected
  route.
- **Simplicity and Maintainability — CONDITIONAL PASS**: A second host and
  Infrastructure adapter are required to isolate incompatible runtimes. Shared
  Domain/Application logic prevents a second business-rule implementation.
- **Backend Runtime — CONDITIONAL PASS**: The constitution requires .NET 10. The
  existing backend remains .NET 10, but implementation of the additional .NET
  Framework host requires the owner-approved exception captured in FR-014.
- **Test-Case Restriction — PASS**: This phase creates no test cases or test projects.
  `quickstart.md` contains manual validation commands only.

**Gate result**: Pass for implementation. The additional .NET Framework 4.8 host is
approved as a narrowly scoped exception while the existing .NET 10 backend remains
in force.

### Post-Design Gate

- Shared code is limited to Domain and Application; database and host libraries remain
  isolated from the shared compatibility surface.
- Runtime-specific Infrastructure adapters implement common Application ports.
- Financial mutation, authorization, auditing, and schema authority are unchanged.
- No duplicate Domain or Application business implementation is introduced.
- The .NET 10 API retains its target, route contract, and deployment entry point.
- Final implementation remains blocked on the documented constitutional exception.

**Post-design result**: Pass. The approved exception permits implementation without
removing or retargeting the existing .NET 10 backend.

## Project Structure

### Documentation (this feature)

```text
specs/007-net48-api-compatibility/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── http-api-compatibility.md
│   └── application-ports.md
└── tasks.md
```

`tasks.md` is created only by a later `/speckit-tasks` phase.

### Source Code (repository root)

```text
backend/
├── SmartSociety.Domain/
│   └── SmartSociety.Domain.csproj       # netstandard2.0 shared domain
├── SmartSociety.Application/
│   └── SmartSociety.Application.csproj # netstandard2.0 shared contracts/orchestration
├── SmartSociety.Infrastructure/        # existing EF Core 10 adapter, retained
├── SmartSociety.Api/                   # existing ASP.NET Core .NET 10 host, retained
├── SmartSocietynet48.Infrastructure/   # net48 PostgreSQL/identity/file adapters
└── SmartSocietynet48.Api/              # net48 ASP.NET Web API 2 IIS host
```

**Structure Decision**: Domain and Application are the reusable compatibility core.
The current Infrastructure and API remain runtime-specific .NET 10 projects. A new
`SmartSocietynet48.Infrastructure` isolates net48 data and platform dependencies so
they do not leak into `SmartSocietynet48.Api` or the shared assemblies.

## Implementation Strategy

### 1. Establish the shared compatibility core

- Retarget Domain and Application to `.NET Standard 2.0`.
- Replace `DateOnly` in shared contracts with a framework-neutral civil-date value
  object preserving `YYYY-MM-DD` serialization and all date arithmetic currently used.
- Replace .NET 10-only helper calls in Application with compatible guards and ordinary
  constructors; retain record-shaped API contracts with the required compiler
  compatibility attributes.
- Add deterministic JSON converters for the civil date, enums, collections, nullable
  values, and paging contracts on both hosts.

### 2. Extract common orchestration from current Infrastructure

- Introduce Application ports for unit-of-work transactions, identity access, society
  membership and role access, financial idempotency, document storage, notification
  dispatch, report export, and current time.
- Move runtime-neutral validation, authorization composition, fingerprinting,
  financial workflows, report filtering, and post-commit dispatch decisions into
  Application implementations.
- Make the existing EF Core 10 Infrastructure implement those ports without changing
  its public behavior or database schema.

### 3. Add the net48 Infrastructure adapter

- Build adapters against the existing PostgreSQL schema using Npgsql plus a
  lightweight command/query data-access layer.
- Keep the .NET 10 EF Core migrations as the only migration authority.
- Implement identity reads and password verification against the existing ASP.NET
  Core Identity tables and password-hash format.
- Reproduce session rotation, lockout checks, society-role visibility, resource
  authorization, document validation/storage, audit staging, and financial replay
  through the same Application ports.
- Use explicit transactions and parameterized SQL for all financial mutations and
  PostgreSQL `ON CONFLICT` behavior.

### 4. Add `SmartSocietynet48.Api`

- Host controllers/routes under the existing `/api/v1` paths in IIS with ASP.NET
  Web API 2.
- Preserve request DTOs, response DTOs, status codes, headers, cookies, files,
  Problem Details behavior, antiforgery flow, CORS, and fallback behavior.
- Validate the same JWT issuer, audience, lifetime, signing key, active session,
  account status, and current lockout state for each protected request.
- Add in-process fixed-window rate limiting at the same 120/minute global and
  20/minute authentication limits unless a distributed hosting mode is later approved.
- Serve the existing frontend from IIS under the same public origin or configure it
  separately through operational routing without changing its API contracts.

### 5. Preserve database and security compatibility

- Verify schema compatibility operationally before enabling either host; do not
  query migration history or run a startup schema check in the net48 host.
- Use EF Core migrations for development only; apply reviewed one-time SQL
  scripts for production schema changes.
- Do not run EF Core migrations, seed data, or destructive schema changes from net48.
- Ensure refresh-session tokens, JWT claims, cookies, Core Identity hashes, financial
  submissions, audit rows, and document metadata remain interoperable in the shared
  database.
- Use a host-specific antiforgery implementation with the same endpoint-level contract
  and security properties; do not share ASP.NET Core data-protection keys with System.Web.
- Never weaken HTTPS, TLS database requirements, allowed-origin checks, secret
  handling, safe logging, or document-root restrictions.

### 6. Validate parity and deployment

- Produce a route inventory and compare both hosts for every supported method and path.
- Validate representative JSON payloads, dates, enums, pagination, errors, file
  download headers, authentication cookies, JWT claims, and session revocation.
- Validate shared-state behavior by writing through one host and reading the result
  through the other.
- Validate the .NET 10 host remains buildable and publishable before and after all
  shared-core refactoring.
- Document a manual rollback that removes the net48 host without changing or reversing
  the existing API deployment.

## Implementation verification record

### Preservation and static review (2026-12-24)

- `SmartSociety.Api` remains the unchanged `net10.0` project identity. Its
  project dependency graph references Application and the existing EF Core
  Infrastructure, with no reference to either net48 project.
- Domain and Application remain the single `netstandard2.0` assets. The .NET 10
  host configures the shared CivilDate converter and enum behavior; no `DateOnly`
  remains in the current API/shared compatibility code, and the established
  route/query/body field names are unchanged.
- EF Core Infrastructure continues to implement the shared ports. All 36
  migration and snapshot files remain under the existing Infrastructure project;
  no migration command or EF migration exists in the net48 project.
- The complete solution built in Release with zero errors/warnings. Direct
  Release publishes of the current and net48 API projects succeeded
  independently. The current publish contained no `SmartSocietynet48.*` output.
  Repeating it with both net48 source directories temporarily absent produced
  the same 38-file path/SHA-256 set.
- Static route registration contains exactly 72 current and 72 net48
  method/path combinations, matching the contract with no exception.
- Operator documentation now distinguishes Windows IIS/net48, Windows or Linux
  .NET 10 deployment, EF migration ownership, independent artifacts, secrets,
  rollback, and the environment-only validation gates.

### Protected-workflow security review

The implementation review covered Domain/Application workflows, current EF
Infrastructure, net48 Infrastructure, and the net48 host:

- **Identity derivation:** protected controllers and services obtain the actor
  from the validated `sub` claim/principal. Client-provided user identifiers are
  used only as values of an authorized society operation, not as substitutes for
  the caller identity.
- **Authorization:** `SocietyAuthorization` starts from no granted roles and
  returns false unless a permission reader grants a role and a matching
  resource policy approves the requested action and society-scoped record.
  Unsupported resources/actions also fail closed. Net48 routes use
  authentication plus explicit resource authorization.
- **Auditing:** protected successes, denials, and safe failures stage business
  audit events with actor, society/resource, outcome, and trace metadata. Client
  validation and dependency failures do not expose exception details, SQL,
  tokens, or connection strings. Audit completion occurs through the request
  scope or the same database transaction where the workflow requires atomicity.
- **Sensitive logging:** the net48 host emits only completion status and trace
  metadata. The current host's production logger filters messages and exception
  details. The reviewed source has no request-body, password, token, SQL
  parameter, connection-string, or exception-detail logging.
- **Input and file safety:** persistence SQL uses parameters; internal table
  names used by generic net48 helpers are selected from fixed code constants.
  The document root must be fully qualified, existing, and outside the content
  root; download metadata is resolved from protected records rather than a
  client path.

No blocking static security finding was identified. This review does not certify
the production IIS ACLs, TLS trust, secret storage, or live authorization matrix;
those remain operator validation work.

### Financial workflow review

- Both Infrastructure adapters enter the shared financial workflow with a clean
  unit of work, require read-only authorization checks, insert through the
  `(society, actor, operation, submission identifier)` key, and use SHA-256
  fingerprints.
- The current adapter uses an EF transaction and PostgreSQL `ON CONFLICT`; the
  net48 adapter uses the same logical conflict statement inside one serializable
  Npgsql request-scoped transaction. Mutation, outcome, and staged audit are
  committed together; rollback clears pending state.
- Fingerprint matches replay the stored outcome and changed content returns a
  conflict. Denials do not execute the mutation. Flat/reference locks and
  existing database uniqueness constraints preserve concurrent payment safety.
- Invoice and payment notifications dispatch only after
  `Committed`; replayed financial results do not resend them. Notification
  exceptions cannot roll back or change the committed financial response.
- UPI reconciliation retains the existing contract and derives a server
  transaction identifier. It additionally relies on current-reference state,
  the per-reference transaction lock, and the unique external payment
  reference to prevent duplicate mutation; client-driven replay of that route
  is not a new wire contract.

No blocking static financial-integrity finding was identified. A live database
replay/conflict and rollback observation is still required before production.

### Constitutional exception and production support review

The exception is narrowly approved for implementation of one additional IIS
host; it does not amend the required .NET 10 backend or transfer migration
ownership. The implementation also keeps the existing host removable from net48
operations and keeps both deployment graphs independent.

Production enablement is **not** approved by this review. Before production, the
project owner and operators must explicitly accept the net48 support/security
surface, verify current Windows/.NET Framework servicing, review all third-party
package support, complete configured IIS/PostgreSQL validation, verify the
representative security matrix and financial replay, establish monitoring,
backup and incident ownership, and close T074/T081/T091/T092. The recorded
exception permits implementation; it is not evidence that the live production
gate is satisfied.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| Additional .NET Framework backend host conflicts with the .NET 10-only constitution rule | The constrained production server cannot host the existing .NET 10 runtime | Retargeting the current API would remove the required .NET 10 deployment and force all EF Core 10/ASP.NET Core dependencies onto an unsupported runtime |
| Additional Infrastructure project | Keeps ASP.NET Core/EF Core 10 and net48/Npgsql dependencies isolated | Placing net48 adapters in the API would couple hosting to persistence and make parity review and independent builds unsafe |
| Port extraction from existing Infrastructure | Required to share business workflows instead of copying them into the net48 project | Copying services would violate the no-duplication requirement and permit financial/authorization drift |
