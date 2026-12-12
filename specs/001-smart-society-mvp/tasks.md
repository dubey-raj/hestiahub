---
description: "Step-by-step implementation tasks for Smart Society first release"
---

# Tasks: Smart Society First Release

**Input**: [spec.md](./spec.md), [plan.md](./plan.md), [research.md](./research.md),
[data-model.md](./data-model.md), and [API contract](./contracts/api.md).

**Progress**: Mark a task complete only after its work and applicable checks are complete.
Approval tasks require an explicit owner decision; do not infer approval.

**Approval boundary**: The owner approved the first-release scope and proposed success targets
on 2026-12-06. Policy-dependent implementation requires the relevant decisions below. Do not
treat this task list as authorization to bypass those gates.

**Test cases**: Test cases and unit tests are deferred under the constitution. Independent
completion criteria below describe outcomes, not test cases.

## Format: `[ID] [P?] [Story] Description`

- `[P]` identifies tasks that can proceed in parallel once their stated prerequisites are met.
- `[US1]` through `[US7]` map to the numbered stories in the specification.
- Paths are repository-relative. Proposed source paths are created during implementation.
- Field references identify the canonical constraints in [data-model.md](./data-model.md).

## Phase 1: Setup

**Purpose**: Establish the frontend and backend project foundations.

- [x] T001 Initialize React, TypeScript, Vite, Material UI, and build configuration in `front-end\package.json`, `front-end\tsconfig.json`, and `front-end\vite.config.ts`.
- [x] T002 Create the responsive frontend foundation and working theme toggle in `front-end\src\App.tsx` and `front-end\src\styles.css`; document local commands in `front-end\README.md`.
- [X] T003 After broader specification approval, create the .NET 10 solution and API, Application, Domain, and Infrastructure projects under `backend\SmartSociety.sln` and `backend\SmartSociety.Api\SmartSociety.Api.csproj`.

## Phase 2: Foundational Prerequisites

**Purpose**: Record owner decisions and establish shared infrastructure before dependent stories.

- [X] T004 Record owner approval of the remaining specification scope and success targets in `specs\001-smart-society-mvp\spec.md`.
- [X] T005 Record the owner-approved society role matrix, delegation, and directory privacy rules in `specs\001-smart-society-mvp\contracts\api.md`.
- [X] T006 Record owner-approved retention and deletion rules for each record type, following an India legal review, in `specs\001-smart-society-mvp\data-model.md`.
- [X] T007 Record approved charge formulas, currency, precision, rounding, interest, occupancy, allocation tie-breaking, advances, and correction rules in `specs\001-smart-society-mvp\data-model.md`.
- [X] T008 Record approved attachment types, limits, malware-scanning policy, and private storage provider in `specs\001-smart-society-mvp\data-model.md` and `specs\001-smart-society-mvp\research.md`.
- [X] T009 Record approved email provider or an explicit decision to defer email delivery in `specs\001-smart-society-mvp\research.md`.
- [X] T010 Record owner-approved availability, scale, and response-time targets in `specs\001-smart-society-mvp\plan.md`.
- [X] T011 Configure PostgreSQL, EF Core, migrations, and secret-free environment configuration in `backend\SmartSociety.Infrastructure\Persistence\SocietyDbContext.cs` and `backend\SmartSociety.Api\appsettings.json` after T003, T004, and T006.
- [X] T012 Implement authenticated identity, secure refresh, sign-out, antiforgery, and origin restrictions in `backend\SmartSociety.Api\Auth\AuthEndpoints.cs` after T003, T004, and T005.
- [X] T013 Implement the tenant membership, role permission, deny-by-default resource-authorization foundation, and society-profile platform restrictions in `backend\SmartSociety.Application\Security\SocietyAuthorization.cs` after T005 and T011; apply [data-model.md](./data-model.md) `SocietyMembership.society_id`, `SocietyMembership.user_id`, `SocietyMembership.status`, `SocietyRoleAssignment.membership_id`, `SocietyRoleAssignment.effective dates`, `RolePermission.society_id`, `RolePermission.role`, `RolePermission.resource`, and `RolePermission.action`. Feature-specific policies and delegation are required before the relevant feature is exposed.
- [X] T014 Implement structured errors and the privacy-safe access-audit foundation for existing endpoints in `backend\SmartSociety.Api\Middleware\ApiErrors.cs` and `backend\SmartSociety.Infrastructure\Auditing\AuditWriter.cs` after T011; apply [data-model.md](./data-model.md) `AuditEvent.outcome`. Integrate audit with each future operation before exposing it.
- [X] T016 Add frontend session handling, society selection, and explicit error states in `front-end\src\auth\SessionProvider.tsx` after T012 and T013. The owner removed permission-aware navigation on 2026-12-06, then approved signed-claim role-based screen visibility on 2026-12-09; backend authorization remains mandatory.
- [X] T017 Implement society-, actor-, and operation-scoped idempotency with atomic financial writes in `backend\SmartSociety.Infrastructure\Finance\FinancialTransaction.cs` after T011 and T013; apply [data-model.md](./data-model.md) `Submission.society_id`, `Submission.actor_id`, `Submission.operation`, `Submission.submission identifier`, and `Submission.request fingerprint`.

