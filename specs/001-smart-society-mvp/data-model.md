# Data Model: Smart Society First Release

Status: proposed design; policy-dependent fields and behavior require approval before
implementation. See [spec.md](./spec.md) and [contracts/api.md](./contracts/api.md).

## Shared Rules

- Every society-owned record carries `society_id`. References between society-owned records
  must resolve within the same society; uniqueness constraints include society where appropriate.
- Identifiers are immutable; timestamps and responsible actors are recorded for changes.
  Personal values must not be copied into audit or error messages unnecessarily.
- Ownership and occupancy use effective start and optional end dates; changes add history rather
  than replacing it. The society determines allowed occupancy and billing policies.
- Monetary values use exact decimal arithmetic and the approved billing policy below.
- Financial commands, allocations, audit entries, and idempotency outcomes are committed together.
  Use database-enforced uniqueness and transactional concurrency control rather than relying
  only on frontend checks.

## Approved Retention and Deletion Policy

The owner approved these rules on 2026-12-06 and confirmed review against applicable Indian
requirements:

- Resident, financial, audit, and document records are retained indefinitely. Deferred complaint
  and notice records inherit this approved policy from their separate specifications.
- There is no routine or automatic expiry. Deletion is permitted only when legally required,
  following an authorized process. Preserve an audit record of the deletion when legally
  permitted, without retaining content that must be deleted.
- Document files are retained in persistent server-side storage under the approved attachment
  policy below.

## Approved Attachment Policy

The owner approved these MVP rules and the risk of uploads without malware scanning on
2026-12-06:

- Allow PDF, JPEG, PNG, DOCX, and XLSX files, up to 5 MB per file. Validate file type and
  size on the server; do not rely solely on client-supplied filenames or content types.
- Store files under society-specific subfolders of a persistent, private server `docs` folder,
  outside the application and public web directories, with restricted access and no execution
  permissions. Use generated storage names and authorize every download.
- Malware scanning is not required for the MVP. Files must not be presented as malware-free.
  The deployment-specific root path and access controls must be configured before uploads.

## Identity and Society

| Entity | Key fields and relations | Rules |
|---|---|---|
| Society | id, name, address, financial-year definition, status | Unique immutable id; platform administration does not grant record access. |
| User | id, authentication identity, status | A person may hold multiple society roles. Credentials are managed by Identity. |
| SocietyMembership | society_id, user_id, status | Authorizes selecting a society; no access without an active authorized membership. |
| SocietyRoleAssignment | membership_id, role, effective dates | Permission grants are society-scoped. Platform role alone grants no resident or financial data access. |
| RolePermission | society_id, role, resource, action | Deny by default; owner must approve role matrix and delegation rules. |
| DirectoryVisibility | society_id, subject, permitted fields and audience | Other residents' information is hidden until explicitly enabled. |

The owner approved these access rules on 2026-12-06:

- Membership statuses are `Active`, `Suspended`, and `Ended`. Only `Active` memberships
  permit society access.
- Role-assignment effective dates use the India local date; both the start date and an
  optional end date are inclusive.

## Premises and People

| Entity | Key fields and relations | Rules |
|---|---|---|
| Building, Wing, Floor | id, society_id, parent, name | Parent must belong to the same society; floor and wing structure supports the society's layout. |
| Flat | id, society_id, location, identifier, type, area, shared-parking use/allocation, occupancy status | Unique identifier within its defined society location; area must be valid for charging rules; non-participating flats have zero parking allocation. |
| Resident | id, society_id, user link when present, personal and contact details | Visible only under permitted role and privacy rules. |
| Ownership | flat_id, resident_id, effective start and end | Multiple owners permitted; maintain historical links. |
| Occupancy | flat_id, resident_id, occupant type, move-in and move-out dates | Multiple residents permitted; dates must be coherent. |
| FamilyMember / EmergencyContact | resident_id, relationship, contact details | Society-scoped and subject to resident-data permissions. |
| Document | id, society_id, owner type/id, private storage reference, filename, media type, size | Apply the approved attachment, retention, and deletion policies. |

## Billing and Collection

### Approved Billing and Payment Policy

The owner approved these initial rules on 2026-12-06:

- Currency is INR with two decimal places. Each charge type may use a fixed amount or a rate
  per square foot; flat-specific rates are permitted. Societies configure the applicable rates.
- Round each charge and each associated tax amount half up to two decimals. An invoice's
  amounts are the sum of its rounded amounts. Apply the full cycle charge to a flat whether
  occupied or vacant, including when occupancy changes during the cycle.
- A society configures a fixed penalty amount per overdue invoice per completed late month.
  A late month is counted once the invoice due date has passed; the same month continues to be
  one counted period until the next monthly boundary. The payment/accrual date's partial late
  month counts as a missed month. The cumulative penalty is the configured monthly amount multiplied by the number of
  missed months. For example, with INR 50 per missed month, an invoice four completed months
  late has a cumulative penalty of INR 200. Runtime reads calculate the full current projection;
  only actual payment settlement is persisted. Accrued penalties remain payable when original
  charges are settled. There is no separate interest in the first release.
