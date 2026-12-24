---
description: "Implementation tasks for migrating both APIs to SQL Server"
---

# Tasks: Migrate Both APIs to SQL Server

**Input**: [spec.md](spec.md), [plan.md](plan.md), [research.md](research.md),
[data-model.md](data-model.md), [database setup contract](contracts/database-setup.md),
[HTTP contract](contracts/http-api.md), and [quickstart.md](quickstart.md).

**Governance**: The authorized requestor approved the specification and confirmed or
extended the net48 implementation exception for this migration on 2026-12-24. The constitution
prohibits creating or planning test cases in this phase; behavioral and concurrency
verification requires a separately approved later phase. Independent criteria below
are acceptance outcomes from the specification, not test-case plans or claims of
completed verification.

**Format**: `[P]` marks tasks that can run concurrently once their stated prerequisites
are complete and which do not edit the same files. User-story labels link tasks to
the specification. Paths are relative to the repository root.

## Phase 1: Setup

**Purpose**: Establish approvals, compatibility facts and the complete migration inventory.

- [X] T001 Obtain owner approval for `specs/008-migrate-sql-server/spec.md` and confirm or obtain the net48 exception for this work recorded in `specs/007-net48-api-compatibility/spec.md`; stop implementation until both gates are satisfied. Approval recorded in `specs/008-migrate-sql-server/spec.md` on 2026-12-24.
- [X] T002 Record confirmation status for SQL Server engine build, database compatibility level, SSMS access, required privileges, certificate trust and external administrator-provisioning availability in `specs/008-migrate-sql-server/quickstart.md` without storing sensitive connection details; keep deployment blocked where unconfirmed.
- [X] T003 Inventory active PostgreSQL dependencies, SQL syntax, model constraints, migrations, runtime settings and exposed provisioning tooling in `backend/SmartSociety.Api/Program.cs`, `backend/SmartSociety.Infrastructure/`, `backend/SmartSocietynet48.Api/` and `backend/SmartSocietynet48.Infrastructure/`; record the inventory and schema ownership decisions in `specs/008-migrate-sql-server/research.md`.

## Phase 2: Foundational Prerequisites

**Purpose**: Establish the two SQL Server provider paths and a common schema contract.