**Checkpoint**: T004-T006 and T011-T014 and T016 gate all stories. T007 and T017 additionally
gate financial stories; T008 and T015 gate attachment workflows. T009 gates email only.
T010 gates deployment, not local implementation.

**Owner-approved sequencing update**: Phase 2 covers the shared authorization and audit
foundations and existing endpoints. Record-specific authorization, delegation enforcement,
and auditing move with the corresponding feature; T015 moves to the document workflow.
Implement and verify those controls before exposing each feature. Financial idempotency remains
a Phase 2 prerequisite. This sequencing does not approve access to unimplemented records.
Every protected feature endpoint must implement and verify its own record-specific authorization
and audit, including changes and denied access, before exposure.

**T012 status**: Complete. Initial platform administrator provisioning is
manual by owner decision. The Identity migration is applied to `smart_society_local`; manual
authentication lifecycle checks passed against an isolated PostgreSQL development database.
The first-administrator command was verified in a disposable database. The owner intentionally
retained local `trust` authentication for development, so local databases must contain only
synthetic, non-sensitive data; deployment still requires secure database authentication.
The protected session endpoint has been verified, including access-token revocation on sign-out.
Locked accounts are rejected even when they have an existing access token. The authentication
check was also confirmed by the owner. Production opt-in safeguards are implemented; on
2026-12-06 the owner confirmed that production PostgreSQL authentication, direct HTTPS,
protected persistent keys, and the production authentication lifecycle were verified.
This confirmation does not imply the remaining application features are ready for deployment.

**T013 status**: Foundation complete under the owner-approved sequencing update. Society, membership, dated role-assignment, and role-permission
tables are implemented and migrated locally. Society selection lists active memberships, and a
deny-by-default authorization core evaluates active memberships, effective role dates, and
configured grants. Society-profile read and update are implemented with a concrete society
administrator policy and a separate platform administrator check. Other record-level policies,
delegation rules, and remaining society-management access enforcement are deferred to their
features and are mandatory before exposure. The owner deferred initial society-administrator assignment.

**T014 status**: Foundation complete under the owner-approved sequencing update. Structured error responses, metadata-only application logging,
and audit storage are implemented. Current authentication and society-selection handler outcomes
and bearer challenges are recorded. Rejections before handler execution on endpoints with audit
metadata are also recorded after rate limiting; development and production-mode malformed-input
checks passed, as did concurrent refresh and logout audit checks. Audit persistence failures
before a response starts return an error. Rate-limited requests are logged without database
writes. Society-profile reads and updates have access audit integration. Requests rejected
upstream or before routing can bypass this audit. Financial and future resource operations
require audit integration before exposure.

**T016 status**: Complete. The HTTPS frontend supports sign-in, in-memory access credentials, refresh, sign-out,
active-membership selection, pagination, explicit error states, and signed-claim role-aware
screen/action visibility. Server authorization remains mandatory. Record routes are implemented
for the current MVP scope.

**T017 status**: Shared transaction foundation complete. The additive migration is applied to
the local development database. Isolated checks verified concurrent submissions, authorized
replay, fingerprint conflicts, denial, and rollback when audit fails. Financial feature tasks
must integrate this foundation, enforce record authorization, and serialize conflicting
operations on a flat before exposing financial commands.

**Independent frontend step**: This presentation can be built while PostgreSQL is unavailable;
it does not satisfy the session handling or authorization requirements of T016.

