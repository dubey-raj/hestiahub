# Tasks: .NET Framework 4.8 API Compatibility

**Input**: Design documents from `/specs/007-net48-api-compatibility/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md

**Tests**: No test-case or test-project tasks are included. The constitution defers test planning to a separately approved phase.

**Organization**: Tasks are grouped by user story. User Story 2 is scheduled before User Story 1 because the shared Domain/Application core is a required implementation dependency for the new host.

## Format: `- [ ] [TaskID] [P?] [Story?] Description`

## Phase 1: Setup (Project Initialization)

**Purpose**: Establish the governance gate and initialize both net48 projects without changing the existing API target.

- [X] T001 Record the approved exception to the .NET 10-only backend rule in `specs/007-net48-api-compatibility/plan.md`; stop implementation if FR-014 approval is absent.
- [X] T002 Create the `SmartSocietynet48.Api` .NET Framework 4.8 ASP.NET Web API project in `backend/SmartSocietynet48.Api/SmartSocietynet48.Api.csproj`.
- [X] T003 [P] Create the `SmartSocietynet48.Infrastructure` .NET Framework 4.8 class-library project in `backend/SmartSocietynet48.Infrastructure/SmartSocietynet48.Infrastructure.csproj`.
- [X] T004 Add `SmartSocietynet48.Api` and `SmartSocietynet48.Infrastructure` to `backend/SmartSociety.sln` with independent build configurations.
- [X] T005 [P] Add shared compiler, nullable-context, and package-version policy required by the netstandard/net48 projects in `backend/Directory.Build.props` and `backend/Directory.Packages.props`.
- [X] T006 [P] Create IIS publishing configuration for the new host in `backend/SmartSocietynet48.Api/Properties/PublishProfiles/Compatibility.pubxml`.
- [X] T007 [P] Create the net48 prerequisite and configuration reference in `docs/net48-api-deployment.md`.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Create the .NET Standard 2.0 compatibility surface and shared contracts required by both API hosts.

**⚠️ CRITICAL**: No user story work can begin until this phase is complete.

- [X] T008 Retarget Domain to .NET Standard 2.0 in `backend/SmartSociety.Domain/SmartSociety.Domain.csproj` while preserving one consumable assembly for the current and net48 hosts.
- [X] T009 Retarget Application to .NET Standard 2.0 in `backend/SmartSociety.Application/SmartSociety.Application.csproj` and retain its Domain project reference.
- [X] T010 [P] Add compatibility attributes required by lowered records to `backend/SmartSociety.Application/Compatibility/CompilerAttributes.cs` and `backend/SmartSociety.Domain/Compatibility/CompilerAttributes.cs`.
- [X] T011 Implement the `CivilDate` value object with constraints from `data-model.md (Civil Date.Year, Civil Date.Month, Civil Date.Day, Civil Date.Wire form, Civil Date.Day order)` in `backend/SmartSociety.Domain/Dates/CivilDate.cs`.
- [X] T012 [P] Add System.Text.Json conversion for `CivilDate` in `backend/SmartSociety.Domain/Dates/CivilDateJsonConverter.cs`.
- [X] T013 [P] Add Newtonsoft.Json conversion for `CivilDate` in `backend/SmartSocietynet48.Api/Serialization/CivilDateJsonConverter.cs`.
- [X] T014 Replace shared `DateOnly` fields in society, resident, billing, payment, and penalty domain entities with `CivilDate` in `backend/SmartSociety.Domain/`.
- [X] T015 Replace shared `DateOnly` fields and method parameters in Application DTOs and interfaces with `CivilDate` in `backend/SmartSociety.Application/`.
- [X] T016 Replace net10-only Application guard and constructor patterns with .NET Standard-compatible code in `backend/SmartSociety.Application/Security/SocietyAuthorization.cs`.
- [X] T017 Replace generic or framework-specific JSON enum metadata in Domain with host-configured enum serialization in `backend/SmartSociety.Domain/Residents/Resident.cs` and `backend/SmartSociety.Domain/`.
- [X] T018 Add the clock, audit writer, and unit-of-work ports from `contracts/application-ports.md` in `backend/SmartSociety.Application/Infrastructure/`.
- [X] T019 [P] Add identity and session-store ports from `contracts/application-ports.md` in `backend/SmartSociety.Application/Identity/`.
- [X] T020 [P] Add society, resident, and document-store ports from `contracts/application-ports.md` in `backend/SmartSociety.Application/Stores/`.
- [X] T021 [P] Add billing, payment, notification, and report/export ports from `contracts/application-ports.md` in `backend/SmartSociety.Application/Stores/`.
- [X] T022 Define shared financial transaction request/result types and the authorization callback contract from `data-model.md (Runtime Infrastructure Adapter.Transaction scope)` in `backend/SmartSociety.Application/Finance/FinancialTransaction.cs`.
- [X] T023 [P] Define safe Problem Details and compatibility error mapping shared by both hosts in `backend/SmartSociety.Application/Errors/`.
- [X] T024 Add request and response-shape parity references for `data-model.md (Compatibility Contract.Inputs, Compatibility Contract.Outputs, Compatibility Contract.Security)` in `backend/SmartSociety.Application/Contracts/ApiCompatibility.cs`.
- [X] T025 Add EF Core 10 conversions for `CivilDate` so shared values retain PostgreSQL date mappings in `backend/SmartSociety.Infrastructure/Persistence/SocietyDbContext.cs`.
- [X] T026 [P] Add net10 JSON configuration for `CivilDate` and existing enum behavior in `backend/SmartSociety.Api/Serialization/JsonOptions.cs`.
- [X] T027 Build Domain, Application, Infrastructure, and the current API after retargeting by updating `backend/SmartSociety.Infrastructure/SmartSociety.Infrastructure.csproj` only where required for the shared references.
- [X] T028 Correct any current host compilation regressions caused by shared compatibility changes without changing public behavior in `backend/SmartSociety.Api/` and `backend/SmartSociety.Infrastructure/`.

**Checkpoint**: Shared assemblies build as .NET Standard 2.0; `SmartSociety.Api` still builds as .NET 10.

---

## Phase 3: User Story 2 - Share Business Capabilities Across Both Runtimes (Priority: P1)

**Goal**: A shared change to business, authorization, financial, validation, or reporting behavior is consumed by both hosts through one Domain/Application implementation.

**Independent Test**: Build Domain/Application once, reference them from both hosts, and verify a representative shared rule change is consumed without duplicating its implementation.

### Shared workflow implementation

- [X] T029 [P] [US2] Move runtime-neutral society validation and permission-resolution orchestration into `backend/SmartSociety.Application/Societies/SocietyWorkflows.cs` while preserving the current service contract in `backend/SmartSociety.Infrastructure/Societies/SocietyService.cs`.
- [X] T030 [P] [US2] Move resident, family, ownership, occupancy, and directory validation into `backend/SmartSociety.Application/Residents/ResidentWorkflows.cs`.
- [X] T031 [P] [US2] Move document metadata, media-type, signature, and cleanup decisions into `backend/SmartSociety.Application/Documents/DocumentWorkflows.cs`.
- [X] T032 [P] [US2] Move charge-rule, billing-cycle, invoice, and penalty orchestration into `backend/SmartSociety.Application/Billing/BillingWorkflows.cs`.
- [X] T033 [P] [US2] Move payment allocation, reconciliation, correction, and adjustment orchestration into `backend/SmartSociety.Application/Payments/PaymentWorkflows.cs`.
- [X] T034 [P] [US2] Move report filter, sort, paging, financial-year, and export decision logic into `backend/SmartSociety.Application/Reports/ReportWorkflows.cs`.
- [X] T035 [P] [US2] Move notification read/delete and post-commit dispatch decisions into `backend/SmartSociety.Application/Notifications/NotificationWorkflows.cs`.
- [X] T036 [US2] Move financial idempotency and replay orchestration from EF-specific code into `backend/SmartSociety.Application/Finance/FinancialTransaction.cs` with a port-backed transaction implementation.
- [X] T037 [US2] Update `backend/SmartSociety.Infrastructure/Societies/` and `backend/SmartSociety.Infrastructure/Security/` to delegate shared society and authorization workflows through Application ports.
- [X] T038 [US2] Update `backend/SmartSociety.Infrastructure/Residents/` and `backend/SmartSociety.Infrastructure/Documents/` to delegate shared resident/document workflows while retaining EF Core and filesystem I/O.
- [X] T039 [US2] Update `backend/SmartSociety.Infrastructure/Billing/`, `backend/SmartSociety.Infrastructure/Payments/`, and `backend/SmartSociety.Infrastructure/Finance/` to delegate shared financial workflows while retaining EF Core transactions.
- [X] T040 [US2] Update `backend/SmartSociety.Infrastructure/Reports/` and `backend/SmartSociety.Infrastructure/Notifications/` to delegate shared reporting/notification workflows while retaining EF Core, PDF/XLSX, and email I/O.
- [X] T041 [US2] Refactor the existing API and Infrastructure dependency registrations to consume the shared workflows in `backend/SmartSociety.Api/Program.cs` and `backend/SmartSociety.Infrastructure/`.
- [X] T042 [P] [US2] Remove net10-only runtime types from all public Application contracts in `backend/SmartSociety.Application/` using `contracts/application-ports.md`.
- [X] T043 [US2] Implement the constrained civil-date calculations for effective periods, billing, payments, penalties, and reports cited in `data-model.md (Civil Date.Year, Civil Date.Month, Civil Date.Day, Civil Date.Day order)` in `backend/SmartSociety.Application/`.
- [X] T044 [US2] Verify no Domain/Application rule is duplicated in `backend/SmartSocietynet48.Infrastructure/` or `backend/SmartSocietynet48.Api/` by documenting permitted adapter-only boundaries in `specs/007-net48-api-compatibility/contracts/application-ports.md`.
- [X] T045 [US2] Build and publish the shared Domain/Application assemblies independently in `backend/SmartSociety.Domain/SmartSociety.Domain.csproj` and `backend/SmartSociety.Application/SmartSociety.Application.csproj`.

**Checkpoint**: One authoritative shared core is consumable by both runtimes; current Infrastructure implements the ports without behavior drift.

---

## Phase 4: User Story 1 - Deploy an API on the Legacy-Compatible Server (Priority: P1) 🎯 MVP

**Goal**: Deploy `SmartSocietynet48.Api` to IIS on .NET Framework 4.8 with the same client and persisted-data behavior as the current host.

**Independent Test**: Publish the net48 host, start it with secure synthetic configuration, complete authentication, and access representative society, resident, document, financial, report, and notification workflows.

### Net48 Infrastructure

- [X] T046 [P] [US1] Implement request-scoped Npgsql connection and unit-of-work services for `data-model.md (Runtime Infrastructure Adapter.Persistence owner, Runtime Infrastructure Adapter.Transaction scope)` in `backend/SmartSocietynet48.Infrastructure/Persistence/`.
- [X] T047 [P] [US1] Implement read-only schema compatibility/version validation. Superseded: the startup check was removed in favor of operator-verified production SQL scripts.
- [X] T048 [P] [US1] Implement ASP.NET Core Identity-table reads, role lookups, lockout checks, and compatible password verification in `backend/SmartSocietynet48.Infrastructure/Identity/`.
- [X] T049 [P] [US1] Implement atomic refresh-session create/rotate/revoke/read operations in `backend/SmartSocietynet48.Infrastructure/Identity/RefreshSessionStore.cs`.
- [X] T050 [P] [US1] Implement the society, membership, permission, and premises data adapter in `backend/SmartSocietynet48.Infrastructure/Societies/SocietyStore.cs`.
- [X] T051 [P] [US1] Implement resident, family, ownership, occupancy, flat-relationship, and directory adapters in `backend/SmartSocietynet48.Infrastructure/Residents/ResidentStore.cs`.
- [X] T052 [P] [US1] Implement protected document storage and metadata operations matching the current signature/path/cleanup contract in `backend/SmartSocietynet48.Infrastructure/Documents/DocumentStore.cs`.
- [X] T053 [P] [US1] Implement charge, cycle, invoice, penalty, and invoice-request adapters in `backend/SmartSocietynet48.Infrastructure/Billing/BillingStore.cs`.
- [X] T054 [P] [US1] Implement payment, allocation, advance, reconciliation, and adjustment adapters in `backend/SmartSocietynet48.Infrastructure/Payments/PaymentStore.cs`.
- [X] T055 [P] [US1] Implement notification, delivery-failure, report, dashboard, and export data adapters in `backend/SmartSocietynet48.Infrastructure/Reports/`.
- [X] T056 [US1] Implement financial replay/conflict and PostgreSQL `ON CONFLICT` behavior through the shared transaction port in `backend/SmartSocietynet48.Infrastructure/Finance/FinancialTransactionAdapter.cs`.
- [X] T057 [P] [US1] Implement safe email and PDF/XLSX adapter boundaries without duplicating shared notification/report decisions in `backend/SmartSocietynet48.Infrastructure/Notifications/`.

### Net48 host and route mapping

- [X] T058 [US1] Add IIS bootstrap, Web API routing, HTTPS enforcement, and request-scoped DI in `backend/SmartSocietynet48.Api/Global.asax.cs` and `backend/SmartSocietynet48.Api/App_Start/WebApiConfig.cs`.
- [X] T059 [P] [US1] Add secure connection, signing, CORS, document-root, and application settings validation in `backend/SmartSocietynet48.Api/Configuration/CompatibilitySettings.cs` and `backend/SmartSocietynet48.Api/Web.config`.
- [X] T060 [P] [US1] Add JSON, civil-date, enum, and Problem Details formatting with the constraints from `data-model.md (Compatibility Contract.Inputs, Compatibility Contract.Outputs)` in `backend/SmartSocietynet48.Api/Serialization/JsonConfiguration.cs`.
- [X] T061 [P] [US1] Add global fixed-window rate limiting, HTTPS, CORS, safe exception, trace, and privacy-safe logging handlers in `backend/SmartSocietynet48.Api/Filters/`.
- [X] T062 [P] [US1] Add audit metadata and after-request audit completion behavior in `backend/SmartSocietynet48.Api/Auditing/`.
- [X] T063 [US1] Implement JWT validation that checks issuer, audience, lifetime, active session, user lockout, and current account state in `backend/SmartSocietynet48.Api/Auth/JwtAuthenticationHandler.cs`.
- [X] T064 [US1] Implement antiforgery, login, refresh, logout, and session controllers from `contracts/http-api-compatibility.md` in `backend/SmartSocietynet48.Api/Controllers/AuthController.cs`.
- [X] T065 [P] [US1] Implement platform dashboard, society profile, registration, user, premises, membership, and permission controllers from `contracts/http-api-compatibility.md` in `backend/SmartSocietynet48.Api/Controllers/SocietyController.cs`.
- [X] T066 [P] [US1] Implement resident, family, ownership, occupancy, directory, upload, and download controllers in `backend/SmartSocietynet48.Api/Controllers/ResidentController.cs`.
- [X] T067 [P] [US1] Implement charge-rule, billing-cycle, penalty, invoice, UPI request, and invoice PDF controllers in `backend/SmartSocietynet48.Api/Controllers/BillingController.cs`.
- [X] T068 [P] [US1] Implement payment, reconciliation, receipt, balance, and financial-adjustment controllers in `backend/SmartSocietynet48.Api/Controllers/PaymentController.cs`.
- [X] T069 [P] [US1] Implement dashboard, report, export, email-failure, and user-notification controllers in `backend/SmartSocietynet48.Api/Controllers/ReportController.cs`.
- [X] T070 [US1] Map all 72 route registrations from `specs/007-net48-api-compatibility/contracts/http-api-compatibility.md` in `backend/SmartSocietynet48.Api/App_Start/WebApiConfig.cs`.
- [X] T071 [US1] Implement SPA fallback/static-file behavior or operational same-origin routing configuration in `backend/SmartSocietynet48.Api/Web.config`.
- [X] T072 [US1] Build the net48 solution projects and correct only runtime-compatibility issues in `backend/SmartSocietynet48.Api/` and `backend/SmartSocietynet48.Infrastructure/`.
- [X] T073 [US1] Publish the new host with IIS output and verify no .NET 10 host/runtime assembly is included in `backend/SmartSocietynet48.Api/Properties/PublishProfiles/Compatibility.pubxml`.
- [ ] T074 [US1] Execute the authentication, shared-state, financial replay, route-contract, and IIS rollback checks in `specs/007-net48-api-compatibility/quickstart.md`.

**Checkpoint**: The net48 host starts independently, serves the full route contract, and interoperates with the existing database and documents.

---

## Phase 5: User Story 3 - Preserve the Existing API (Priority: P1)

**Goal**: The existing .NET 10 `SmartSociety.Api` retains its target, identity, behavior, and independent deployment.

**Independent Test**: Build/publish the current API after all shared refactors and verify representative routes, configuration, and persisted effects remain unchanged without deploying the net48 host.

- [X] T075 [US3] Keep `TargetFramework` and public project identity unchanged in `backend/SmartSociety.Api/SmartSociety.Api.csproj`.
- [X] T076 [US3] Update the existing host to consume shared civil-date and serialization configuration without changing wire output in `backend/SmartSociety.Api/Program.cs` and `backend/SmartSociety.Api/Serialization/JsonOptions.cs`.
- [X] T077 [P] [US3] Update existing endpoint request/response conversions to use `CivilDate` while preserving route/query/body shapes in `backend/SmartSociety.Api/Auth/`, `backend/SmartSociety.Api/Societies/`, `backend/SmartSociety.Api/Residents/`, `backend/SmartSociety.Api/Billing/`, `backend/SmartSociety.Api/Payments/`, and `backend/SmartSociety.Api/Reports/`.
- [X] T078 [US3] Update the EF Core adapters to satisfy new Application ports without changing migrations or current mappings in `backend/SmartSociety.Infrastructure/`.
- [X] T079 [US3] Verify the current API has no project or assembly reference to `SmartSocietynet48.Api` or `SmartSocietynet48.Infrastructure` in `backend/SmartSociety.sln` and `backend/SmartSociety.Api/SmartSociety.Api.csproj`.
- [X] T080 [US3] Build and publish `SmartSociety.Api` independently using the commands in `specs/007-net48-api-compatibility/quickstart.md`.
- [ ] T081 [US3] Run representative society, resident, document, billing, payment, report, and notification checks only against the .NET 10 host using `backend/README.md`.
- [X] T082 [US3] Verify database migrations remain owned by the existing EF Core project in `backend/SmartSociety.Infrastructure/Persistence/Migrations/`.
- [X] T083 [US3] Document the independent .NET 10 rollback path and prove net48 removal does not alter its publish output in `docs/deployment-operations.md`.

**Checkpoint**: The existing API remains .NET 10, independently publishable, and interoperable after every shared-core change.

---

## Phase 6: Polish & Cross-Cutting Concerns

**Purpose**: Complete operator documentation, parity review, and security/maintainability checks across both hosts.

- [X] T084 [P] Update backend prerequisites, shared build, and independent publish instructions in `backend/README.md`.
- [X] T085 [P] Update Windows IIS and Linux-container deployment guidance to distinguish both API hosts in `docs/deployment-operations.md`.
- [X] T086 [P] Document net48-only configuration, antiforgery material, TLS, logging, file permissions, and secret handling in `docs/net48-api-deployment.md`.
- [X] T087 [P] Document the approved shared/data/infrastructure boundaries and rejected alternatives in `specs/007-net48-api-compatibility/research.md`.
- [X] T088 Compare the 72 current routes against the net48 routes and record any approved exception in `specs/007-net48-api-compatibility/contracts/http-api-compatibility.md`.
- [X] T089 Review all protected workflows for server-derived identity, deny-by-default authorization, safe auditing, and no sensitive logging in `backend/SmartSociety.Application/`, `backend/SmartSociety.Infrastructure/`, `backend/SmartSocietynet48.Infrastructure/`, and `backend/SmartSocietynet48.Api/`.
- [X] T090 Review financial workflows for clean-context enforcement, atomic commit, replay/conflict behavior, and post-commit notification ordering across `backend/SmartSociety.Application/Finance/`, `backend/SmartSociety.Infrastructure/Finance/`, and `backend/SmartSocietynet48.Infrastructure/Finance/`.
- [ ] T091 Establish representative before/after route-latency observations and record limitations without adding automated tests in `specs/007-net48-api-compatibility/quickstart.md`.
- [ ] T092 Run the complete manual validation sequence for both hosts and capture pass/fail results in `specs/007-net48-api-compatibility/quickstart.md`.
- [X] T093 Review the implementation and deployment evidence against FR-001 through FR-014 in `specs/007-net48-api-compatibility/spec.md`.
- [X] T094 Review the constitution exception, security posture, and production-support implications before production enablement in `specs/007-net48-api-compatibility/plan.md`.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: Depends on owner approval of the constitutional exception.
- **Foundational (Phase 2)**: Depends on Setup; blocks every story.
- **User Story 2 (Phase 3)**: Depends on Foundational and provides the shared workflows consumed by the net48 host.
- **User Story 1 (Phase 4)**: Depends on Phase 3 because its host delegates to the shared Application workflows.
- **User Story 3 (Phase 5)**: Can begin after Foundational and overlaps Phase 4 once the existing Infrastructure adapter is updated.
- **Polish (Phase 6)**: Depends on the desired story increments and final contract review.

### User Story Completion Order

1. **US2**: Establishes the single Domain/Application implementation and current adapter compatibility.
2. **US1**: Adds the net48 adapter and host over US2, producing the deployable MVP.
3. **US3**: Confirms the current API remains unchanged and independently deployable.

### Parallel Opportunities

- Setup: T003, T005, T006, and T007 can proceed independently after the project names are fixed.
- Foundation: compiler compatibility, converter, port-definition, and EF mapping work can run in parallel after the shared project targets are changed.
- US2: society, resident, document, billing, payment, report, and notification extraction tasks can proceed in parallel across different files.
- US1 Infrastructure: each domain store adapter can proceed in parallel after the unit-of-work and schema contracts exist.
- US1 Controllers: route-group controllers can proceed in parallel after authentication/configuration/formatting infrastructure is ready.
- US3 and documentation: independent publish checks and guide updates can proceed after shared refactoring is stable.

---

## Parallel Example: User Story 2

```powershell
# Independent shared-workflow extractions after Foundation:
Task: "T029 Move society workflows in SmartSociety.Application/Societies/SocietyWorkflows.cs"
Task: "T030 Move resident workflows in SmartSociety.Application/Residents/ResidentWorkflows.cs"
Task: "T031 Move document workflows in SmartSociety.Application/Documents/DocumentWorkflows.cs"
Task: "T032 Move billing workflows in SmartSociety.Application/Billing/BillingWorkflows.cs"
Task: "T033 Move payment workflows in SmartSociety.Application/Payments/PaymentWorkflows.cs"
Task: "T034 Move report workflows in SmartSociety.Application/Reports/ReportWorkflows.cs"
Task: "T035 Move notification workflows in SmartSociety.Application/Notifications/NotificationWorkflows.cs"
```

## Parallel Example: User Story 1

```powershell
# Independent net48 adapters after T046-T049:
Task: "T050 Implement society store in SmartSocietynet48.Infrastructure/Societies/SocietyStore.cs"
Task: "T051 Implement resident store in SmartSocietynet48.Infrastructure/Residents/ResidentStore.cs"
Task: "T052 Implement document store in SmartSocietynet48.Infrastructure/Documents/DocumentStore.cs"
Task: "T053 Implement billing store in SmartSocietynet48.Infrastructure/Billing/BillingStore.cs"
Task: "T054 Implement payment store in SmartSocietynet48.Infrastructure/Payments/PaymentStore.cs"
Task: "T055 Implement report/notification adapters in SmartSocietynet48.Infrastructure/Reports/"
```

---

## Implementation Strategy

### MVP First (Shared Core + User Story 1)

1. Complete Setup and Foundational phases.
2. Complete US2 shared workflow extraction.
3. Complete US1 through authentication, one authorized society read, and one shared-state write/read path.
4. Use `quickstart.md` to validate the first vertical slice.
5. Expand US1 by route group only after the slice proves interoperability.

### Incremental Delivery

1. Setup + Foundation → compatible shared assemblies.
2. US2 → no duplicated business workflows.
3. US1 → independently deployable net48 host.
4. US3 → explicit confirmation that the current .NET 10 host remains independent.
5. Polish → complete documentation, parity, security, and manual validation.

### Delivery Safeguards

- Stop immediately if FR-014 owner approval is absent.
- Do not alter existing migrations or let the net48 project evolve schema.
- Do not copy shared business workflows into net48 Infrastructure or controllers.
- Keep financial mutation and audit writes in one transaction.
- Keep antiforgery and protected host configuration separate even when using the same database.
- Complete a route group before moving to the next to limit parity risk.
