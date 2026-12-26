# Tasks: Simplify Society User and Unit Management

**Input**: Design documents from `specs/009-simplify-society-users/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/http-api.md, quickstart.md

**Tests**: Not included. The constitution prohibits planning or creating automated test cases in this phase; use the independent operational criteria and quickstart checks instead.

**Organization**: Tasks are grouped by user story so each increment can be implemented and validated independently after the shared foundation is complete.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Parallelizable when its prerequisites are complete and it touches different files.
- **[Story]**: Required only in user-story phases and maps to US1–US6 in spec.md.
- Every task includes an implementation or documentation file path.

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Prepare the existing projects and shared contracts for implementation without changing behavior.

- [X] T001 Confirm the 009 feature pointer and document the dual-host implementation scope in `.specify/feature.json` and `specs/009-simplify-society-users/plan.md`
- [X] T002 [P] Inventory existing society, identity, resident, billing, and navigation registrations to be extended in `backend/SmartSociety.Api/Program.cs` and `backend/SmartSocietynet48.Api/Infrastructure/RequestServices.cs`
- [X] T003 [P] Confirm existing build commands and document the feature migration/validation sequence in `backend/README.md` and `front-end/README.md`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Establish the canonical model, shared rules, schema, and persistence ports required by all stories.

**CRITICAL**: No user-story work may begin until this phase is complete.

- [X] T004 Add society/building/wing prefix fields and required unit states in `backend/SmartSociety.Domain/Societies/Society.cs` and `backend/SmartSociety.Domain/Societies/Premises.cs`, resolving `data-model.md` fields `Society.Prefix`, `Society.PrefixNormalized`, `Building.Prefix`, `Wing.Prefix`, and `Flat/Unit.UnitStatus`
- [X] T005 [P] Add canonical account credential-state records and enums in `backend/SmartSociety.Domain/Identity/AccountCredentialState.cs`, resolving `data-model.md` fields `AccountCredentialState.UserId`, `MustChangePassword`, `InitialPasswordIssuedAt`, `PasswordChangedAt`, `LastResetBy`, and `LastResetAt`
- [X] T006 [P] Add HouseholdAssignment and AssignmentKind records in `backend/SmartSociety.Domain/Residents/HouseholdAssignment.cs`, resolving `data-model.md` fields `HouseholdAssignment.Id`, `SocietyId`, `FlatId`, `PersonProfileId`, `AccountId`, `Kind`, `EffectiveFrom`, `EffectiveUntil`, `IsPrimary`, `CreatedAt`, `CreatedBy`, `EndedBy`, `EndedAt`, and `EndReason`
- [X] T007 [P] Add TenantApprovalRequest and state enums in `backend/SmartSociety.Domain/Residents/TenantApprovalRequest.cs`, resolving `data-model.md` fields `TenantApprovalRequest.Id`, `SocietyId`, `FlatId`, `PersonProfileId`, `Username`, `ProposedEffectiveFrom`, `ProposedEffectiveUntil`, `Status`, `SubmittedBy`, `SubmittedAt`, `ReviewedBy`, `ReviewedAt`, `DecisionReason`, `BatchId`, and `AssignmentId`
- [X] T008 [P] Extend household member data and person semantics in `backend/SmartSociety.Domain/Residents/Resident.cs`, resolving `data-model.md` fields `PersonProfile.Id`, `SocietyId`, `UserId`, `FullName`, `Email`, `Phone`, `EmergencyContact`, `Status`, `HouseholdMember.Id`, `SocietyId`, `HouseholdAssignmentId`, `PersonProfileId`, `Name`, `Relationship`, `EffectiveFrom`, and `EffectiveUntil`
- [X] T009 [P] Add immutable invoice recipient fields in `backend/SmartSociety.Domain/Billing/Invoice.cs`, resolving `data-model.md` fields `Invoice.RecipientType`, `RecipientName`, `RecipientPersonProfileId`, `RecipientAssignmentId`, and `RecipientResolvedAt`
- [X] T010 Add username, temporary-password, effective-period, overlap, and state-transition workflows in `backend/SmartSociety.Application/Identity/AccountWorkflows.cs` and `backend/SmartSociety.Application/Residents/HouseholdWorkflows.cs`
- [X] T011 Extend shared identity and household ports with username lookup, credential state, account creation, assignment, and approval contracts in `backend/SmartSociety.Application/Identity/IdentityPorts.cs` and `backend/SmartSociety.Application/Residents/ResidentService.cs`
- [X] T012 Configure EF mappings, constraints, indexes, relationships, and filtered active-assignment protections in `backend/SmartSociety.Infrastructure/Persistence/SocietyDbContext.cs`
- [X] T013 Create the authoritative SQL Server migration with schema changes and no cascading deletion of history in `backend/SmartSociety.Infrastructure/Persistence/Migrations/SqlServer/20261226123302_SimplifySocietyUsers.cs`
- [X] T014 Add legacy classification/backfill and reconciliation persistence for unambiguous, conflicting, and historical Ownership/Occupancy rows in `backend/SmartSociety.Infrastructure/Persistence/Migrations/SqlServer/20261226123302_SimplifySocietyUsers.cs`
- [X] T015 Implement the canonical username/credential-state EF adapter in `backend/SmartSociety.Infrastructure/Identity/AccountCredentialStore.cs` and integrate username lookup in `backend/SmartSociety.Infrastructure/Security/ExactIdentityStores.cs`
- [X] T016 [P] Implement equivalent username/credential-state SQL operations in `backend/SmartSocietynet48.Infrastructure/Identity/IdentityStore.cs`
- [X] T017 Add privacy-safe credential logging and one-time response filtering in `backend/SmartSociety.Api/Logging/PrivacySafeLoggerProvider.cs` and `backend/SmartSocietynet48.Api/Logging/ServerExceptionLog.cs`
- [X] T018 Add and register all canonical services for the .NET 10 host in `backend/SmartSociety.Api/Program.cs`
- [X] T019 [P] Add and register equivalent canonical services for the net48 host in `backend/SmartSocietynet48.Api/Infrastructure/RequestServices.cs`

**Checkpoint**: Shared models, migration, concurrency rules, credential state, and both persistence adapters are ready.

---

## Phase 3: User Story 1 - Create a Society with Its Default Administrator (Priority: P1) MVP

**Goal**: Society creation atomically creates one enabled society administrator named from the unique society prefix.

**Independent Test**: Create a society with a unique prefix in both APIs, confirm exactly one `<prefix>_admin` account, enforce mandatory password replacement, and confirm duplicate prefixes create no partial records.

- [X] T020 [US1] Extend society registration DTOs and response contracts with prefix and administrator credential result in `backend/SmartSociety.Application/Societies/SocietyService.cs`
- [X] T021 [P] [US1] Implement canonical prefix validation and username derivation in `backend/SmartSociety.Application/Societies/SocietyWorkflows.cs`
- [X] T022 [US1] Implement atomic society plus administrator creation with membership, role, default permissions, credential state, and audit in `backend/SmartSociety.Infrastructure/Societies/SocietyService.cs`
- [X] T023 [P] [US1] Implement equivalent atomic creation with serializable transaction and audit in `backend/SmartSocietynet48.Infrastructure/Societies/SocietyStore.cs`
- [X] T024 [US1] Update the .NET 10 society registration endpoint and compatibility endpoint behavior in `backend/SmartSociety.Api/Societies/SocietyEndpoints.cs`
- [X] T025 [P] [US1] Update the net48 society registration endpoint and compatibility endpoint behavior in `backend/SmartSocietynet48.Api/Controllers/SocietyController.cs`
- [X] T026 [US1] Switch .NET 10 login to normalized username, expose mandatory password replacement, and suppress session tokens until replacement succeeds in `backend/SmartSociety.Api/Auth/AuthEndpoints.cs`
- [X] T027 [P] [US1] Switch net48 login to normalized username, expose mandatory password replacement, and suppress session tokens until replacement succeeds in `backend/SmartSocietynet48.Api/Controllers/AuthController.cs`
- [X] T028 [US1] Update React registration state and request/response parsing for prefix and administrator credential in `front-end/src/features/societies/SocietySetupPage.tsx`
- [X] T029 [P] [US1] Replace email sign-in labels and state with username behavior in `front-end/src/auth/SignInPage.tsx`
- [X] T030 [US1] Parse forced-password-change login responses and retain the username for the credential-change screen in `front-end/src/auth/SessionProvider.tsx`

**Checkpoint**: US1 is usable in either API and the frontend; this is the recommended MVP.

---

## Phase 4: User Story 2 - Manage a Single Primary Resident Account for a Unit (Priority: P1)

**Goal**: Assign one current primary resident account per unit and preserve the complete replacement history.

**Independent Test**: Assign a primary resident in both APIs, attempt a competing assignment, replace the resident, and confirm the old account loses unit access while historical assignments remain visible.

- [X] T031 [P] [US2] Add shared primary-assignment request, response, household view, and validation contracts in `backend/SmartSociety.Application/Residents/ResidentService.cs`
- [X] T032 [P] [US2] Add account/person/prefix username formatting and validation rules in `backend/SmartSociety.Application/Residents/ResidentWorkflows.cs`
- [X] T033 [US2] Implement EF household assignment creation, replacement, overlap checks, account access changes, and history in `backend/SmartSociety.Infrastructure/Residents/ResidentService.cs`
- [X] T034 [P] [US2] Implement equivalent Dapper assignment creation, replacement, locks, uniqueness handling, and history in `backend/SmartSocietynet48.Infrastructure/Residents/ResidentStore.cs`
- [X] T035 [US2] Implement primary resident and unified household endpoints for .NET 10 in `backend/SmartSociety.Api/Residents/ResidentEndpoints.cs`
- [X] T036 [P] [US2] Implement matching primary resident and household endpoints for net48 in `backend/SmartSocietynet48.Api/Controllers/ResidentController.cs`
- [X] T037 [US2] Change legacy Ownership POST behavior to delegate to the canonical assignment service in `backend/SmartSociety.Infrastructure/Residents/ResidentService.cs`
- [X] T038 [P] [US2] Change legacy Ownership and Occupancy POST SQL to delegate to or reject outside the canonical assignment service in `backend/SmartSocietynet48.Infrastructure/Residents/ResidentStore.cs`
- [X] T039 [US2] Project legacy Ownership and Occupancy GET history from canonical household assignments in `backend/SmartSociety.Api/Residents/ResidentEndpoints.cs`
- [X] T040 [P] [US2] Project matching legacy history responses in `backend/SmartSocietynet48.Api/Controllers/ResidentController.cs`
- [X] T041 [P] [US2] Replace the resident onboarding and assignment UI with one Account/Person/Household flow in `front-end/src/features/residents/ResidentsPage.tsx`
- [X] T042 [US2] Add assignment history, reason, effective dates, and one-active-account messaging to `front-end/src/features/residents/ResidentHistoryPage.tsx`
- [X] T043 [US2] Update owned-unit authorization queries to use canonical active assignments in `backend/SmartSociety.Infrastructure/Security/ResidentResourcePolicy.cs` and `backend/SmartSocietynet48.Infrastructure/Security/`

**Checkpoint**: US2 is independently functional and the legacy routes cannot bypass assignment uniqueness.

---

## Phase 5: User Story 3 - Represent Special Unit Statuses and Bill the Correct Party (Priority: P1)

**Goal**: Support unsold and society-owned units and snapshot the correct bill recipient without mutating historical invoices.

**Independent Test**: Generate invoices for occupied, unsold, society-owned, and vacant units in both APIs; verify recipient names and verify changing a unit later does not alter an old invoice.

- [X] T044 [US3] Extend shared charge applicability and recipient-resolution workflows for all unit states in `backend/SmartSociety.Application/Billing/BillingWorkflows.cs`
- [X] T045 [P] [US3] Add unit-status validation and transaction contract in `backend/SmartSociety.Application/Societies/SocietyService.cs`
- [X] T046 [US3] Implement EF unit-status changes and active-assignment/status consistency in `backend/SmartSociety.Infrastructure/Societies/SocietyService.cs`
- [X] T047 [P] [US3] Implement equivalent net48 unit-status changes and consistency checks in `backend/SmartSocietynet48.Infrastructure/Societies/SocietyStore.cs`
- [X] T048 [US3] Implement recipient snapshot generation and read behavior for .NET 10 invoices in `backend/SmartSociety.Infrastructure/Billing/InvoiceService.cs`
- [X] T049 [P] [US3] Implement equivalent recipient snapshot SQL and read behavior for net48 invoices in `backend/SmartSocietynet48.Infrastructure/Billing/BillingStore.cs`
- [X] T050 [US3] Update .NET 10 billing summaries, PDFs, and notifications to use the stored recipient fields in `backend/SmartSociety.Infrastructure/Billing/InvoiceService.cs` and `backend/SmartSociety.Infrastructure/Notifications/NotificationServices.cs`
- [X] T051 [P] [US3] Update net48 billing PDFs and notifications to use the stored recipient fields in `backend/SmartSocietynet48.Infrastructure/Billing/BillingStore.cs` and `backend/SmartSocietynet48.Infrastructure/Notifications/FinancialNotifications.cs`
- [X] T052 [US3] Add the .NET 10 unit-status endpoint and recipient response fields in `backend/SmartSociety.Api/Societies/SocietyEndpoints.cs` and `backend/SmartSociety.Api/Billing/InvoiceEndpoints.cs`
- [X] T053 [P] [US3] Add matching net48 unit-status and billing response behavior in `backend/SmartSocietynet48.Api/Controllers/SocietyController.cs` and `backend/SmartSocietynet48.Api/Controllers/BillingController.cs`
- [X] T054 [P] [US3] Add unit-state controls and recipient display to `front-end/src/features/societies/SocietySetupPage.tsx` and `front-end/src/features/billing/InvoicesPage.tsx`

**Checkpoint**: US3 creates financially stable bills for all supported unit states in both hosts.

---

## Phase 6: User Story 4 - Add and Approve Household Residents (Priority: P2)

**Goal**: Maintain household members without accounts and require committee approval for tenant primary assignments, including bulk submissions.

**Independent Test**: Add a family member as primary resident, submit single and bulk tenant requests, approve with CommitteeMember authority, reject with reason, and confirm no approval overlap or account is created prematurely.

- [X] T055 [US4] Add household-member and approval request contracts to `backend/SmartSociety.Application/Residents/ResidentService.cs`
- [X] T056 [P] [US4] Implement household-member state, tenant approval state machine, and bulk item validation in `backend/SmartSociety.Application/Residents/ResidentWorkflows.cs`
- [X] T057 [US4] Implement EF household-member create/update/remove operations without account creation in `backend/SmartSociety.Infrastructure/Residents/ResidentService.cs`
- [X] T058 [P] [US4] Implement equivalent net48 household-member SQL operations in `backend/SmartSocietynet48.Infrastructure/Residents/ResidentStore.cs`
- [X] T059 [US4] Implement EF tenant request submission, bulk submission, decision, and approved assignment activation in `backend/SmartSociety.Infrastructure/Residents/TenantApprovalService.cs`
- [X] T060 [P] [US4] Implement equivalent net48 tenant request and decision transactions in `backend/SmartSocietynet48.Infrastructure/Residents/TenantApprovalStore.cs`
- [X] T061 [US4] Implement committee-only tenant approval authorization in `backend/SmartSociety.Infrastructure/Security/ResidentResourcePolicy.cs`
- [X] T062 [P] [US4] Implement equivalent committee-only authorization in `backend/SmartSocietynet48.Infrastructure/Security/ResidentResourcePolicy.cs`
- [X] T063 [US4] Add household-member and tenant request endpoints to the .NET 10 API in `backend/SmartSociety.Api/Residents/ResidentEndpoints.cs`
- [X] T064 [P] [US4] Add equivalent household-member and tenant request endpoints to net48 in `backend/SmartSocietynet48.Api/Controllers/ResidentController.cs`
- [X] T065 [P] [US4] Add household member list, add, update, and remove UX to `front-end/src/features/residents/HouseholdPage.tsx`
- [X] T066 [P] [US4] Add single and bulk tenant submission UX for owners and authorized society roles in `front-end/src/features/residents/TenantOnboardingPage.tsx`
- [X] T067 [US4] Add pending, approve, reject, and reason UX for managing committee members in `front-end/src/features/residents/TenantApprovalsPage.tsx`
- [X] T068 [US4] Register new household and approval destinations for authorized audiences in `front-end/src/App.tsx` and `front-end/src/components/app-shell/navigation.ts`

**Checkpoint**: Family membership and tenant approval work without granting unauthorized accounts or overlapping assignments.

---

## Phase 7: User Story 5 - Separate Administration and User Management (Priority: P2)

**Goal**: Society administrators can distinguish society operations from account and household management.

**Independent Test**: Verify SocietyAdministrator sees distinct Administration and User Management groups, resident-only users do not see them, and each group exposes only permitted actions.

- [X] T069 [P] [US5] Introduce `User Management` as a distinct navigation group in `front-end/src/components/app-shell/navigation.ts`
- [X] T070 [US5] Move accounts, memberships, username, permissions, household, and assignment destinations to User Management in `front-end/src/components/app-shell/navigation.ts`
- [X] T071 [P] [US5] Keep profile, buildings, wings, floors, units, documents, finance, and reports under Administration or their functional groups in `front-end/src/components/app-shell/navigation.ts`
- [X] T072 [P] [US5] Rename resident-facing labels from “Resident register” and “Ownership and occupancy” to Person profiles and Household assignments in `front-end/src/features/residents/ResidentsPage.tsx` and `front-end/src/features/residents/ResidentHistoryPage.tsx`
- [X] T073 [US5] Verify backend permission groups expose only account-management resources for User Management in `backend/SmartSociety.Application/Societies/SocietyWorkflows.cs`
- [X] T074 [P] [US5] Apply equivalent permission defaults to net48 account-management routes in `backend/SmartSocietynet48.Infrastructure/Societies/SocietyStore.cs`
- [X] T075 [US5] Add no-route/no-menu handling for unauthorized resident access in `front-end/src/components/app-shell/AppShell.tsx` and `front-end/src/App.tsx`
- [X] T076 [US5] Update UI copy and destination mapping for the simplified terminology in `front-end/src/features/societies/SocietySetupPage.tsx`

**Checkpoint**: US5 is independently usable and role-appropriate in the React navigation.

---

## Phase 8: User Story 6 - Change and Reset Passwords (Priority: P2)

**Goal**: Any user can change their own password and a platform administrator can safely reset any account.

**Independent Test**: Change a password, reset it as PlatformAdministrator, confirm the old password and sessions are invalid, and confirm the reset account must replace the temporary password before normal access.

- [X] T077 [P] [US6] Add self-service change and platform reset command/result contracts in `backend/SmartSociety.Application/Identity/IdentityPorts.cs`
- [X] T078 [US6] Implement EF password change, reset, temporary generation, security-stamp update, and session revocation in `backend/SmartSociety.Infrastructure/Identity/AccountCredentialStore.cs`
- [X] T079 [P] [US6] Implement equivalent net48 password SQL, generation, stamp update, and session revocation in `backend/SmartSocietynet48.Infrastructure/Identity/IdentityStore.cs`
- [X] T080 [US6] Add password change and platform reset endpoints with rate and role enforcement to the .NET 10 API in `backend/SmartSociety.Api/Auth/AuthEndpoints.cs`
- [X] T081 [P] [US6] Add matching password change and platform reset endpoints and enforcement to net48 in `backend/SmartSocietynet48.Api/Controllers/AuthController.cs`
- [X] T082 [US6] Keep inactive accounts inaccessible after password reset in `backend/SmartSociety.Application/Identity/AccountWorkflows.cs`, `backend/SmartSociety.Infrastructure/Identity/AccountCredentialStore.cs`, and `backend/SmartSocietynet48.Infrastructure/Identity/IdentityStore.cs`
- [X] T083 [P] [US6] Add mandatory and voluntary password-change UX in `front-end/src/auth/PasswordChangePage.tsx` and `front-end/src/auth/SessionProvider.tsx`
- [X] T084 [P] [US6] Add platform account reset UX that displays the temporary credential once and clears it after use in `front-end/src/features/platform/AccountManagementPage.tsx`
- [X] T085 [US6] Audit password change/reset metadata without credential values in `backend/SmartSociety.Infrastructure/Auditing/AuditWriter.cs` and `backend/SmartSocietynet48.Infrastructure/Auditing/DatabaseAuditWriter.cs`

**Checkpoint**: Password lifecycle behavior is equivalent and secure in both APIs.

---

## Phase 9: Polish & Cross-Cutting Concerns

**Purpose**: Complete cross-story integration, compatibility, documentation, builds, and operational validation.

- [X] T086 Update reporting recipient and owner/tenant scope reads to consume canonical assignments and recipient snapshots in `backend/SmartSociety.Infrastructure/Reports/ReportService.cs` and `backend/SmartSocietynet48.Infrastructure/Reports/ReportStore.cs`
- [X] T087 [P] Update payment receipts and financial notifications to use invoice recipient snapshots in `backend/SmartSociety.Infrastructure/Payments/PaymentService.cs`, `backend/SmartSociety.Infrastructure/Notifications/NotificationServices.cs`, and `backend/SmartSocietynet48.Infrastructure/Notifications/FinancialNotifications.cs`
- [X] T088 [P] Remove the primary workflow dependence on separate resident, ownership, and occupancy creation controls in `front-end/src/features/societies/SocietySetupPage.tsx` and `front-end/src/features/residents/ResidentsPage.tsx`
- [X] T089 Update operator and migration documentation for society prefixes, generated credentials, compatibility routes, and reconciliation in `backend/README.md` and `specs/009-simplify-society-users/quickstart.md`
- [X] T090 [P] Review all new user-facing errors for privacy-safe messages in `backend/SmartSociety.Api/Middleware/ApiErrors.cs` and `backend/SmartSocietynet48.Api/Filters/SafeExceptionFilter.cs`
- [ ] T091 Build the .NET 10, net48, and React projects using the commands recorded in `specs/009-simplify-society-users/quickstart.md`
- [ ] T092 Run and record the manual dual-host scenarios in `specs/009-simplify-society-users/quickstart.md` without creating automated test cases
- [ ] T093 Reconcile or explicitly block every ambiguous legacy unit before enabling new assignments, recording outcomes in `specs/009-simplify-society-users/quickstart.md`

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies.
- **Foundational (Phase 2)**: Depends on Setup and blocks all user stories.
- **US1–US6 (Phases 3–8)**: Depend on Foundational completion.
- **Polish (Phase 9)**: Depends on all selected stories.

### User Story Dependencies

- **US1 (P1)**: Starts after Foundational; no other story dependency; recommended MVP.
- **US2 (P1)**: Starts after Foundational; uses US1 account/username infrastructure when delivered in integration.
- **US3 (P1)**: Starts after Foundational; requires the canonical assignment read from US2 for occupied-unit recipient resolution.
- **US4 (P2)**: Depends on US2 household/assignment services.
- **US5 (P2)**: May proceed after Foundational but should integrate only after destination routes from US1, US2, and US4 exist.
- **US6 (P2)**: Starts after Foundational; password flows are also exercised by US1 initial administrator onboarding.

### Within Each Story

1. Shared contracts and validation.
2. .NET 10 and net48 persistence in parallel.
3. .NET 10 and net48 endpoints in parallel.
4. React integration.
5. Independent operational validation from the story checkpoint.

### Parallel Opportunities

- EF and net48 persistence tasks are parallel when the shared migration/ports are complete.
- .NET 10 and net48 endpoints are parallel because they use different files and the same contract.
- React UI tasks are parallel with API endpoint tasks after contracts are stable.
- US1, US2, and the schema-independent parts of US6 can progress concurrently after foundation.
- US3 can begin unit-status and schema work while US2 completes assignment persistence.
- US4 tenant approval persistence can split between EF and net48 adapters.
- US5 navigation work can proceed while the new routes are finalized.

---

## Parallel Example: User Story 2

```text
Task T033: Implement EF household assignment persistence
Task T034: Implement net48 Dapper assignment persistence
Task T041: Build the unified React resident onboarding screen
Task T043: Update .NET 10 and net48 unit authorization reads
```

## Parallel Example: User Story 4

```text
Task T059: Implement EF tenant approval transactions
Task T060: Implement net48 tenant approval transactions
Task T065: Build household member UI
Task T066: Build tenant submission UI
Task T067: Build committee approval UI
```

---

## Implementation Strategy

### MVP First (US1)

1. Complete Setup and Foundational phases.
2. Complete US1 on both API hosts and React.
3. Validate atomic society creation, username login, unique prefix handling, and mandatory password replacement.
4. Stop and review the shared identity/account design before expanding household behavior.

### Incremental Delivery

1. Deliver US1: automatic society administrator.
2. Deliver US2: unified primary resident assignment.
3. Deliver US3: special unit states and immutable bill recipient.
4. Deliver US4: family members and approved tenant onboarding.
5. Deliver US5: separate Administration and User Management navigation.
6. Deliver US6: self-service change and platform reset.
7. Complete compatibility, report, notification, build, and manual validation tasks.

### Parallel Team Strategy

With multiple implementers after Foundation:

1. Identity/API team: US1 and US6.
2. Household API team: US2 and US4.
3. Billing API team: US3 and cross-cutting reports/notifications.
4. Frontend team: US1–US6 UI integration.
5. Each API adapter remains independently buildable while the HTTP contract stays synchronized.

---

## Notes

- Every new history-bearing record must preserve actor, timestamp, and prior state.
- Both APIs must reject cross-society operations before reading or mutating protected records.
- Temporary passwords and password hashes must never appear in logs, audit events, or ordinary history views.
- Ownership and Occupancy remain compatibility projections only; they are not separate business workflows.
- No automated tests are added in this phase because the constitution explicitly defers them.
- T091 remains open until the classic net48 Web API can be built in a Visual Studio
  Developer PowerShell with ASP.NET 4.8 references.
- T092 and T093 remain open until a deployable SQL Server/legacy-data environment is
  available for the documented manual checks.