- [X] T057 Create the responsive sign-in presentation with unavailable-state messaging in `front-end\src\auth\SignInPage.tsx` and navigation in `front-end\src\App.tsx` after T002; keep credential submission disabled until authentication is integrated and verified.
- [X] T058 Add a manual first-administrator identity bootstrap in `backend\SmartSociety.Api\Auth\InitialPlatformAdminProvisioner.cs`, with password hashing, atomic role assignment, and repeat-provisioning safeguards.
- [X] T059 Add and verify an authenticated session-status endpoint in `backend\SmartSociety.Api\Auth\AuthEndpoints.cs`, including denial of revoked access tokens.
- [X] T060 Enforce account lockout and sign-in eligibility for existing access tokens in `backend\SmartSociety.Api\Program.cs` and document the manual authentication check in `backend\README.md`.
- [X] T061 Add the society and access data foundation in `backend\SmartSociety.Domain\Societies\SocietyMembership.cs` and `backend\SmartSociety.Infrastructure\Persistence\SocietyDbContext.cs`, with society/user references, dated role assignments, and unique permission grants.
- [X] T062 Add authenticated active-membership society selection in `backend\SmartSociety.Infrastructure\Security\SocietyAccessReader.cs` and `backend\SmartSociety.Api\Program.cs`, with pagination and cross-user isolation.
- [X] T063 Add the deny-by-default role-grant and resource-policy authorization core in `backend\SmartSociety.Application\Security\SocietyAuthorization.cs`, including approved membership statuses and India-local inclusive effective dates.
- [X] T064 Add metadata-only runtime logging in `backend\SmartSociety.Api\Logging\PrivacySafeLoggerProvider.cs` and verify database failures do not expose connection details or exception messages.
- [X] T065 Audit authentication and society-selection handler outcomes and bearer challenges in `backend\SmartSociety.Api\Auth\AccessAudit.cs`, including atomic refresh and logout audit writes and fail-closed persistence errors.
- [X] T066 Integrate frontend sign-in, session refresh, sign-out, and paginated active-society selection in `front-end\src\auth\SessionProvider.tsx` and `front-end\src\auth\SocietySelection.tsx`; leave record routes unavailable pending server authorization.

## Phase 3: User Story 1 - Set Up a Society and Access (Priority: P1)

**Goal**: Register societies, manage premises, and assign access.

**Independent completion criteria**: Authorized users can establish a society and its premises;
society-scoped access and platform administrator restrictions are enforced.

- [X] T018 [P] [US1] Model societies and premises in `backend\SmartSociety.Domain\Societies\Society.cs` after the foundational checkpoint; apply [data-model.md](./data-model.md) `Society.id`, `Building.society_id`, `Building.parent`, `Wing.society_id`, `Wing.parent`, `Floor.society_id`, `Floor.parent`, `Flat.society_id`, `Flat.location`, `Flat.identifier`, and `Flat.area`.
- [X] T019 [P] [US1] Model membership, role assignment, and permission grants in `backend\SmartSociety.Domain\Societies\SocietyMembership.cs` after the foundational checkpoint; apply [data-model.md](./data-model.md) `SocietyMembership.status`, `SocietyRoleAssignment.effective dates`, and `RolePermission.action`.
- [X] T020 [US1] Implement society registration, premises changes, role grants, approved delegation restrictions, and tenant-scoped persistence in `backend\SmartSociety.Application\Societies\SocietyService.cs` after T018-T019.
- [X] T021 [US1] Implement and verify record-specific authorization, delegation enforcement, and access audit before exposing the society, premises, membership, and permission endpoints from `specs\001-smart-society-mvp\contracts\api.md` in `backend\SmartSociety.Api\Societies\SocietyEndpoints.cs` after T020.
- [X] T022 [US1] Create society setup, premises, and role-management screens in `front-end\src\features\societies\SocietySetupPage.tsx`, integrated through authenticated API calls, including validation, loading, empty, and explicit unavailable/error states.
- [X] T067 [US1] Add the approved atomic new-Identity-user and society-role workflow through `POST /api/v1/societies/{societyId}/users`, with typed service contracts, SocietyAdministrator authorization, Identity validation, rollback, audit, and directly related backend API documentation.

