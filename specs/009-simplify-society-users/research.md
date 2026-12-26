# Phase 0 Research: Simplify Society User and Unit Management

## Current Architecture

- The .NET 10 and net48 APIs share `SmartSociety.Domain` and
  `SmartSociety.Application`, but each has its own persistence implementation.
- Both hosts use one SQL Server schema. The .NET 10 host owns EF Core models and
  migrations; net48 accesses the same tables through Dapper.
- Authentication currently stores email-like values in `UserName` and `Email`, and
  both login paths query by email.
- Society creation currently creates only a society. A second endpoint separately
  creates the initial administrator.
- Unit billing currently resolves owner names from `Ownerships` dynamically, while
  `Occupancies` determines applicability in some workflows. This permits multiple
  active records and can make a historical invoice read differently after a later
  assignment change.

## Decision: Username-based Identity

**Decision**: Use the ASP.NET Identity `UserName` and `NormalizedUserName` fields as
the sole sign-in key. Keep `Email` and `NormalizedEmail` as optional contact fields
for person and notification workflows.

**Rationale**: The database already has a case-insensitive unique username index,
and both Identity frameworks support username lookup. This avoids a new identity
provider and removes email as an authentication dependency.

**Alternatives considered**:

- Continue using email while relabeling it as username: rejected because it
  preserves the confusing behavior and optional-email mismatch.
- Add a separate Accounts table with a duplicate password store: rejected because
  it duplicates security responsibilities and risks divergence between APIs.

## Decision: Temporary Password and Forced Change

**Decision**: Generate a compliant temporary password at account creation, hash it
through the existing password hasher, and record a `MustChangePassword` credential
state. The authorized creator receives it once. Normal login recognizes the flag;
the user must complete password change before a normal access token is issued.

**Rationale**: A fixed universal default password would be unsafe and would be
discoverable by anyone. One-time generated credentials meet the “default password”
onboarding outcome without exposing shared secrets.

**Alternatives considered**:

- Fixed society-wide password: rejected for cross-account compromise risk.
- Email reset link: rejected because login no longer requires email and the
  specification does not require an email delivery dependency.

## Decision: Canonical Household Assignment

**Decision**: Introduce one time-bounded `HouseholdAssignment` for the active
primary person. `AssignmentKind` represents Owner or Tenant. `PersonProfileId`
identifies the person and `AccountId` identifies the newly created primary account.
Existing `Ownership` and `Occupancy` rows become compatibility projections and
historical migration sources.

**Rationale**: This directly enforces one active primary resident and removes the
need for society users to create two related records in the correct order.

**Alternatives considered**:

- Keep Ownership and Occupancy as equal sources of truth: rejected because it
  recreates the current confusion and overlap risk.
- Remove both legacy models immediately: rejected because existing records,
  billing queries, integrations, and net48 SQL statements depend on them.

## Decision: Tenant Approval

**Decision**: Tenant onboarding creates an immutable approval request containing the
proposed person and effective period. A CommitteeMember alone decides the request.
Approval creates or activates the account and canonical assignment in one
transaction on the approved effective date; rejection and withdrawal never activate
an account.

**Rationale**: This preserves separation of duties and gives each decision a stable
audit identity.

**Alternatives considered**:

- Allow SocietyAdministrator to approve everything: rejected because the
  specification requires managing committee approval.
- Create the primary account when the request is submitted: rejected because it
  would permit access before approval.

## Decision: Invoice Recipient Snapshot

**Decision**: Add recipient type, recipient name, optional person/assignment
reference, and snapshot time to each invoice. For occupied units, snapshot the
active primary person's name. For vacant, unsold, or society-owned units, snapshot
the society name; a unit status alone does not modify old invoices.

**Rationale**: The constitution requires financial record traceability, and an
invoice must retain the party named when generated.

**Alternatives considered**:

- Resolve recipient at every read: rejected because later assignment changes would
  rewrite the meaning of historical bills.
- Store only recipient name: rejected because the name does not preserve a
  traceable link to the person or society state.

## Decision: Shared SQL Schema and Two Adapters

**Decision**: Put the schema authority in the .NET 10 EF Core migration. Implement
the same SQL behavior in net48 Dapper stores, including username normalization,
role checks, row locking, unique-constraint handling, and audit transactionality.

**Rationale**: This matches the existing architecture, supports the user's explicit
requirement to change both APIs, and avoids duplicating migration authorities.

**Alternatives considered**:

- Make net48 call the .NET 10 API: rejected because it changes deployment and
  availability assumptions and makes the compatibility host dependent on another
  host.
- Add a third shared service: rejected because it increases operational complexity
  without satisfying an additional requirement.

## Migration and Compatibility

Legacy rows are classified as:

1. **Unambiguous**: one effective Ownership/Occupancy record resolves to one person.
2. **Conflicting**: multiple effective people or incomplete identity data.
3. **Historical only**: ended records retained without an active assignment.

Unambiguous rows are backfilled. Conflicting rows create reconciliation records and
block any new assignment for that unit until resolved; the migration never selects a
winner by ordering. Old API reads remain available. Old ownership/occupancy writes
delegate to the unified service or fail with a correction instruction rather than
creating a second source of truth.

## Resolved Unknowns

All technical-context items are resolved from the approved specification, project
constitution, and existing repository. No `NEEDS CLARIFICATION` items remain.
