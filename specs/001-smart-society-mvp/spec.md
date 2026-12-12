# Feature Specification: Smart Society First Release

**Feature Branch**: Not created

**Created**: 2026-12-06

**Status**: First-release scope and proposed success targets approved (2026-12-06);
policy-dependent features remain subject to separate approval and clarification. Complaints
and notices were extracted into deferred feature specifications on 2026-12-08 and are not
required for the current implementation.

**Input**: Smart Society multi-tenant housing society management product brief, first-release scope.

## Clarifications

### Session 2026-12-06

- Q: How should a recorded payment be applied to a flat's outstanding invoices? → A: Apply it
  automatically to the oldest due invoices first, keeping any excess as an advance.
- Q: What resident information should other residents see by default in the society directory?
  → A: None; access must be explicitly enabled.
- Q: How should maintenance dues be handled when a flat changes owners during a billing
  period? → A: Keep the full bill and balance on the flat; owners settle between themselves.
- Q: When can a platform administrator view a society's resident or financial records?
  → A: Only with an explicitly assigned society role and the required permissions.
- Q: Where will the first release be offered? → A: India only.
- Q: Must frontend navigation be filtered by permissions? → A: No. Backend authorization
  remains mandatory for every protected operation; unauthorized requests receive clear,
  non-disclosing errors.

## User Scenarios & Testing *(mandatory)*

The outcomes below are acceptance criteria, not test cases. Test-case planning is deferred
under the project constitution.

### User Story 1 - Set Up a Society and Access (Priority: P1)

A platform administrator registers a society, and a society administrator establishes its
structure and assigns access so that people can work within the correct society.

**Why this priority**: Society separation and authorized access are prerequisites for all
other workflows.

**Acceptance Scenarios**:

1. A registered society has a unique identity, profile, address, and financial year.
2. Authorized administrators can maintain buildings, wings, floors, flats, flat types, areas,
   and occupancy, and assign permitted roles to users for that society.
3. A user with access to more than one society can select a society and sees only its
   authorized records; unauthorized access is denied.
4. A platform administrator can view a society's resident or financial records only when
   explicitly assigned a society role with the necessary permissions.

### User Story 2 - Maintain Resident and Flat Records (Priority: P1)

A society administrator maintains owners, tenants, occupants, and their relationships to flats
so the society has an accurate resident directory and ownership register.

**Why this priority**: Accurate relationships underpin billing and resident access.

**Acceptance Scenarios**:

1. An authorized administrator can record multiple owners and residents for a flat, including
   move-in and move-out dates, ownership history, family members, and emergency contacts.
2. An authorized resident can view permitted flat and directory information; other residents'
   directory information is hidden by default until access is explicitly enabled. Privacy
   settings restrict access to personal information and uploaded resident documents.
3. Historical ownership and occupancy relationships remain available after changes.

### User Story 3 - Issue Maintenance Bills (Priority: P1)

A treasurer configures the society's charging rules and issues maintenance invoices so owners
can understand their dues.

**Why this priority**: Maintenance billing is a core society function.

**Acceptance Scenarios**:

1. A treasurer can configure fixed, flat-specific, and area-based charges and additional
   charges, including parking, sinking fund, repair fund, water, penalties, and tax. Separate
   late-payment interest is excluded from the first release.
2. Authorized staff can issue an invoice for a flat or generate invoices for a billing cycle
   in bulk; each invoice identifies its charges, amount, due date, and status.
3. A resident can view and download an invoice, while a repeated billing request does not
   create a duplicate invoice for the same flat and cycle.
4. Ownership changes during a billing period do not split the bill or balance between owners;
   the full amount remains on the flat's account.
5. A treasurer and an authorized flat owner can view the invoice's current penalty as a runtime
   calculation. The penalty is the configured fixed monthly amount multiplied by completed
   missed months after the due date. The system MUST NOT persist projected penalty amounts or
   add unposted penalty invoice lines merely because an invoice is displayed.

### User Story 4 - Record Payments and Review Dues (Priority: P1)

A treasurer records payments and residents review receipts and balances so collections and
outstanding dues are transparent.

**Why this priority**: Recording collections accurately is essential to financial integrity.

**Acceptance Scenarios**:

1. Authorized staff can record cash, cheque, bank transfer, UPI, or other approved payment
   references, including partial and advance payments.
