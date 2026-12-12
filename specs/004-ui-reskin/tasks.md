---
description: "Task list for Smart Society UI reskin"
---

# Tasks: Smart Society UI Reskin

**Input**: [spec.md](./spec.md), [plan.md](./plan.md), [research.md](./research.md),
[data-model.md](./data-model.md), [UI contract](./contracts/ui-contract.md), and
[quickstart.md](./quickstart.md).

**Tests**: Automated tests are not included because the project constitution defers test-case
creation. Validate with builds, diagnostics, responsive review, and the manual role/workflow
comparisons in quickstart.md.

**Organization**: Tasks are grouped by user story so each story can be implemented and reviewed
independently.

## Format: `[ID] [P?] [Story] Description`

- `[P]` identifies parallelizable work in different files with no incomplete dependency.
- `[US1]` through `[US4]` map to the user stories in [spec.md](./spec.md).
- Every task includes the exact file or directory it changes.

## Phase 1: Setup

**Purpose**: Establish the screen inventory, licensing record, and baseline before presentation
changes.

- [X] T001 Inventory every current public, authentication, society, resident, billing, payment, and report screen with its roles, actions, and states in `specs/004-ui-reskin/screen-inventory.md`; resolve `data-model.md` fields `Screen.id` and `Screen.role set`.
- [X] T002 [P] Add the MIT attribution and approved-template source note required for substantial adapted components in `front-end/THIRD_PARTY_NOTICES.md`.
- [X] T003 [P] Record the pre-reskin build baseline and current bundle warning in `specs/004-ui-reskin/review.md`.
- [X] T004 [P] Verify that `front-end/ui-template/` remains outside the production import graph by recording prohibited imports and excluded demo areas in `specs/004-ui-reskin/research.md`.

---

## Phase 2: Foundational - Shared Reskin System

**Purpose**: Create reusable presentation primitives that block every user story.

**Checkpoint**: The theme, shell primitives, page framing, forms, tables, and feedback states are
available without changing feature requests or behavior.

- [X] T005 Create Smart Society light/dark palette, typography, spacing, radius, elevation, and focus tokens in `front-end/src/theme/tokens.ts`; apply `data-model.md` fields `Visual Token Set.brand scale`, `Visual Token Set.neutral scale`, `Visual Token Set.semantic scale`, `Visual Token Set.type scale`, `Visual Token Set.spacing/radius/elevation`, and `Visual Token Set.focus treatment`.
- [X] T006 Compose the existing Material UI theme from the reskin tokens in `front-end/src/theme/AppTheme.tsx` after T005, preserving existing typography and control behavior.
- [X] T007 [P] Create reusable page heading and section wrappers in `front-end/src/components/ui/PageHeader.tsx` and `front-end/src/components/ui/SectionCard.tsx`; apply `data-model.md` `Screen.title` and `Screen.responsive behavior`.
- [X] T008 [P] Create reusable loading, empty, denied, error, warning, success, and partial-state presentation in `front-end/src/components/ui/PageState.tsx`; apply `data-model.md` `Screen.data states` and the `Interaction State` values.
- [X] T009 [P] Create consistent form action grouping and status/metric presentation in `front-end/src/components/ui/FormActions.tsx` and `front-end/src/components/ui/MetricCard.tsx` without owning feature state or submissions.
- [X] T010 [P] Create a contained responsive table frame and action-cell wrapper in `front-end/src/components/ui/ResponsiveTable.tsx`, preserving every existing column and row action.
- [X] T011 Define the role-audience navigation model in `front-end/src/components/app-shell/navigation.ts`; apply `data-model.md` fields `Workspace Navigation Item.id`, `Workspace Navigation Item.label`, `Workspace Navigation Item.audience`, `Workspace Navigation Item.active state`, `Workspace Navigation Item.destination`, and `Workspace Navigation Item.mobile state`.
- [X] T012 Update the root theme composition in `front-end/src/App.tsx` to use `front-end/src/theme/AppTheme.tsx` and preserve session, selected-society, and theme state after T006.
- [X] T013 Consolidate global reset, skip-link, focus, overflow, scrollbar, and bridge styles in `front-end/src/styles.css` while preserving existing responsive-table behavior.

