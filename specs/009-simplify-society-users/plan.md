# Implementation Plan: Simplify Society User and Unit Management

**Branch**: `master` | **Date**: 2026-12-26 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from [spec.md](spec.md)

## Summary

Replace the user-facing split between Resident, Ownership, and Occupancy with one
Account, Person, Unit, Household Assignment, and Approval Request workflow. Society
creation will atomically create a society-prefixed administrator; authentication
will use usernames; units will allow one effective primary assignment; and generated
financial documents will snapshot either that person or the society as recipient.
The shared business rules remain in Domain/Application, while .NET 10 EF Core and
.NET Framework 4.8 Dapper adapters implement the same behavior against the shared
SQL Server schema. See [research.md](research.md), [data-model.md](data-model.md),
and [http-api.md](contracts/http-api.md).

## Technical Context

**Language/Version**: C#; .NET 10 API and EF Core infrastructure; .NET Framework 4.8
Web API and Dapper infrastructure; shared .NET Standard 2.0 Domain/Application;
TypeScript and React 19 frontend.

**Primary Dependencies**: ASP.NET Core Identity and EF Core 10 SQL Server for the
.NET 10 host; ASP.NET Web API, Dapper, SQL Server identity persistence, and
System.IdentityModel.Tokens.Jwt for the net48 host; MUI and Vite for React.

**Storage**: One shared SQL Server schema managed by EF Core migrations and consumed
by the net48 Dapper adapter. Existing document storage remains unchanged.

**Testing**: The constitution defers planning and creation of test cases. Use builds
and the non-automated operational checks in [quickstart.md](quickstart.md) in this
phase; later behavioral, concurrency, and migration verification require separate
approval.

**Target Platform**: Existing .NET 10 web API, .NET Framework 4.8 IIS compatibility
API, and React browser client.

**Project Type**: Browser client with two independently deployed API hosts sharing
one business layer and database.

**Performance Goals**: Preserve existing list pagination and request-rate behavior;
complete standard single-user, household, approval, and bill-generation workflows
within the user-facing times in SC-004 through SC-006.

**Constraints**: Both APIs MUST expose equivalent behavior and use the same database
transaction boundaries; society isolation and role authorization are enforced by the
server; no credential, personal detail, or temporary password enters logs; temporary
passwords are only returned once to the authorized actor; historical financial
documents remain immutable; no test cases are planned in this phase.

**Scale/Scope**: New and existing societies, accounts, units, family members, tenant
approval, assignment history, invoice recipient resolution, navigation, and password
management in both API hosts and the React client.

## Constitution Check

*GATE: evaluated before research and rechecked after design.*

| Principle or gate | Assessment and required action |
|---|---|
| Society-centered records | PASS. Society, unit, household, account, and approval ownership are explicit and all mutations are society-scoped. |
| Financial integrity | PASS. Invoice generation snapshots recipient identity; corrections do not rewrite historical bills; actor and time are recorded. |
| Accountable asset management | PASS. Unit lifecycle status and unit assignment history are tracked; this feature does not alter physical-asset records. |
| Privacy and access control | PASS. Platform, society, committee, owner, and primary-resident permissions are checked in both APIs; credentials and sensitive data are excluded from errors and audit messages. |
| Simplicity and maintainability | PASS. The shared application layer owns terminology and invariants. Old Ownership/Occupancy endpoints become compatibility projections, not parallel rules. |
| Technology | PASS. React, .NET 10, and the explicitly existing net48 compatibility host are retained. No new technology is introduced. |
| Test-case prohibition | PASS. No test cases or automated test plans are included; quickstart contains manual operational validation only. |
| Spec approval and scope | PASS. The approved 009 specification defines scope, roles, records, history, and measurable outcomes. |

**Pre-research result**: Planning may proceed.

**Post-design result**: PASS. The design satisfies every constitution gate; behavioral
and migration validation remains a separate release gate.

## Project Structure

### Documentation (this feature)

```text
specs/009-simplify-society-users/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
└── contracts/
    └── http-api.md
```

### Source Code (repository root)