2. Payments are applied to the flat's oldest due outstanding invoices first; excess is held as
   an advance. Allocations update invoice status and balances, and residents can view payment
   history and download receipts for their permitted flats.
3. A repeated submission of the same payment does not create a second collection; corrections
   retain the original record and identify the responsible actor.
4. A payment dated after an invoice's due date is allocated first to that invoice's penalty due
   as of the payment date and then to outstanding original charges under the approved
   oldest-due rules. The system records the actual penalty settlement for audit and adjustment,
   without storing future or currently projected penalty amounts.
5. Cancelling or replacing a payment reverses its penalty settlement as part of the same
   append-only financial adjustment and recalculates the invoice and flat balance from the
   revised payment history.

### Deferred Features

Complaints and notices are no longer part of the current implementation scope:

- Complaints: [002-complaints/spec.md](../002-complaints/spec.md)
- Notices: [003-notices/spec.md](../003-notices/spec.md)

Their records, endpoints, screens, and notification behavior are scheduled separately and must
not be considered missing from the current release.

### User Story 7 - Review Dashboards and Reports (Priority: P2)

Administrators, treasurers, and residents review information appropriate to their roles so they
can act on currently available society and financial records.

**Why this priority**: Summaries and reports make first-release records actionable.

**Acceptance Scenarios**:

1. Society administrators see flat occupancy, resident counts, collection and dues totals,
   pending approvals, and currently available operational summaries.
2. Treasurers see billed and collected amounts, outstanding dues, and a defaulters summary;
   residents see permitted dues and payment history. Complaint and notice summaries remain
   unavailable until their separate deferred features are implemented.
3. Authorized users can filter, sort, paginate, and export current-scope reports for maintenance
   collections, outstanding dues, flat payment history, and occupancy. Complaint-resolution
   reporting moves with the deferred complaints feature.

### Cross-Cutting Acceptance Criteria

1. A user must authenticate before accessing protected functionality. Sign-out ends the active
   session; access to each society and record remains subject to its permissions.
2. Authorized recipients receive in-app notifications for bills and payments. Complaint and
   notice notifications belong to their deferred feature specifications. Email uses the
   society's configured Gmail account, and an authorized administrator can see delivery failures.
3. Access attempts and financial changes are auditable with the actor, action, outcome,
   applicable society, and time, without exposing credentials or unnecessary personal data.
4. Uploads are restricted to the approved file types and size, stored privately, and made
   available only to authorized users. Invalid or unauthorized requests receive clear errors
   without exposing protected content.
5. Records are retained and deleted according to the approved policy. Where required,
   authorized deletion preserves the permitted audit and financial history.
6. On desktop, tablet, and mobile, forms and navigation are accessible. Lists support search
   and sorting; loading, empty, error, and consequential-action
   confirmation states are presented where applicable.
7. Users can select light or dark themes, and validation and notification messages identify
   the outcome or action needed without revealing sensitive information.

### Edge Cases

- An account associated with multiple societies or roles must not gain access to records outside
  the currently authorized society and permissions.
- An unoccupied flat or a mid-cycle occupancy change must use the society's approved billing
  policy. A flat's bill and balance remain on its account despite an ownership change or
  multiple owners; settlement between owners is outside the application.
- Missing charge rules, calculation, or rounding policies must prevent invoice issuance with a
  clear reason; no assumed amount may be recorded.
- A bulk billing operation must identify successful, skipped, and failed flats without duplicating
  existing invoices when retried.
- An overpayment must be recorded as an advance; an invalid, failed, or duplicate payment
  submission must not change balances.
- Financial corrections and cancelled invoices must retain their original history and actor.
- Failed or unauthorized document uploads must not expose their contents.
- Missing data in a dashboard or report must be shown as unavailable or empty, not invented.

## Requirements *(mandatory)*

### Functional Requirements

**Access and society setup**

- **FR-001**: The system MUST authenticate users and permit one user to hold multiple roles
  across one or more societies.
- **FR-002**: The system MUST enforce configurable role and society permissions for every
  read and change, including documents, reports, and exported records. Frontend navigation
  need not be filtered by permissions. A platform administrator MUST NOT view a society's resident
  or financial records without an explicitly assigned society role with the required permissions.
- **FR-003**: A platform administrator MUST be able to register and manage societies, each with
  a unique identifier, profile, address, and financial year.