**Phase 3 status**: Complete. Premises and access models are migrated to `smart_society_local`.
Platform administrators can register societies but receive no society record access from that
role. Society administrators require active membership, effective dates, exact grants, and
registered policies. Premises parent references are database-constrained to the same society.
Membership assignment rejects self-role changes. Permission replacement rejects grants the actor
does not hold and expansion of a role the actor holds. Society, premises, membership, permission,
read, change, and denial outcomes are audited. The platform administrator can list registered
societies and create the first society administrator through an atomic, audited operation that
seeds the approved Phase 3 grants.

## Phase 4: User Story 2 - Maintain Resident and Flat Records (Priority: P1)

**Goal**: Maintain society-scoped resident, ownership, and occupancy records with privacy.

**Independent completion criteria**: Authorized users can maintain multiple owners and
occupants per flat, preserve history, and restrict directory and document access.

- [X] T015 [US2] Implement private upload without malware scanning, authorized download, and retention enforcement in `backend\SmartSociety.Infrastructure\Documents\DocumentStore.cs` after T006, T008, T011, and T013; apply [data-model.md](./data-model.md) `Document.media type` and `Document.size`. Document operations require verified access policy and audit.
- [X] T023 [P] [US2] Model residents, family contacts, ownership, and occupancy in `backend\SmartSociety.Domain\Residents\Resident.cs` after T018; apply [data-model.md](./data-model.md) `Ownership.flat_id`, `Ownership.resident_id`, `Ownership.effective start and end`, `Occupancy.flat_id`, `Occupancy.resident_id`, and `Occupancy.move-in and move-out dates`.
- [X] T024 [P] [US2] Model deny-by-default directory visibility in `backend\SmartSociety.Domain\Residents\DirectoryVisibility.cs` after T005; apply [data-model.md](./data-model.md) `DirectoryVisibility.permitted fields and audience`.
- [X] T025 [US2] Implement resident, contact, dated relationship history, and privacy operations in `backend\SmartSociety.Application\Residents\ResidentService.cs` after T023-T024 and T006.
- [X] T026 [US2] Expose authorized resident, ownership, occupancy, and attachment endpoints in `backend\SmartSociety.Api\Residents\ResidentEndpoints.cs` after T025 and T015.
- [X] T027 [US2] Add resident directory, flat associations, history, contacts, and document screens in `front-end\src\features\residents\ResidentsPage.tsx` after T022 and T026.

**Phase 4 status**: Complete. Resident, contact, ownership, occupancy, directory-visibility,
and private-document models are migrated to `smart_society_local`. Resident reads enforce
role and self-record visibility; emergency contacts and documents are excluded from directory
rules. Dated history is preserved and overlapping periods are rejected. PDF, JPEG, PNG, DOCX,
and XLSX uploads are limited to 5 MB, checked against server-side signatures, stored under
society-specific generated names outside the application, and authorized on download. No
malware scanning is claimed. Access and mutations are audited.

## Phase 5: User Story 3 - Issue Maintenance Bills (Priority: P1)

**Goal**: Configure approved charges and issue accurate flat-level invoices.

**Independent completion criteria**: A treasurer can issue individual and bulk invoices from
approved rules without duplicates, and permitted residents can view invoice PDFs.

- [X] T028 [P] [US3] Model charging rules, billing cycles, invoices, and line snapshots in `backend\SmartSociety.Domain\Billing\Invoice.cs` after T007 and T018; apply [data-model.md](./data-model.md) `ChargeRule.effective period`, `BillingCycle.start/end dates`, `Invoice.society_id`, `Invoice.flat_id`, `Invoice.cycle_id`, `Invoice.status`, `InvoiceLine.rule/version`, and `InvoiceLine.amount`.
- [X] T029 [US3] Implement approved calculations, rounding, cycle uniqueness, issuance, bulk outcomes, per-flat concurrency control, and T017 transaction integration in `backend\SmartSociety.Application\Billing\InvoiceService.cs` after T028 and T017.
- [X] T030 [US3] Expose authorized charge-rule, cycle, invoice, and invoice PDF endpoints in `backend\SmartSociety.Api\Billing\InvoiceEndpoints.cs` after T029; obtain approval for any PDF dependency.
- [X] T031 [US3] Add charge setup, invoice generation, status, and invoice download screens in `front-end\src\features\billing\InvoicesPage.tsx` after T030.
- [X] T032 [US3] Integrate bill notifications with the shared notification service in `backend\SmartSociety.Application\Billing\InvoiceNotifications.cs` after T029 and T050.