---

## Phase 3: User Story 1 - Enter through a cohesive experience (Priority: P1)

**Goal**: Reskin the signed-out overview, sign-in, society selection, and platform entry flow while
preserving authentication and society-selection behavior.

**Independent Test**: Start at the overview, sign in, select a society, and verify the same
authentication, role, loading, empty, unavailable, and return behavior described in
`quickstart.md` sections 1 and 2.

### Implementation for User Story 1

- [X] T014 [P] [US1] Reskin the public overview, status card, area cards, header, and footer in `front-end/src/App.tsx` using the shared page/metric primitives without changing sign-in or session branches.
- [X] T015 [P] [US1] Reskin the split sign-in composition, heading hierarchy, error alert, busy state, and accessible form controls in `front-end/src/auth/SignInPage.tsx` while preserving email/password submission and clearing behavior.
- [X] T016 [US1] Reskin society list selection, pagination, platform-only registration action, and loading/empty/error states in `front-end/src/auth/SocietySelection.tsx` after T014.
- [X] T017 [US1] Reskin platform society registration and initial-administrator entry in `front-end/src/features/societies/SocietySetupPage.tsx` after T007 and T009, preserving all request payloads and role checks.
- [X] T018 [US1] Verify every public/authentication screen state against `specs/004-ui-reskin/contracts/ui-contract.md` and record `data-model.md` fields `Screen.actions`, `Screen.data states`, and `Screen.responsive behavior` in `specs/004-ui-reskin/review.md`.

**Checkpoint**: US1 is a complete, role-safe public and sign-in experience and can be reviewed
independently.

---

## Phase 4: User Story 2 - Navigate an app shell by role (Priority: P1)

**Goal**: Replace the tab-heavy authenticated presentation with a responsive role-aware
sidebar/header shell without changing selected society or signed role information.

**Independent Test**: Sign in as PlatformAdministrator, SocietyAdministrator, Treasurer,
FlatOwner, and a multi-role user; verify the shell destinations exactly match
`contracts/ui-contract.md` and backend denials remain unchanged.

### Implementation for User Story 2

- [X] T019 [P] [US2] Create the responsive sidebar presentation in `front-end/src/components/app-shell/AppSidebar.tsx`, including collapse and mobile open/close behavior, using the navigation model from T011.
- [X] T020 [P] [US2] Create the authenticated header in `front-end/src/components/app-shell/AppHeader.tsx` with current society context, theme control, notifications entry, account/sign-out action, and mobile sidebar trigger.
- [X] T021 [P] [US2] Create the content shell and active-destination framing in `front-end/src/components/app-shell/AppShell.tsx`, preserving focus order and skip navigation.
- [X] T022 [US2] Integrate the app shell into `front-end/src/features/societies/SocietySetupPage.tsx` after T019-T021 without changing `SessionProvider` role claims or selected-society state.
- [X] T023 [US2] Replace fixed tab visibility with sidebar destination selection in `front-end/src/features/societies/SocietySetupPage.tsx`, preserving the PlatformAdministrator, SocietyAdministrator, Treasurer, FlatOwner, and union-of-roles matrix from `contracts/ui-contract.md`.
- [X] T024 [US2] Connect active destination state and page headings to each existing screen in `front-end/src/features/societies/SocietySetupPage.tsx`, keeping all existing feature components mounted with the same props and data operations.
- [X] T025 [US2] Add a polished no-current-scope empty state for roles without available destinations in `front-end/src/features/societies/SocietySetupPage.tsx`.

**Checkpoint**: US2 provides the complete role-specific workspace shell; all current feature
destinations remain reachable for the same roles.

---

## Phase 5: User Story 3 - Recognize forms, records, and outcomes (Priority: P1)

**Goal**: Apply the reskin to society, resident, billing, and payment forms/tables/states without
changing fields, requests, calculations, confirmations, or outcomes.

**Independent Test**: Complete representative administration, resident, billing, and payment
flows from `quickstart.md` sections 3-5 and compare results, permissions, downloads, and
validation with current behavior.

### Implementation for User Story 3