- [X] T004 [P] Replace the PostgreSQL EF provider with the compatible EF Core 10 SQL Server provider in `backend/SmartSociety.Infrastructure/SmartSociety.Infrastructure.csproj`, retaining existing shared project references.
- [X] T005 [P] Replace Npgsql with a supported Microsoft.Data.SqlClient 6.1 LTS patch while retaining Dapper in `backend/SmartSocietynet48.Infrastructure/SmartSocietynet48.Infrastructure.csproj`.
- [X] T006 Configure SQL Server and secure connection validation in `backend/SmartSociety.Api/Program.cs`; preserve endpoint enablement, privacy-safe errors, SQL login/password, remote encryption and certificate validation, and ensure the destructive setup script never runs on startup.
- [X] T007 [P] Replace Npgsql connection/transaction usage in `backend/SmartSocietynet48.Infrastructure/Persistence/DatabaseScope.cs` with request-scoped SQL Server connections, parameterized operations, transaction handling and audit flushing; retain the shared date mapping in `backend/SmartSocietynet48.Infrastructure/Persistence/CivilDateTypeHandler.cs`.
- [X] T008 [P] Port SQL Server login/connection security validation and safe infrastructure exceptions in `backend/SmartSocietynet48.Api/Configuration/CompatibilitySettings.cs` and `backend/SmartSocietynet48.Api/Filters/SafeExceptionFilter.cs`, preserving fail-closed behavior and remote certificate validation.
- [X] T009 Convert identity and society access constraints in `backend/SmartSociety.Infrastructure/Persistence/SocietyDbContext.cs`, preserving [data-model.md fields `IdentityUser.NormalizedUserName`, `IdentityRole.NormalizedName`, `RefreshSession.TokenHash`, `SocietyMembership.SocietyId`, `SocietyMembership.UserId`, `SocietyMembership.Status`, `RolePermission.SocietyId`, `RolePermission.Role`, `RolePermission.Resource`, and `RolePermission.Action`](data-model.md#constrained-field-index).
- [X] T010 Convert premises, resident and document mappings and SQL Server checks in `backend/SmartSociety.Infrastructure/Persistence/SocietyDbContext.cs`, preserving [data-model.md fields `Building.SocietyId`, `Building.Name`, `Wing.BuildingId`, `Wing.Name`, `Floor.WingId`, `Floor.Name`, `Flat.FloorId`, `Flat.Identifier`, `Flat.Area`, `Flat.ParkingCount`, `Flat.UsesSharedParking`, `Flat.OccupancyStatus`, `Resident.Status`, `Ownership.EffectiveFrom`, `Ownership.EffectiveUntil`, `Occupancy.MoveInDate`, `Occupancy.MoveOutDate`, and `Document.StorageName`](data-model.md#constrained-field-index).
- [X] T011 Convert billing mappings, decimal precision and SQL Server filtered indexes in `backend/SmartSociety.Infrastructure/Persistence/SocietyDbContext.cs`, preserving [data-model.md fields `ChargeRule.Rate`, `ChargeRule.TaxRate`, `ChargeRule.EffectiveFrom`, `ChargeRule.EffectiveUntil`, `ChargeRule.Version`, `PenaltyPolicy.MonthlyAmount`, `PenaltyPolicy.TaxRate`, `Invoice.SocietyId`, `Invoice.FlatId`, `Invoice.CycleId`, `Invoice.InvoiceGroup`, `Invoice.Status`, `Invoice.Subtotal`, `Invoice.TaxTotal`, `Invoice.Total`, `InvoicePaymentRequest.SocietyId`, `InvoicePaymentRequest.Reference`, `InvoicePaymentRequest.InvoiceId`, `InvoicePaymentRequest.IsCurrent`, `InvoicePaymentRequest.Amount`, `InvoicePaymentRequest.Currency`, and `InvoicePaymentRequest.SupersededAt`](data-model.md#constrained-field-index).
- [X] T012 Convert finance, notification and audit mappings, unique indexes, checks and collation-sensitive semantics in `backend/SmartSociety.Infrastructure/Persistence/SocietyDbContext.cs`, preserving [data-model.md fields `Payment.Amount`, `Payment.Currency`, `Payment.ExternalReference`, `Payment.Status`, `PaymentAllocation.LineAmount`, `PaymentAllocation.TaxAmount`, `PaymentAllocation.Amount`, `FinancialSubmission.SocietyId`, `FinancialSubmission.ActorId`, `FinancialSubmission.Operation`, `FinancialSubmission.SubmissionIdentifier`, `FinancialSubmission.RequestFingerprint`, `Notification.RecipientUserId`, `Notification.EventType`, `Notification.RelatedInvoiceId`, `Notification.RelatedPaymentId`, `Notification.DeliveryState`, and `AuditEvent.Outcome`](data-model.md#constrained-field-index).
- [X] T013 Complete the remaining model-wide SQL Server mapping in `backend/SmartSociety.Infrastructure/Persistence/SocietyDbContext.cs`: bounded indexed strings without silent truncation, composite society foreign keys, delete behavior, null uniqueness, GUIDs, civil dates, offset-aware times and current JSON semantics, using the full model inventory from T003.

**Checkpoint**: Provider foundations and model conversion are ready for a single
SQL Server baseline. T009-T013 edit the same file and must be sequential.

## Phase 3: User Story 1 - Prepare a New Database (Priority: P1)

**Goal**: Deliver a self-contained, SSMS-runnable schema script for both hosts.

**Independent acceptance criterion**: An operator runs the script against a prepared
target, observes the required schema and reference data, and can start each host;
reruns remove application-owned table data without modifying unrelated objects.
Behavioral acceptance remains subject to the separately approved verification phase.

- [X] T014 [US1] Establish a SQL Server baseline and snapshot in `backend/SmartSociety.Infrastructure/Persistence/Migrations/`, excluding PostgreSQL-specific migrations from the active SQL Server migration path while retaining their historical record and consistent migration bookkeeping.
- [X] T015 [US1] Create `backend/sqlserver-setup.sql` from the authoritative SQL Server baseline, including all application tables, indexes, constraints and required non-user reference data but no accounts, credentials or transferred data.
- [X] T016 [US1] Add explicit expected-database and destructive-confirmation guards, system-database rejection, engine/compatibility and permission checks to `backend/sqlserver-setup.sql` before any destructive operation.
- [X] T017 [US1] Add an explicit application-owned object manifest and dependency preflight to `backend/sqlserver-setup.sql`; refuse ambiguous ownership or unrelated dependencies, preserve unrelated objects and shared migration history, and recreate only authorized application objects in dependency order.
- [X] T018 [US1] Add SSMS-compatible failure handling, transaction/batch behavior, clear completion status and safe rerun/recovery guidance to `backend/sqlserver-setup.sql`; ensure no failed batch is reported as successful.
- [X] T019 [P] [US1] Document the exact script path, destructive effects, target selection, prerequisites, privileges, external administrator dependency and interrupted-run recovery in `backend/README.md` after the baseline and script contract are defined.

**Checkpoint**: The schema deliverable is complete; independent host startup depends
on the connection foundations and, where required, the US2 host conversions.

## Phase 4: User Story 2 - Operate Both APIs on the Supported Database (Priority: P1)

**Goal**: Connect both API hosts to the shared SQL Server database without PostgreSQL.

**Independent acceptance criterion**: Each host connects independently using the
externally provisioned account and an authorized society-record journey; writes by
either host are visible to the other. The full supported-operation claim also depends
on US3's financial and compatibility work.

- [X] T020 [P] [US2] Convert SQL Server identity and refresh-session SQL in `backend/SmartSocietynet48.Infrastructure/Identity/IdentityStore.cs` and `backend/SmartSocietynet48.Infrastructure/Identity/RefreshSessionStore.cs`, preserving account, role and session behavior.
- [X] T021 [P] [US2] Convert parameterized society, membership, permissions and pagination SQL in `backend/SmartSocietynet48.Infrastructure/Societies/SocietyStore.cs` and `backend/SmartSocietynet48.Infrastructure/Security/SocietyAccessReader.cs`, preserving authorization and response contracts.
- [X] T022 [P] [US2] Convert resident, ownership, occupancy and document SQL in `backend/SmartSocietynet48.Infrastructure/Residents/ResidentStore.cs` and `backend/SmartSocietynet48.Infrastructure/Documents/DocumentStore.cs`, preserving society isolation, document metadata and protected file access.
- [X] T023 [P] [US2] Convert notification and report queries, pagination, date extraction and text conversions in `backend/SmartSocietynet48.Infrastructure/Notifications/NotificationStore.cs` and `backend/SmartSocietynet48.Infrastructure/Reports/ReportStore.cs`, preserving read behavior and recipient isolation.
- [X] T024 [US2] Convert non-lock PostgreSQL statements, pagination, generated-value handling and conflict semantics in `backend/SmartSocietynet48.Infrastructure/Billing/BillingStore.cs` and `backend/SmartSocietynet48.Infrastructure/Payments/PaymentStore.cs`, retaining existing business and transaction boundaries.
- [X] T025 [US2] Port the remaining exposed PostgreSQL provisioning command in `backend/SmartSociety.Api/Auth/InitialPlatformAdminProvisioner.cs` to safe SQL Server behavior without creating a default administrator or making that command a prerequisite for external provisioning.
- [X] T026 [P] [US2] Replace PostgreSQL placeholders and provider references with secret-free SQL Server configuration examples in `backend/SmartSociety.Api/Properties/launchSettings.template.json` and `backend/SmartSocietynet48.Api/Web.config`; do not edit ignored local secrets.
- [X] T027 [US2] Remove remaining active Npgsql references, PostgreSQL runtime startup messages and non-financial PostgreSQL SQL across `backend/SmartSociety.Api/`, `backend/SmartSociety.Infrastructure/`, `backend/SmartSocietynet48.Api/` and `backend/SmartSocietynet48.Infrastructure/`, while excluding retained historical migration records from runtime; leave financial lock and replay conversion to T029-T032.

**Checkpoint**: Host connectivity and non-financial stores are converted. Full
cross-host support, including financial serialization, requires US3.

## Phase 5: User Story 3 - Preserve Existing Application Behavior (Priority: P2)

**Goal**: Preserve authorization, financial correctness, auditing and client contracts
across both hosts using newly created data.

**Independent acceptance criterion**: With a prepared database and authorized
accounts, representative resident, document, billing, payment, reporting,
notification and audit operations retain existing outcomes on both hosts.

- [X] T028 [US3] Define one bounded, privacy-safe canonical financial lock resource naming and ordering contract shared by both hosts in `backend/SmartSociety.Application/Finance/FinancialLockResource.cs`; preserve the existing financial scopes and avoid truncation collisions. Acquire multiple flat locks in GUID order, then invoice request locks, then external-reference locks; use transaction ownership and the `public` principal.
- [X] T029 [P] [US3] Replace PostgreSQL advisory locks with transaction-owned SQL Server application locks using T028's shared resources, principal and ordering in `backend/SmartSociety.Infrastructure/Billing/PenaltyCalculator.cs`, `backend/SmartSociety.Infrastructure/Billing/InvoiceService.cs`, `backend/SmartSociety.Infrastructure/Billing/InvoicePaymentRequestService.cs` and `backend/SmartSociety.Infrastructure/Payments/PaymentService.cs`; surface negative lock return codes and roll back on failure.
- [X] T030 [P] [US3] Apply the same transaction-owned lock resources, principal, order and failure handling in `backend/SmartSocietynet48.Infrastructure/Billing/BillingStore.cs` and `backend/SmartSocietynet48.Infrastructure/Payments/PaymentStore.cs` after T024 and T028; do not expose payment references in lock names or logs.
- [X] T031 [P] [US3] Replace PostgreSQL conflict insertion with transaction-safe SQL Server insert-or-existing behavior in `backend/SmartSociety.Infrastructure/Finance/FinancialTransaction.cs`, preserving authorization-before-replay, unique submission scope and atomic mutation/outcome/audit commits.
- [X] T032 [P] [US3] Implement the equivalent submission conflict and rollback semantics in `backend/SmartSocietynet48.Infrastructure/Finance/FinancialTransactionAdapter.cs`, preserving the same shared scope, replay and audit boundaries as T031.
- [ ] T033 [US3] Review and correct SQL Server date/time, collation, comparison, null ordering and financial precision behavior across `backend/SmartSociety.Infrastructure/` and `backend/SmartSocietynet48.Infrastructure/` against `specs/008-migrate-sql-server/data-model.md`, without weakening existing checks or changing HTTP contracts.
- [ ] T034 [US3] Review society authorization, document access, session behavior, financial adjustment history, error sanitization and notification commit boundaries against `specs/008-migrate-sql-server/contracts/http-api.md` in `backend/SmartSociety.Api/` and `backend/SmartSocietynet48.Api/`; correct migration-caused differences in the responsible adapters.

**Checkpoint**: The implementation is ready for separately approved behavioral and
concurrency verification; no plan task alone establishes production readiness.

## Phase 6: Polish & Cross-Cutting Concerns

- [X] T035 [P] Update SQL Server deployment, secret handling, script use, schema ownership, external administrator provisioning and recovery guidance in `docs/deployment-operations.md`.
- [X] T036 [P] Update SQL Server setup and deployment prerequisites in `docs/deployment-iis.md` and `docs/deployment-linux.md` without changing unrelated deployment behavior.
- [X] T037 [P] Update net48 SQL Server configuration, protected connection settings, driver prerequisites and production gates in `docs/net48-api-deployment.md`.
- [ ] T038 Reconcile final script location, operational commands, documented schema ownership, limitations and expected startup outcomes in `specs/008-migrate-sql-server/quickstart.md` and `backend/README.md`.
- [X] T039 Build the solution and publish each host independently using the documented commands in `specs/008-migrate-sql-server/quickstart.md`; fix migration-caused build failures and record actual results without recording secrets.
- [X] T040 Review `backend/sqlserver-setup.sql` and the active dependency graph against `specs/008-migrate-sql-server/contracts/database-setup.md`, confirming no automatic destructive execution, credentials, active PostgreSQL requirement or unapproved data transfer; document unresolved deployment gates in `specs/008-migrate-sql-server/quickstart.md`.
- [X] T041 Record in `specs/008-migrate-sql-server/quickstart.md` that production is blocked until the owner approves the spec and applicable exception, environment prerequisites are confirmed, and a separately approved behavioral/concurrency verification phase has completed; do not create test cases in this phase.

## Dependencies & Execution Order

### Phase dependencies

- T001 gates all implementation. T002 records deployment prerequisites; a target
  environment is required before actual script execution or live verification.
- T003 precedes provider/model work. T004 and T005 may run concurrently; T004 precedes
  T006, while T005 precedes T007 and T008. T009-T013 are sequential because they
  modify one model file.
- US1 follows the provider/model foundation. T014 precedes T015-T018; script tasks
  T015-T018 modify the same file and must be sequential.
- US2 follows the provider/model foundation and uses the US1 baseline for integrated
  operation. T020-T023 touch separate adapters and may run concurrently. T024 precedes
  T030 because both edit the same billing/payment files.
- US3 follows relevant US2 conversions. T028 precedes T029-T030. T031 and T032 use
  distinct files; T033-T034 follow all affected adapter edits. US2's claim of complete
  supported operations depends on US3, so do not mark it fully complete early.
- Polish follows the relevant stories. T035-T037 can run concurrently; T038-T041 run
  after implementation and documentation edits. Builds and operational checks do not
  replace the later separately approved verification phase.

### User-story dependency graph

`Approval + setup -> Foundation -> US1 (schema/script) -> US2 (both hosts) -> US3 (behavior/finance) -> Polish`

Non-overlapping US2 store conversions can begin after foundation while US1 script work
is underway; integrated acceptance requires the US1 schema. This feature's stories
are not wholly independent because they share schema and finance invariants.

## Parallel Examples

- **US1**: After T014, T019's documentation can be drafted alongside T015-T018's
  script work; T015-T018 themselves must not run in parallel because they edit the
  same script.
- **US2**: After foundation, T020, T021, T022 and T023 can run in parallel because
  their file sets do not overlap.
- **US3**: After T024 and T028, T029, T030, T031 and T032 can run in parallel because
  they modify different host-specific files.

## Implementation Strategy

1. Secure approvals, complete the inventory and provider/model foundation.
2. Deliver the US1 SQL Server schema script as the first milestone. It is not a
   complete product MVP until the required host connections and finance behavior are
   available; never execute its destructive path without target confirmation.
3. Complete US2 host conversions and US3 financial/authorization preservation, then
   perform the permitted builds and operational review.
4. Obtain separate approval for the later verification phase before claiming
   behavioral parity or production readiness.
