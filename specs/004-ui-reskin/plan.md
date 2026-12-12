# Implementation Plan: Smart Society UI Reskin

**Branch**: `004-ui-reskin` | **Date**: 2026-12-09 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `specs/004-ui-reskin/spec.md`.

## Summary

Reskin the current Smart Society frontend with a cohesive TailAdmin-inspired application shell,
public/sign-in experience, role-aware navigation, cards, forms, tables, states, and dark mode
while preserving every existing workflow and outcome. Use the downloaded
`front-end/ui-template` selectively as a licensed visual reference; do not replace the current
frontend architecture or business behavior.

## Technical Context

**Language/Version**: TypeScript 5.9 and React 19, using the existing Vite frontend.

**Primary Dependencies**: Existing React, Material UI 7, Emotion, and Vite dependencies. The
TailAdmin template remains a visual/source-pattern reference; its Tailwind, Base UI, routing,
charting, and form stack are not introduced wholesale.

**Storage**: No new persistent storage. Existing in-memory theme/session state and backend data
flows remain unchanged.

**Testing**: No automated test cases or unit tests are created under the constitution. Validation
uses production builds, diagnostics, role/screen inventory review, responsive checks, and manual
functional comparison.

**Target Platform**: Responsive browser UI for desktop, tablet, and mobile.

**Project Type**: Existing React web application with a .NET API; this plan changes frontend
presentation only.

**Performance Goals**: No regression in user-visible loading behavior; preserve the existing
bundle as far as practical and avoid importing unrelated template dependencies or demo pages.

**Constraints**: Do not alter backend contracts, requests, validation, permissions, financial
logic, downloads, or record data. Preserve signed role-based visibility. Keep keyboard access,
visible focus, light/dark themes, and intended table scrolling. Do not add deferred complaints or
notices.

**Scale/Scope**: Current public, authentication, society selection, platform administration,
society administration, resident, billing, payments, dashboard, reports, exports, and
notification screens for four current representative roles plus multi-role users.

## Constitution Check

*Pre-design gate*: PASS.

| Principle/gate | Assessment |
|---|---|
| React and .NET 10 | Pass. Frontend remains React; backend is unchanged. |
| Society-centered records | Pass. Screens retain record identity, society scope, and history. |
| Financial integrity | Pass. No billing/payment calculation, write, correction, or idempotency flow changes. |
| Privacy and access control | Pass. Role-aware navigation remains presentation-only; backend authorization stays mandatory. |
| Simplicity and maintainability | Pass. Selective adaptation avoids a parallel UI stack and full routing migration. |
| Existing technology constraints | Pass. No new external package or service is required. |
| Tests | Pass. No tests are created; documented builds and manual comparisons are used. |

*Post-design gate*: PASS. The contracts and data model define presentation/state behavior only;
they do not introduce new records, permissions, service boundaries, or financial behavior.

## Project Structure

### Documentation (this feature)

```text
specs/004-ui-reskin/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── ui-contract.md
└── tasks.md
```

### Source Code (repository root)

```text
front-end/
├── ui-template/                 # Licensed visual reference only; not imported as a second app
└── src/
    ├── App.tsx                  # Existing session/role workspace orchestration
    ├── styles.css               # Global and migration bridge styles
    ├── auth/
    ├── features/
    │   ├── societies/
    │   ├── residents/
    │   ├── billing/
    │   ├── payments/
    │   └── reports/
    ├── theme/                   # Reskin tokens and Material UI theme composition
    └── components/
        ├── app-shell/           # Sidebar/header/page/content shell
        └── ui/                  # Reusable cards, states, section/table/form wrappers
```

**Structure Decision**: Keep the existing React feature modules and state/data behavior. Add a
small shared theme and shell/component layer, then migrate screens incrementally from current
presentation into that layer. The downloaded template remains outside the runtime import graph
except for selectively adapted, license-compliant source/assets.

## Delivery Phases

1. **Foundation**
   - Inventory all current screens, role/audience rules, states, actions, and visual primitives.
   - Add Smart Society design tokens and reusable page/form/table/card/state wrappers.
   - Preserve the template copyright notice wherever substantial adapted source is used.
2. **Application shell**
   - Replace the current single top bar and tab-heavy structure with a responsive header/sidebar
     workspace while retaining the same selected society and signed role information.
   - Reskin public overview, sign-in, society selection, and platform initial-administrator flow.
3. **Administration screens**
   - Reskin profile, premises, memberships/users, permissions, residents, and private documents
     without changing their requests or states.
4. **Financial screens**
   - Reskin charge rules, billing cycles, invoice generation/read-only views, payments,
     balances, history, receipts, and confirmations.
5. **Dashboards and reports**
   - Reskin metric cards, report filters/tables, pagination, notification presentation, and
     download actions using actual authorized values only.
6. **Validation and cleanup**
   - Review each role at target viewport widths and both themes.
   - Compare representative actions and data outcomes with pre-reskin behavior.
   - Remove migration-only styles and update current-scope frontend documentation.

## Complexity Tracking

No constitutional violations require an exception.