- [X] T026 [US3] Reskin society profile, building, wing, floor, and flat forms and record lists in `front-end/src/features/societies/SocietySetupPage.tsx` using T007-T010 while preserving profile/premises request payloads and error states.
- [X] T027 [US3] Reskin society user creation, existing membership assignment, role selection, and permission editing in `front-end/src/features/societies/SocietySetupPage.tsx` after T026, preserving self-role and server authorization behavior.
- [X] T028 [P] [US3] Reskin resident register, directory, ownership/occupancy history, visibility rules, and private document upload/download states in `front-end/src/features/residents/ResidentsPage.tsx`.
- [X] T029 [P] [US3] Reskin charge-rule and billing-cycle forms plus generation/read-only invoice views in `front-end/src/features/billing/InvoicesPage.tsx`, preserving `canConfigure` and `canGenerate` behavior and all per-flat outcomes.
- [X] T030 [P] [US3] Reskin Treasurer payment entry and FlatOwner read-only payment history/balance/receipt presentation in `front-end/src/features/payments/PaymentsPage.tsx`, preserving `canRecord`, confirmation, submission identifier, and download behavior.
- [X] T031 [US3] Apply the shared responsive record treatment and status/empty/error components to list and table regions in `front-end/src/features/societies/SocietySetupPage.tsx`, `front-end/src/features/residents/ResidentsPage.tsx`, `front-end/src/features/billing/InvoicesPage.tsx`, and `front-end/src/features/payments/PaymentsPage.tsx`.
- [X] T032 [US3] Review every changed form and financial action against `contracts/ui-contract.md` and `quickstart.md`, then document unchanged action, field, confirmation, and outcome coverage in `specs/004-ui-reskin/review.md`; cite `Reskin Acceptance Record.screen id`, `Reskin Acceptance Record.role scenario`, `Reskin Acceptance Record.viewport set`, and `Reskin Acceptance Record.expected outcome` from `data-model.md`.

**Checkpoint**: US3 delivers consistent administration and financial presentation with no
business-flow regression.

---

## Phase 6: User Story 4 - Review dashboards and data presentations (Priority: P2)

**Goal**: Reskin dashboard metrics, report filters/results, exports, and notifications with actual
authorized data only.

**Independent Test**: Use `quickstart.md` sections 4-7 to compare dashboard cards, report rows,
filters, pagination, notification details, and downloads before/after for each role.

### Implementation for User Story 4

- [X] T033 [US4] Reskin role-specific metric cards and overview states in `front-end/src/features/reports/DashboardPage.tsx`, using only returned dashboard values and the shared `MetricCard` from T009.
- [X] T034 [US4] Reskin report type, date, sort, direction, pagination, and export controls in `front-end/src/features/reports/DashboardPage.tsx` after T033, preserving current report keys and filter values.
- [X] T035 [US4] Reskin report result tables and responsive/empty/error states in `front-end/src/features/reports/DashboardPage.tsx` after T034, using `ResponsiveTable` from T010 and preserving dynamic columns.
- [X] T036 [US4] Reskin notification cards, event/date/delivery metadata, retry, loading, and empty states in `front-end/src/features/reports/DashboardPage.tsx` after T033.
- [X] T037 [US4] Verify actual data-only dashboard/report presentation, unchanged PDF/XLSX download behavior, and no template sample values in `front-end/src/features/reports/DashboardPage.tsx`; record the result in `specs/004-ui-reskin/review.md`.

**Checkpoint**: US4 delivers a role-specific, polished reporting experience with unchanged data
and export behavior.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Complete accessibility, responsive, licensing, documentation, and functional
regression validation across all stories.

