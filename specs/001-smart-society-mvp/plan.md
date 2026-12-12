# Implementation Plan: Smart Society First Release

**Branch**: `001-smart-society-mvp` (feature identifier; no Git branch created) | **Date**:
2026-12-06 | **Spec**: [spec.md](./spec.md)

**Input**: First-release specification and clarifications.

## Summary

Deliver a multi-society web application in independently planned modules: identity and access,
society and resident records, billing and collections, notifications, and reports. Complaints and
notices are independently specified deferred modules. Use React and .NET 10 with a modular
monolith and tenant-aware PostgreSQL data access. Maintain a flat-level financial ledger,
auditable corrections, explicit access controls, and privacy-by-default resident directories.

The owner approved this plan, first-release scope, and proposed success targets on 2026-12-06.
Policy-dependent features remain blocked until the gates below are satisfied.

## Technical Context

**Language/Version**: TypeScript for React; C# on .NET 10.

**Primary Dependencies**: React, React Router, Material UI, TanStack Query; ASP.NET Core,
Entity Framework Core, ASP.NET Core Identity. These are identified in the product brief;
exact compatible versions and any additional dependencies require project approval.

**Storage**: PostgreSQL for structured records; private persistent server document storage
behind an interface. The deployment path requires configuration before use.

**Penalty storage boundary**: Persist penalty policy and actual penalty settlements only.
Calculate accrued penalty and missed months at request/payment time. Do not persist projected
penalty or create ordinary invoice lines merely from elapsed time.

**Testing**: Test cases and unit tests are deferred to a later approved phase. This plan
creates neither test cases nor a test strategy; reviews and operational readiness checks are
documented without creating test cases.

**Target Platform**: Responsive web browsers on desktop, tablet, and mobile; server hosting
environment to be selected before deployment.

**Project Type**: Web application with a React client and an ASP.NET Core API.

**Performance Goals**: At the expected load, 95% of common screen requests complete within
3 seconds. Target 99% monthly availability. These are owner-approved goals, not measured results.

**Constraints**: India-only initial release; secure society isolation; manual payment recording
only; no automatic deletion before approved retention rules; no production implementation before
specification and plan approval.

**Scale/Scope**: Initial target of 20 societies, 2,000 registered users, and 5 concurrent
active users; retention volume is not yet estimated.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle or gate | Planning assessment |
|---|---|
| React and .NET 10 | Pass: both are mandated and reflected in the design. |
| Society records and asset scope | Pass: society, ownership and occupancy histories are modeled; asset management is outside this release. |
| Financial integrity | Pass: owner-approved fixed-per-missed-month penalty, runtime projection, oldest-due allocation, and append-only payment correction/reversal are specified across the data model and API contract. |
| Privacy and access control | Pass for design: server-side tenant and role authorization, deny-by-default directory access, and platform access restrictions are required. |
| Retention and deletion | Owner approved indefinite retention with legally required deletion exceptions and confirmed India review; implementation details remain to be designed. |
| Simplicity and maintainability | Pass: one deployable backend with explicit module boundaries, shared contracts and no unnecessary services. |
| Test cases | Pass: no test cases or unit tests are planned or created in this phase. |
| Specification and owner approval | First-release scope, success targets and initial role matrix approved; other policy-dependent features require separate approval. |

**Phase 0 gate**: No constitution violation is introduced by planning. Conditional items are
blocking prerequisites for implementation, not approved exceptions.

**Post-design gate**: Pass for the penalty and payment-adjustment extension. The data model and
contracts preserve tenant scope, financial history, authorization, and runtime-only penalty
projection. No projected penalty amount is persisted or accepted from clients.

### Runtime Penalty and Payment Adjustment Design

1. Add effective-dated society penalty policy with a fixed monthly amount and configured tax.
2. Project each invoice's penalty in the India time zone using late-month boundaries after its
   due date, counting a partial late month once the due date has passed and stopping new
   accrual when original invoice charges are fully settled.
3. Return `missedMonths`, accrued, settled, currently due penalty, tax, and calculation date on
   authorized invoice and balance reads. Flat owners see only linked flats; treasurers and
   society administrators see authorized society records.
4. During payment recording, compute projection as of `paymentDate`, allocate penalty before
   original charges, and atomically persist an actual `PenaltySettlement`.