```text
backend/
├── SmartSociety.Domain/
│   ├── Societies/                  # society prefix and unit status
│   ├── Residents/                  # person, member, assignment and approval models
│   └── Billing/                    # invoice recipient snapshot
├── SmartSociety.Application/
│   ├── Identity/                  # account/credential ports
│   ├── Residents/                 # unified household workflows and contracts
│   ├── Societies/                 # creation and account workflows
│   └── Billing/                   # recipient and applicability rules
├── SmartSociety.Infrastructure/
│   ├── Persistence/               # EF model and SQL Server migrations
│   ├── Identity/                  # username and password operations
│   ├── Residents/                 # canonical assignment persistence
│   ├── Societies/                 # atomic society/admin creation
│   └── Billing/                   # recipient snapshot generation
├── SmartSociety.Api/
│   ├── Auth/                      # username login and password endpoints
│   ├── Societies/                 # society/account endpoints
│   └── Residents/                 # person, household and approval endpoints
├── SmartSocietynet48.Infrastructure/
│   ├── Identity/                  # equivalent username/password SQL operations
│   ├── Residents/                 # equivalent assignment SQL operations
│   ├── Societies/                 # equivalent atomic creation
│   └── Billing/                   # equivalent recipient queries and snapshots
└── SmartSocietynet48.Api/
    └── Controllers/               # matching Web API routes and DTOs

front-end/src/
├── auth/                          # username login and forced password change
├── components/app-shell/          # separate menus
└── features/
    ├── societies/                 # society setup, accounts and units
    └── residents/                 # households, members and approvals
```

**Structure Decision**: Keep the two existing API hosts, React client, shared
Domain/Application projects, and separate runtime-specific infrastructure adapters.
Do not introduce a third service. Canonical validation and state-transition rules
belong in shared workflows; host-specific code is limited to transport and
persistence integration.

## Implementation Sequence

1. Extend shared domain models and ports for society prefix, username-oriented
   credentials, unit status, person profiles, unified household assignments, tenant
   approval requests, and immutable invoice recipients. Centralize username,
   effective-period, overlap, role, and state-transition rules in Application.
2. Add one SQL Server migration for the new columns and tables, uniqueness rules,
   date constraints, active-assignment protections, and invoice recipient snapshot.
   Add reconciliation records for legacy overlaps rather than guessing. Backfill a
   canonical assignment from each unambiguous current Ownership/Occupancy pair and
   preserve old rows as read-only compatibility history.
3. Implement EF Core and net48 Dapper persistence in parallel. Society registration,
   account creation, assignment transitions, approval decisions, and password reset
   use transactions that commit record changes and audit together. Both adapters use
   equivalent row locks and unique constraints for assignment concurrency.
4. Change both login endpoints from email lookup to normalized username lookup.
   Add forced-password-change state and endpoints for self-service change and
   platform-administrator reset. New accounts return a one-time temporary password
   only to the authorized creator; no password is retained in audit or history.
5. Make society creation create the `<prefix>_admin` account atomically. Route
   committee account creation and resident account creation through username
   validation and credential-state creation. Keep email as optional contact data,
   never as the sign-in identifier.
6. Add unified household and approval endpoints in both API hosts. Existing Ownership
   and Occupancy endpoints project or delegate to the canonical assignment service,
   so old clients cannot bypass the one-active-primary rule. Deprecate their UI and
   retain them only for migration compatibility.
7. Extend unit status and invoice generation. Vacant and occupied units retain their
   applicable charge rules; unsold and society-owned units resolve the society as
   recipient. The recipient type/name/reference is snapshotted on each invoice and
   used by PDFs, emails, receipts, reports, and access-scoped lists in both hosts.
8. Update React login, society registration, initial-password handling, unit
   onboarding, household member management, tenant approval, bulk requests, password
   management, and navigation. Present Administration and User Management as
   separate groups; remove “Ownership and Occupancy” from the primary user journey.
9. Update deployment/configuration documentation for initial-password policy and
   migration reconciliation. Build the .NET 10 host, net48 host, and React client.
   Run the manual checks in quickstart and record any legacy-data blockers before
   approval; do not add automated test cases in this phase.

## Complexity Tracking

| Constraint or exception | Why needed | Simpler alternative rejected because |
|---|---|---|
| Two persistence adapters | EF Core 10 cannot be reused by the .NET Framework 4.8 host. | Replacing or omitting net48 would violate the required scope. |
| Transitional Ownership/Occupancy projections | Existing data and integrations depend on those records. | Deleting them would lose history and immediately break current clients. |
| Invoice recipient snapshot | Historical bills must not change when occupancy later changes. | Re-resolving a recipient at read time would corrupt the bill's original meaning. |