### Runtime penalty extension for billing

**Goal**: Show the authorized current penalty without persisting a projected penalty value.

**Independent completion criteria**: A treasurer and an authorized linked flat owner see the
same runtime penalty for an invoice, using `monthly amount × completed missed months`, while
the database contains no projected penalty invoice line.

- [X] T068 [P] [US3] Model effective-dated penalty policy history in `backend\SmartSociety.Domain\Billing\PenaltyPolicy.cs`; apply [data-model.md](./data-model.md) `PenaltyPolicy.society_id`, `PenaltyPolicy.fixed monthly amount`, `PenaltyPolicy.tax configuration`, and `PenaltyPolicy.effective dates`.
- [X] T069 [P] [US3] Model runtime penalty projection records in `backend\SmartSociety.Application\Billing\PenaltyProjection.cs`, containing missed-month count, accrued amount, settled amount, current due amount, tax, and calculation date without adding a persisted invoice line.
- [X] T070 [US3] Implement India-local late-month boundary calculation and effective policy lookup in `backend\SmartSociety.Infrastructure\Billing\PenaltyCalculator.cs` after T068-T069; count a partial late month once the due date passes, use `missed months × fixed monthly amount`, and never use an escalating triangular formula.
- [X] T071 [US3] Extend invoice list, detail, and PDF projection in `backend\SmartSociety.Infrastructure\Billing\InvoiceService.cs` after T070 so authorized society staff and linked flat owners receive runtime penalty, invoice original balance, penalty due, and calculated-at fields without storing the projection.
- [X] T072 [US3] Expose authorized penalty-policy GET/PUT and runtime penalty invoice fields in `backend\SmartSociety.Api\Billing\InvoiceEndpoints.cs` after T068 and T071, following [contracts/api.md](./contracts/api.md) `/penalty-policy` and invoice projection contracts.
- [X] T073 [US3] Add penalty policy, runtime penalty, missed-month count, calculation date, and total payable displays to `front-end\src\features\billing\InvoicesPage.tsx` after T072, including loading, validation, empty, and explicit authorization states.

## Phase 6: User Story 4 - Record Payments and Review Dues (Priority: P1)

**Goal**: Record manual collections and maintain accurate balances and receipts.

**Independent completion criteria**: Authorized users can record partial and advance payments;
balances, oldest-due allocations, receipts, and correction history remain consistent.

- [X] T033 [P] [US4] Model payments, allocations, advances, and financial adjustments in `backend\SmartSociety.Domain\Payments\Payment.cs` after T007 and T028; apply [data-model.md](./data-model.md) `Payment.exact amount`, `PaymentAllocation.payment_id`, `PaymentAllocation.invoice_id`, `PaymentAllocation.amount`, `AdvanceMovement.amount`, and `FinancialAdjustment.reason`.
- [X] T034 [US4] Implement payment recording, approved tie-breaking, advance treatment, reconciliation, append-only correction, per-flat concurrency control, and T017 transaction integration in `backend\SmartSociety.Application\Payments\PaymentService.cs` after T033 and T017.
- [X] T035 [US4] Expose authorized payment, receipt PDF, and financial-adjustment endpoints in `backend\SmartSociety.Api\Payments\PaymentEndpoints.cs` after T034.
- [X] T036 [US4] Add payment entry, balances, history, and receipt screens in `front-end\src\features\payments\PaymentsPage.tsx` after T035.
- [X] T037 [US4] Integrate payment confirmation notifications in `backend\SmartSociety.Application\Payments\PaymentNotifications.cs` after T034 and T050.

### Runtime penalty extension for payments

**Goal**: Settle current runtime penalty correctly and preserve correction history.

**Independent completion criteria**: A payment dated after a due date settles runtime penalty
before original charges, and cancelling or replacing the payment reverses its penalty
settlement atomically and recalculates current penalty without retaining a projected invoice line.