- **FR-004**: A society administrator MUST be able to manage buildings, wings, floors, flats,
  flat types, flat areas, and occupancy status for their society.
- **FR-005**: The system MUST preserve ownership and occupancy history, including multiple
  owners and residents per flat and effective dates.
- **FR-006**: An authorized administrator MUST be able to add and update resident, tenant,
  family member, emergency contact, and resident document records, and manage resident access
  to the directory according to privacy permissions. Other residents' directory information
  MUST be hidden from residents by default until access is explicitly enabled.

**Maintenance and collections**

- **FR-007**: A treasurer MUST be able to configure billing cycles, due dates, fixed,
  flat-specific, and area-based maintenance rates, and the additional charge types listed in
  User Story 3.
- **FR-008**: Before a billing rule is used, the society MUST specify its applicable rates,
  effective dates, calculation and rounding rules, and penalty and occupancy policies in
  accordance with the approved data model. The system MUST reject issuance when required
  policy is missing. Separate interest is not applied in the first release.
- **FR-009**: Authorized users MUST be able to generate individual and bulk invoices, each
  showing the society, flat, billing period, itemized charges, total, due date, and status.
  At most one active invoice per flat and billing cycle is permitted. A bill and its balance
  remain on the flat's account when ownership changes; the system MUST NOT split them between
  owners.
- **FR-010**: Authorized users MUST be able to record payments by cash, cheque, bank transfer,
  UPI, or another approved mode, with date, amount, mode, payer or flat reference, and any
  available payment reference.
- **FR-011**: The system MUST automatically allocate each payment to the flat's outstanding
  invoices in ascending due-date order, supporting partial payments and retaining excess as an
  advance balance. Advances MUST be applied to newly issued invoices, and allocations within
  invoices MUST follow the approved data model. It MUST calculate each invoice's unpaid
  runtime penalty as of the requested date, apply an authorized payment to that invoice's
  penalty before its original charges, and show invoice balances and total outstanding dues.
- **FR-012**: The system MUST produce downloadable PDF invoices and receipts and expose each
  only to authorized users.
- **FR-013**: Invoice and payment submissions MUST be idempotent on retry, using a distinct
  submission identifier to distinguish a retry from a new payment. Financial corrections and
  cancellations MUST preserve the original record, actor, date, and reason, and update the
  affected balances. A correction or cancellation MUST atomically reverse any associated
  penalty settlement and recalculate runtime penalty and outstanding balances.
- **FR-013A**: Runtime invoice penalty is `configured monthly penalty × completed missed
  months`, after the invoice due date. The late month that begins after the due date counts
  once, including a partial month at the calculation date, while original invoice charges
  remain unsettled. Projected penalty, missed-month count, and calculated-at date MUST be returned to
  authorized treasurers and flat owners but MUST NOT be persisted as a fixed invoice-line amount.
- **FR-013B**: Actual payments settle runtime penalty as of the payment date. The settlement
  amount and its relationship to the payment and invoice MUST be retained for traceability;
  future runtime penalty is displayed as accrued penalty less valid settled penalty, without
  creating a new stored projected amount.

**Deferred communication features**

Complaint and notice requirements moved to
[002-complaints/spec.md](../002-complaints/spec.md) and
[003-notices/spec.md](../003-notices/spec.md).

For the current scope:

- **FR-017**: The system MUST provide in-app notifications for bills and payment confirmations
  to authorized recipients. Email notifications use each society's configured Gmail account;
  delivery failures MUST be visible to an authorized administrator.

**Dashboards and reporting**

- **FR-018**: The system MUST provide role-appropriate dashboard information specified in
  User Story 7, derived from records the user is authorized to see.
- **FR-019**: Authorized users MUST be able to view maintenance collection, outstanding dues,
  flat-wise payment history, and occupancy reports with date-range filtering, sorting,
  pagination, and Excel and PDF export. Complaint-resolution reporting moves with the deferred
  complaints feature.

**Security, records, and usability**

- **FR-020**: Society records MUST be associated with their society, and access attempts and
  financial changes MUST be auditable without exposing sensitive data in logs or error messages.
- **FR-021**: The system MUST validate user input, restrict uploaded files, protect credentials
  and sensitive personal data, and provide clear errors without revealing protected records.