5. During cancellation/replacement, reverse prior penalty settlements and original allocations
   before recalculating replacement payment effects.
6. Recalculate runtime penalty after every change and on every read; never trust or accept a
   penalty amount supplied by the client.

## Project Structure

### Documentation (this feature)

```text
specs/001-smart-society-mvp/
  spec.md
  plan.md
  research.md
  data-model.md
  quickstart.md
  contracts/api.md
  checklists/requirements.md
```

### Source Code (repository root)

```text
backend/                         # .NET solution scaffold
  SmartSociety.Api/              # HTTP entry point
  SmartSociety.Application/      # use cases and authorization
  SmartSociety.Domain/           # domain rules
  SmartSociety.Infrastructure/   # persistence and integrations
front-end/                       # React foundation
```

**Structure Decision**: Use the existing `backend` and `front-end` directories. Backend module
boundaries remain logical within a single deployable service. The projects are scaffolds;
domain features and integrations are not implemented yet.

## Design and Delivery Sequence

1. Obtain owner approval of scope, role permissions, security and retention policies, billing
   formulae and success targets; review India-specific legal obligations.
2. Establish the shared identity, society isolation, permission, audit and data foundations.
3. Add society structure, residents, ownership and occupancy, then controlled document access.
4. Add configured charges, invoice issuance, payment allocation and financial corrections.
5. Add shared in-app notifications and optional approved email delivery for current-scope events.
6. Add role-specific dashboards, filtered reports and exports for available records; complete
   operational documentation.

Complaints and notices are deferred to
[002-complaints/spec.md](../002-complaints/spec.md) and
[003-notices/spec.md](../003-notices/spec.md). They are planned and implemented separately later.

All work remains subject to `/speckit-tasks` and subsequent approvals. Live payment gateways,
asset management and other later-phase modules remain out of scope.

## Complexity Tracking

No constitutional exception is proposed. Shared authorization and transactional financial
boundaries are necessary for the specified isolation and integrity requirements.

## Phase 10 Readiness Review

### Verified outcomes

- Backend and frontend production builds complete successfully with no compile or TypeScript
  errors.
- Current-scope migrations through `Phase9ReportsAndEmailFailures` are generated and applied to
  the isolated local development database.
- Identity, society isolation, resident/document authorization, billing and payment transaction
  boundaries, reports, exports, notifications, and audit paths have documented implementation
  and validation outcomes in the task history.
- Current UI screens provide responsive layouts, loading, empty, denied, validation, and
  unavailable states. Financial invoice/payment writes and sign-out require confirmation.
- Wide billing, payment, and report tables scroll within their panel at narrow viewport widths.
- No tests or unit-test cases were created, in compliance with the constitution's deferred
  testing decision.

### Approved policies already reflected

- India-local role effective dates, society role matrix, delegation restrictions, and
  platform-administrator isolation.
- INR exact decimal arithmetic, billing precision and rounding, payment allocation, advances,
  and append-only correction history.
- Indefinite retention with legally required deletion exceptions.
- Private server document storage, approved file types/size, and explicitly accepted absence of
  malware scanning in the MVP.
- Society-specific Gmail delivery using app passwords and administrator-visible failures.
- Approved scale, availability, and response-time targets remain planning goals rather than
  measured production evidence.

### Deployment prerequisites and remaining risks

- Production PostgreSQL must use secure authentication and `SSL Mode=VerifyFull` for remote
  connections; local `trust` configuration is development-only.
- Production requires protected persistent data-protection keys, a valid direct-HTTPS
  certificate, explicit `AllowedHosts`, secure signing configuration, and restricted secret
  storage. Gmail app passwords and connection credentials must never be committed.
- A deployment environment, backup/recovery procedure, monitoring/alerting owner, and
  restoration exercise are still required before production release.
- The 99% availability and latency targets are not performance-test evidence. Load, capacity,
  security, accessibility, and recovery verification must be completed by operators in a
  separately approved release-readiness activity.
- Document uploads remain malware-unscanned by explicit owner decision and must not be
  represented as safe.
- Complaints and notices are independent deferred features. They are not release blockers for
  the current extracted scope.
- Test cases and unit tests remain intentionally deferred; production authorization should
  still be reviewed operationally before real resident or financial data is accepted.