- [X] T074 [US4] Model actual penalty settlement facts in `backend\SmartSociety.Domain\Payments\PenaltySettlement.cs` after T068; apply [data-model.md](./data-model.md) `PenaltySettlement.society_id`, `PenaltySettlement.invoice_id`, `PenaltySettlement.payment_id`, `PenaltySettlement.settlement date`, `PenaltySettlement.amount`, and `PenaltySettlement.tax amount`.
- [X] T075 [US4] Add penalty policy and settlement persistence, society-safe relationships, effective-date overlap controls, and migration in `backend\SmartSociety.Infrastructure\Persistence\SocietyDbContext.cs` after T068 and T074.
- [X] T076 [US4] Integrate payment-date runtime penalty allocation before original charge allocation in `backend\SmartSociety.Infrastructure\Payments\PaymentService.cs` after T070, T074-T075, and T017; ensure payment and penalty settlement commit atomically.
- [X] T077 [US4] Extend payment cancellation and replacement in `backend\SmartSociety.Infrastructure\Payments\PaymentService.cs` after T076 so all original penalty settlements are reversed atomically before replacement recalculation uses its own payment date.
- [X] T078 [US4] Extend payment and financial-adjustment contracts and audited endpoints in `backend\SmartSociety.Api\Payments\PaymentEndpoints.cs` after T076-T077, returning `penaltySettled` and updated original, penalty, and total balances.
- [X] T079 [US4] Add penalty settlement, current penalty, original outstanding, and total payable displays to `front-end\src\features\payments\PaymentsPage.tsx` after T078, including confirmation that corrections reverse original settlement facts.

## Deferred Features: Complaints and Notices

Complaints and notices were extracted from the current MVP backlog and are not required for this
implementation phase:

- Complaints: [002-complaints/spec.md](../002-complaints/spec.md) and
  [002-complaints/tasks.md](../002-complaints/tasks.md)
- Notices: [003-notices/spec.md](../003-notices/spec.md) and
  [003-notices/tasks.md](../003-notices/tasks.md)

T038-T047 now belong only to those deferred feature task lists.

## Phase 9: User Story 7 - Review Dashboards and Reports (Priority: P2)

**Goal**: Present permitted summaries and export first-release reports.

**Independent completion criteria**: Each role sees only authorized summaries and can filter and
export its permitted reports; missing data is not fabricated.

- [X] T048 [US7] Implement authorized society, treasurer, and resident dashboard projections in `backend\SmartSociety.Application\Reports\DashboardService.cs` after T020, T025, T029, and T034. Complaint and notice dashboard content remains unavailable until the deferred features are implemented.
- [X] T049 [US7] Implement scoped collection, dues, payment, and occupancy reports with date filters, sorting, pagination, PDF and Excel export in `backend\SmartSociety.Application\Reports\ReportService.cs` after T048; obtain approval for export dependencies.
- [X] T050 [US7] Implement shared society-scoped in-app notification persistence and delivery in `backend\SmartSociety.Application\Notifications\NotificationService.cs` after T006 and T013; apply [data-model.md](./data-model.md) `Notification.recipient`, `Notification.channel`, and `Notification.delivery state`.
- [X] T051 [US7] Expose dashboard, report, export, and notification endpoints in `backend\SmartSociety.Api\Reports\ReportEndpoints.cs` after T049-T050.
- [X] T052 [US7] Add role-appropriate dashboards, filters, report exports, and in-app notification views in `front-end\src\features\reports\DashboardPage.tsx` after T051.
- [X] T053 [US7] Integrate society-specific Gmail delivery using app passwords and administrator-visible failures in `backend\SmartSociety.Infrastructure\Notifications\EmailSender.cs` after T009 and T050.

## Phase 10: Polish & Cross-Cutting Concerns

**Purpose**: Finish accessibility, operational documentation, and release readiness.

- [X] T054 Review responsive layouts, accessible forms, theme behavior, confirmations, and error states in `front-end\src\App.tsx` and `front-end\src\styles.css` after T022, T027, T031, T036, and T052. Add checks for complaints and notices later when their deferred features exist.
- [X] T055 Update the actual configuration and operational setup in `specs\001-smart-society-mvp\quickstart.md` after implementation and owner approval of runtime and provider choices.
- [X] T056 Document authorized review outcomes, deployment prerequisites, policy approvals, and outstanding risks in `specs\001-smart-society-mvp\plan.md` after T010 and completion of the intended release scope.

## Phase 11: Runtime Penalty Cross-Cutting Completion

**Purpose**: Validate the runtime penalty design across invoices, payments, reports, exports, and
documentation without storing projected penalty.