- **FR-022**: The society MUST define approved retention and deletion rules for resident,
  financial, and document records before implementation of those records,
  taking applicable Indian requirements into account. Deletion MUST preserve financial and
  audit history where the approved policy requires it.
- **FR-023**: The application MUST support desktop, tablet, and mobile browsers with accessible
  forms and navigation, searchable and sortable lists, loading, empty and error
  states, and confirmations for consequential actions.
- **FR-024**: Users MUST be able to use light and dark themes. Notifications and validation
  messages MUST identify the outcome or action needed without exposing sensitive data.

### Key Entities *(include if feature involves data)*

- **Society**: Tenant identity, profile, address, financial year, policies, and settings.
- **User and Society Role**: A person's identity and permissions within one or more societies.
- **Building, Wing, Floor, and Flat**: Society premises, flat type, area, and occupancy.
- **Resident, Ownership, and Occupancy**: Person and family details and dated relationships to
  flats, including prior ownership and occupancy.
- **Charge Rule and Invoice**: Effective charging policy and itemized flat charges for a cycle.
- **Payment and Allocation**: Recorded collection, payment details, receipt, and distribution
  to original charges, runtime penalty settlements, or advance balance.
- **Penalty Projection**: Runtime-only calculated value for an invoice, containing missed
  months, monthly rate, accrued penalty, settled penalty, current penalty, and calculation date;
  it is not a persisted invoice line.
- **Document**: Society-associated file, owner, metadata, and permissions.
- **Audit Record**: Actor, society, action, affected record, and time; financial corrections
  also include a reason and link to the original record.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: At least 90% of representative administrators can register a society and add a
  building and flat within 15 minutes without assistance.
- **SC-002**: 100% of invoices in a billing run match the society's approved charge rules
  before release.
- **SC-003**: Every recorded payment in a reconciliation can be traced to its society, amount,
  date, mode, responsible actor, and allocations or advance balance.
- **SC-004**: In a representative access review, 100% of attempted cross-society record access
  without permission is denied, including exports and documents.
- **SC-005**: At least 90% of representative residents can find an invoice and payment history
  within 5 minutes without assistance.
- **SC-006**: At least 90% of representative users can locate their role's current-scope
  dashboard on desktop and mobile browsers without assistance.

## Assumptions

- This specification covers the first release as one product-level feature. Implementation
  will be broken into independently planned modules after specification review.
- The first release is offered in India only; applicable legal and retention requirements
  require review before implementation.
- Initial roles are platform administrator, society administrator, committee member, treasurer,
  resident or owner, tenant, and maintenance staff. A user's permissions are assigned per
  society; the initial defaults and delegation rules are recorded in the API contract.
- Billing and payment recording are in scope; live online payment processing is deferred.
  UPI and bank transfer entries represent payments recorded by authorized staff.
- Societies provide charge rates before issuing bills. The owner-approved calculation,
  allocation, indefinite retention, and legally required deletion policies are recorded in
  the data model.
- Email notification delivery uses each society's Gmail account and app password. SMS,
  WhatsApp, and web push are later-phase channels.
- Expenses, visitor and delivery management, facility booking, parking allocation and vehicle
  registers, vendor and staff administration, meetings, polls, general document management,
  asset management, subscriptions, and their related dashboards and reports are later-phase
  capabilities. Parking charges may still be configured and billed in the first release.
- Pending approvals in the administrator dashboard refer only to approvals introduced by
  first-release workflows; if none exist, the dashboard displays an empty state.
- Complaints and notices are independent deferred features and are governed by their extracted
  specifications rather than this implementation scope.
- The project owner approved the first-release scope, proposed success targets, and initial
  role matrix on 2026-12-06. Other outstanding policies require separate approval.
- The owner approved runtime fixed-per-missed-month penalty calculation and payment-adjustment
  behavior on 2026-12-10. Projected penalty is not stored; actual penalty settlement and
  reversal remain traceable financial records.

## Outstanding Decisions

- Schedule implementation of the approved runtime penalty projection and payment-adjustment
  design; correction and cancellation request details are already specified in the API contract.
- Specify document access beyond the approved initial role matrix and the authorized
  process for legally required deletion before implementing those workflows.
- Verify the success criteria after the relevant features are implemented; their targets
  are not evidence that the outcomes have already been achieved.
