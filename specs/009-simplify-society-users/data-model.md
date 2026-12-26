# Data Model: Simplify Society User and Unit Management

## Design Intent

The user-facing model contains one Account, one Person Profile, one Unit, a
time-bounded Household Assignment, Household Members, and Approval Requests.
Ownership and Occupancy tables remain compatibility/history records during
migration and cannot bypass the canonical assignment constraints.

## Extensions to Existing Records

### Society

Existing fields: Id, Name, Address, FinancialYearDefinition, Status.

New fields:

| Field | Type | Rules |
|---|---|---|
| Prefix | text | Required, 2–32 normalized username-safe characters; unique across societies |
| PrefixNormalized | text | Uppercase/trimming normalized; protected by a unique index |

Prefix is immutable for existing accounts. A future prefix change, if separately
approved, does not rename existing usernames.

### Building and Wing

New fields:

| Record | Field | Rules |
|---|---|---|
| Building | Prefix | Required for unit resident username; unique within the society |
| Wing | Prefix | Required for unit resident username; unique within the building |

Existing names remain display labels.

### Flat / Unit

Existing fields remain. `OccupancyStatus` is renamed in the public contract to
`UnitStatus` and gains:

- `Vacant`
- `OccupiedOwner`
- `OccupiedTenant`
- `Unsold`
- `SocietyOwned`

Historical database values `OwnerOccupied` and `TenantOccupied` map to
`OccupiedOwner` and `OccupiedTenant`.

Rules:

- `OccupiedOwner` and `OccupiedTenant` require one effective primary assignment
  of the matching kind.
- `Unsold`, `SocietyOwned`, and `Vacant` require no active primary assignment.
- A change to `Occupied` status and an assignment change happen transactionally.

### Identity User / Account

Existing ASP.NET Identity fields provide:

| Field | Meaning |
|---|---|
| Id | Account identity |
| UserName | Sign-in username |
| NormalizedUserName | Unique, normalized username |
| Email | Optional contact address |
| PasswordHash | Credential verifier |
| SecurityStamp | Session/credential invalidation token |
| Lockout fields | Login protection |

New `AccountCredentialState`:

| Field | Type | Rules |
|---|---|---|
| UserId | identity reference | Primary and foreign key |
| MustChangePassword | boolean | True for new and reset accounts |
| InitialPasswordIssuedAt | timestamp | Present for initial credential issuance |
| PasswordChangedAt | timestamp | Updated after any successful change |
| LastResetBy | identity reference | Nullable; platform administrator |
| LastResetAt | timestamp | Nullable |

Passwords and reset values are never stored in this model or audit events.

## Person Profile

The existing `Resident` table is treated as a Person Profile for migration
compatibility.

| Field | Rules |
|---|---|
| Id | Stable person profile identity |
| SocietyId | Required; records never cross society boundaries |
| UserId | Optional; one account at most |
| FullName | Required, normalized display name |
| Email | Optional contact address, not a login key |
| Phone | Optional |
| EmergencyContact | Optional |
| Status | Active or inactive |

One person may own or occupy different units over time. A currently active account
may be primary for only one effective household assignment.

## Household Assignment

New canonical entity:

| Field | Type | Rules |
|---|---|---|
| Id | GUID | Stable assignment identity |
| SocietyId | GUID | Required |
| FlatId | GUID | Required unit |
| PersonProfileId | GUID | Required person |
| AccountId | identity reference | Required for active primary assignment |
| Kind | Owner / Tenant | Required |
| EffectiveFrom | civil date | Required |
| EffectiveUntil | civil date | Nullable; cannot precede start |
| IsPrimary | boolean | Always true in this feature |
| CreatedAt | timestamp | Required |
| CreatedBy | identity reference | Required |
| EndedBy | identity reference | Nullable |
| EndedAt | timestamp | Nullable when ended |
| EndReason | text | Required when ended |

Invariants:

- No two assignments for one flat may overlap.
- No account may be primary for overlapping assignments.
- Starting a replacement closes the old assignment on the prior day or atomically
  ends it at the effective boundary according to the transition rule used by the
  workflow; no gap/overlap is introduced.
- A tenant assignment requires an approved request.
- Replacing a person deactivates only that account's unit access; historical person
  and financial records remain.
- Ending an assignment cannot delete the account, person, or audit history.

## Household Member

The existing `FamilyMember` table is exposed as Household Member.

| Field | Rules |
|---|---|
| Id | Stable member identity |
| SocietyId | Required |
| HouseholdAssignmentId | Replaces the ambiguous primary ResidentId ownership |
| PersonProfileId | Required for the related person |
| Name | Backward-compatible display field during migration |
| Relationship | Required |
| EffectiveFrom | Required |
| EffectiveUntil | Nullable |

Household members do not receive accounts or primary-access rights. The old
`ResidentId` column is retained during compatibility migration and removed only in
a later approved cleanup.

## Tenant Approval Request

| Field | Type | Rules |
|---|---|---|
| Id | GUID | Request identity |
| SocietyId | GUID | Required |
| FlatId | GUID | Required unit |
| PersonProfileId | GUID | Proposed tenant |
| Username | text | Required and validated against society/unit convention |
| ProposedEffectiveFrom | civil date | Required |
| ProposedEffectiveUntil | civil date | Optional |
| Status | enum | Pending, Approved, Rejected, Withdrawn |
| SubmittedBy | identity reference | Required |
| SubmittedAt | timestamp | Required |
| ReviewedBy | identity reference | Required for final decision |
| ReviewedAt | timestamp | Required for final decision |
| DecisionReason | text | Required for rejection; optional for approval |
| BatchId | GUID | Nullable; groups bulk submissions |
| AssignmentId | GUID | Nullable until approval is applied |

State transitions:

```text
Pending -> Approved -> [assignment activation on effective date]
        -> Rejected
        -> Withdrawn
```

Rejected and withdrawn requests cannot be approved later; they must be resubmitted.

## Invoice Recipient Snapshot

New invoice fields:

| Field | Rules |
|---|---|
| RecipientType | Person or Society |
| RecipientName | Required immutable display name |
| RecipientPersonProfileId | Required only for Person |
| RecipientAssignmentId | Required only for Person |
| RecipientResolvedAt | Required generation timestamp |

Generation rules:

- Occupied owner/tenant unit: current primary assignment person.
- Vacant, unsold, or society-owned unit: society.
- Missing required recipient: invoice generation stops with a reconciliation error.
- Later changes do not alter these fields, PDF names, notifications, or exported
  recipient details.

## Audit and Reconciliation Records

Existing `AuditEvent` records continue to capture action, actor, society, resource,
outcome, and time. New auditable actions include:

- `CreateSocietyWithAdministrator`
- `CreateAccount`
- `ChangePassword`
- `ResetPassword`
- `CreateAssignment`
- `EndAssignment`
- `SubmitTenantApproval`
- `DecideTenantApproval`
- `ChangeUnitStatus`

Migration reconciliation records identify unit, legacy record IDs, conflict type,
detected time, resolver, resolution time, and resolution. They never include
credential values.

## Database Constraints and Concurrency

- Unique normalized society prefix.
- Unique normalized username.
- Unique building prefix per society and wing prefix per building.
- Check constraints for valid effective periods and unit/request states.
- A filtered uniqueness strategy for at most one active assignment per flat.
- Serializable or row-locking transaction behavior for assignment replacement and
  tenant approval in both infrastructure implementations.
- Foreign-key society alignment for person, unit, assignment, and request records.
- No cascading deletion of historical assignment, invoice, or audit records.