- The projected penalty for a read is calculated at runtime and is not stored on the invoice
  or created as an invoice line. Future penalty projection is `configured monthly amount ×
  completed missed months` minus valid penalty settlements not reversed by a financial
  adjustment.
- Missed months are counted at each monthly boundary beginning with the period after the due
  date. A partial period counts once its due date has passed and only while original invoice charges remain outstanding; after original
  charges are fully settled, no new missed month is accrued. Already-accrued unpaid penalty
  remains payable.
- A partial payment settles the payment date's runtime penalty before original invoice charges.
  If the payment is smaller than total penalty due, only the paid portion is allocated and
  the remaining projected penalty continues to appear.
- Tax is configurable by society, initially 0%, with no exemptions. Apply it separately to
  each original charge and runtime penalty, not to tax itself, rounding each amount half up
  to two decimals. Runtime penalty uses the effective penalty-policy tax for the calculation
  date/payment date; original invoice charges retain their issuance snapshot.
- Allocate payments to outstanding invoices by due date, then issue date, then invoice
  identifier. Within an invoice, allocate to the runtime penalty and its tax before original
  charge lines; original lines retain oldest-added then line-identifier order. Pay each
  component and its tax together. For a partial component, split proportionally between the
  component and tax, round the tax share half up to two decimals, and assign the remainder
  without exceeding either outstanding amount.
- Retain excess payment as a flat advance and automatically apply existing advances to newly
  issued invoices in the same oldest-due order. Correct financial records through a reasoned
  reversal and replacement, retaining original entries and updating affected balances.

| Entity | Key fields and relations | Rules |
|---|---|---|
| ChargeRule | society_id, charge category, flat or area basis, rate, effective period, applicability, quantity source, calculation configuration | Society must approve all required effective rules before issue; `SharedParking` applicability selects only flats marked for shared parking. |
| BillingCycle | society_id, start/end dates, due date, state | Cycle identity must support one active invoice per flat and cycle. |
| Invoice | id, society_id, flat_id, cycle_id, issue and due dates, status, total, original reference | One active invoice per society/flat/cycle; financial history is never overwritten. |
| InvoiceLine | invoice_id, charge category, rule/version, quantity, unit rate, amount | Store the applied rule and amounts as an issuance snapshot. |
| Payment | id, society_id, flat_id, payer reference, date, exact amount, mode, external reference, status | Positive recorded amounts; retries cannot create duplicates. Preserve original on correction. |
| PaymentAllocation | payment_id, invoice_id, amount | Same society and flat; sum cannot exceed available payment or invoice balance. |
| AdvanceBalance / AdvanceMovement | society_id, flat_id, amount, source payment or correction | Overpayment is retained on the flat and applied to later invoices under the approved policy. |
| FinancialAdjustment | society_id, original record, actor, date, reason, reversing/correcting amounts | Append-only correction; atomically update derived balances and retain links to originals. |
| PenaltyPolicy | society_id, fixed monthly amount, tax configuration, effective dates | Society-approved configuration used to calculate runtime penalty; policy history is retained. |
| PenaltySettlement | society_id, invoice_id, payment_id, settlement date, amount, tax amount | Records only penalty actually settled by a payment; future/projected penalty is never stored. A payment adjustment reverses this record atomically. |
| Submission | society_id, actor_id, operation, submission identifier, request fingerprint, outcome | Unique per society, actor and operation; same authorized request retry returns prior outcome, mismatched reuse is rejected. |

Invoices remain on the flat when owners change. Receipt correction and cancellation details
must preserve original records and follow the approved reversal-and-replacement policy.

## Communication

| Entity | Key fields and relations | Rules |
|---|---|---|
| Notification | id, society_id, recipient, event, channel, delivery state | In-app required; email delivery only when an approved provider is configured. |
| AuditEvent | society_id when applicable, actor, action, resource id, timestamp, outcome | Capture access attempts and financial changes without secrets or sensitive content. |

Complaint and notice entities moved to
[002-complaints/spec.md](../002-complaints/spec.md) and
[003-notices/spec.md](../003-notices/spec.md) and are not current-scope implementation records.

## Approved Email Provider

The owner selected Gmail on 2026-12-06. Each society uses its own Gmail account as sender and
authorizes it with an app password. Credentials must be managed as secrets, never committed,
logged, exposed to other societies, or returned in API responses. Authorized administrators
must be able to see delivery failures.

## Approval Gates

Detailed Phase 6 payment and reversal-and-replacement API schemas are specified in
[contracts/api.md](./contracts/api.md) under Billing and Collection. The implemented correction
boundary preserves the original payment snapshot and permits either cancellation or one
same-flat replacement.