- [X] T080 Update dues reports, flat balances, dashboards, invoice PDFs, and receipt outputs in `backend\SmartSociety.Infrastructure\Reports\ReportService.cs`, `backend\SmartSociety.Infrastructure\Reports\DashboardService.cs`, `backend\SmartSociety.Infrastructure\Billing\InvoiceService.cs`, and `backend\SmartSociety.Infrastructure\Payments\PaymentService.cs` after T071 and T078 to show original outstanding, settled penalty, runtime penalty due, and total payable consistently.
- [X] T081 Update customer-facing invoice and payment screens in `front-end\src\features\billing\InvoicesPage.tsx` and `front-end\src\features\payments\PaymentsPage.tsx` after T073 and T079 so the same penalty values and calculation date appear consistently for authorized roles.
- [X] T082 Update the runtime penalty and payment-adjustment manual workflow in `docs\flat-a101-five-month-dues-demo.md` and `specs\001-smart-society-mvp\quickstart.md` after T080-T081, including January–May INR 500 expected penalty and explicit proof that no projected penalty row is persisted.

## Dependencies & Execution Order

### Phase Dependencies

1. T001-T004 are complete. Policy-dependent implementation waits for the relevant approvals
   below.
2. T005 and T006 gate the shared identity/data foundation and all story implementations.
   T008 gates document and attachment work. T007 and T017 gate billing and payments.
3. T018-T022 establish society and premises data before T023-T027. Billing needs premises;
   payment needs billing. Complaints and notices are separate deferred specifications and
   require the foundation and attachment service when implemented.
4. Dashboard/report work depends on its available in-scope record-producing stories.
   Notification service T050 is complete. T032 and T037 use it now; complaint and notice
   notification tasks moved to their deferred specifications.
5. T009 is required before email implementation. T010 is required before deployment; T054-T056
   are the final cross-cutting activities.
6. Penalty tasks T068-T082 form a separate extension over completed US3 and US4. T068-T072
   complete runtime invoice visibility; T074-T078 complete actual payment settlement and
   correction. T080-T082 run after both billing and payment penalty tasks.

### User Story Dependencies

- US1: shared foundation.
- US2: US1 premises plus private document service.
- US3: US1 premises plus approved financial rules and idempotency.
- US4: US3 invoice model and approved financial rules.
- US3 runtime penalty: T068-T073 after completed invoice implementation.
- US4 runtime penalty: T074-T079 after T070 and the existing payment/correction foundation.
- Deferred complaints/notices: their separate specs define the shared foundation, private
  document service, and notification prerequisites.
- US7: currently available US1-US4 data; complaint and notice projections become available only
  after their deferred feature specifications are implemented.

### Parallel Opportunities

After their specific prerequisites are complete, parallel work can use distinct files:

- US1: T018 and T019.
- US2: T023 and T024.
- US3 and US4 follow the financial dependency chain. Deferred complaint and notice tasks no
  longer belong to this backlog.
- US7: T050 can run alongside T048 once each task's own prerequisites are met.
- Penalty model tasks T068 and T069 can proceed in parallel in distinct files.
- T071 depends on T070; T072 depends on T071. T074-T075 can be prepared in parallel with
  T070-T071, but T076 must wait for runtime calculation, settlement model, and persistence.
- T073 and T079 affect separate frontend feature files and can proceed after their respective
  backend contracts.

`[P]` never overrides approval gates or explicit task dependencies. Shared-file changes must
be coordinated.

## Implementation Strategy

### MVP First

Complete approved prerequisites and US1 as the first functional increment. This is an initial
slice, not the entire first release: US2-US7 remain required by the approved release scope once
their decisions are approved.

### Incremental Delivery

Deliver US2, then US3 and US4. Complaints and notices are separate deferred features and are not
part of the current implementation sequence. Complete US7 using available source data, with
future complaint/notice projections deferred. Record each completed task in this document and
preserve the owner approval boundaries and deferred test-case policy throughout.

### Runtime Penalty Extension

Deliver the billing-side runtime projection first (T068-T073), then actual payment settlement
and adjustment (T074-T079), and finally reports, UI consistency, and manual documentation
(T080-T082). Stop each checkpoint if the calculation would create a persisted projected
penalty line or if adjustment does not atomically reverse the original settlement.