- [X] T038 [P] Update the public and authenticated brand/status copy in `front-end/src/App.tsx` to remove any template demo wording and keep Smart Society identity.
- [X] T039 [P] Verify keyboard focus, accessible names, skip navigation, mobile shell behavior, and light/dark contrast in `front-end/src/App.tsx`, `front-end/src/styles.css`, and `front-end/src/components/app-shell/`.
- [X] T040 [P] Verify responsive behavior at 375, 768, 1024, and 1440 pixels for `front-end/src/auth/`, `front-end/src/features/societies/`, `front-end/src/features/residents/`, `front-end/src/features/billing/`, `front-end/src/features/payments/`, and `front-end/src/features/reports/`.
- [X] T041 Remove superseded one-off reskin bridge styles from `front-end/src/styles.css` after all story screens use the shared theme/components.
- [X] T042 [P] Update setup, screen inventory, role matrix, theme, and validation guidance in `front-end/README.md`.
- [X] T043 [P] Update the reskin screen inventory and acceptance results in `specs/004-ui-reskin/screen-inventory.md` and `specs/004-ui-reskin/review.md`.
- [X] T044 Run the frontend type-check and production build from `front-end/package.json` and record the result in `specs/004-ui-reskin/review.md`.
- [X] T045 Run the unchanged backend build for regression confidence from `backend/SmartSociety.Api/SmartSociety.Api.csproj` and record the result in `specs/004-ui-reskin/review.md`.
- [X] T046 Execute every role and workflow scenario in `specs/004-ui-reskin/quickstart.md`, record pass/issue/deferred outcomes using `data-model.md` fields `Reskin Acceptance Record.theme set`, `Reskin Acceptance Record.observed outcome`, and `Reskin Acceptance Record.result` in `specs/004-ui-reskin/review.md`.
- [X] T047 Mark the UI reskin implementation complete in `specs/004-ui-reskin/tasks.md` only after T044-T046 pass and document any remaining approved risk in `specs/004-ui-reskin/review.md`.

---

## Dependencies & Execution Order

### Phase Dependencies

1. **Setup (Phase 1)**: no prerequisites.
2. **Foundational (Phase 2)**: depends on Setup; blocks all story phases.
3. **US1 (Phase 3)**: depends on shared visual primitives.
4. **US2 (Phase 4)**: depends on shared visual primitives and establishes the shell used by all
   authenticated stories.
5. **US3 (Phase 5)**: depends on US2 for final integration, but its individual feature-page work can
   begin in parallel after Foundation.
6. **US4 (Phase 6)**: depends on US2 for shell integration and can run in parallel with US3 by a
   different developer.
7. **Polish (Phase 7)**: depends on all desired stories.

### User Story Dependencies

- **US1**: independent after Foundation.
- **US2**: independent after Foundation and required before final authenticated integration.
- **US3**: independently testable feature-page changes after Foundation; final shell integration
  follows US2.
- **US4**: independently testable report presentation after Foundation; final shell integration
  follows US2.

### Parallel Opportunities

- T002, T003, and T004 can run together.
- T007, T008, T009, and T010 can run in parallel after T005 establishes token names.
- US1 tasks T014 and T015 can run in parallel; T016 follows T014.
- US2 tasks T019, T020, and T021 can run in parallel; T022-T025 are sequential in the shared
  society workspace file.
- US3 tasks T028, T029, and T030 can run in parallel while T026/T027 update the society workspace.
- US4 tasks T034 and T036 follow T033 but can then be completed sequentially within the shared
  dashboard file to avoid conflicts.
- Polish tasks T038-T040, T042, and T043 can run independently.

## Parallel Example: User Story 3

```text
Task: "Reskin resident workflows in front-end/src/features/residents/ResidentsPage.tsx"
Task: "Reskin billing workflows in front-end/src/features/billing/InvoicesPage.tsx"
Task: "Reskin payment workflows in front-end/src/features/payments/PaymentsPage.tsx"
```

## Implementation Strategy

### MVP First

1. Complete Setup and Foundational phases.
2. Complete US1 and validate the signed-out/sign-in/society-selection journey.
3. Add US2 and validate the role-specific shell.
4. Stop at this checkpoint for a visible end-to-end shell MVP before changing record screens.

### Incremental Delivery

1. Deliver US1: cohesive entry experience.
2. Deliver US2: role-aware authenticated shell.
3. Deliver US3: society, resident, billing, and payment presentation.
4. Deliver US4: dashboards, reports, exports, and notifications.
5. Complete Phase 7 regression and documentation review.

### Guardrail

No task may change session data, role permissions, request payloads, backend endpoints,
validation, calculations, persistence, financial allocation, or download content. Any need to do
so requires a separate approved feature specification.
