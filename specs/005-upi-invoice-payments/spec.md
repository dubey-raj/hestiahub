# Feature Specification: UPI Invoice Payments

**Feature Branch**: Not created

**Created**: 2026-12-12

**Status**: Draft

**Input**: User description: "I want to do payment by UPI, a pay now link should be available to flat owners on their invoice. UPI account details will be provided by configuration in appsettings. UPI VPA link should be generated with amount and vpa account and unique transaction id which will be later used for reconciliation of payment by statement of bank account. Invoice will have QR code to be scanned by UPI app."

## Clarifications

### Session 2026-12-12

- Q: Should the configured receiving UPI account be shared across the whole application or configured separately for each society? → A: Configure one receiving VPA per society.
- Q: If a verified UPI statement entry is less than the invoice’s outstanding balance, may the Treasurer record it as a partial payment while leaving the invoice unpaid? → A: Yes; record verified partial payments and leave the remaining balance outstanding.
- Q: If an invoice is paid through multiple partial transfers using the same UPI payment reference, should each transfer be identified and deduplicated by its own bank transaction ID? → A: Allow multiple transfers under the invoice reference and deduplicate each by its bank transaction ID.
- Q: If a verified transfer is greater than the invoice’s remaining balance, should this feature record the excess as a resident credit or leave the entry as a discrepancy for manual correction? → A: Record the excess as a resident credit.
- Q: When a verified UPI transfer overpays an invoice, should the excess credit belong to the invoiced flat’s account or to the individual payer? → A: Credit the invoiced flat’s account.
- Q: If a payment arrives using an older UPI request after the invoice balance changes, should the old payment reference still be accepted for reconciliation? → A: Keep old references available for reconciliation, but no longer show their requests as current.
- Q: After an overpayment is recorded as credit for a flat, should that credit automatically reduce a future invoice or require a Treasurer to apply it? → A: Automatically apply available credit to unpaid invoices for that flat in oldest-due-first order.
- Q: What currency and precision should UPI requests, statement payments, and resident credits use? → A: INR to two decimal places (paise), using the invoice’s exact outstanding amount without further rounding.
- Q: If the flat has multiple unpaid invoices when credit is available, which invoice should receive the credit first? → A: Apply credit to the oldest-due unpaid invoice first, then continue in due-date order.
- Q: How long should reconciliation records and resident credits be retained? → A: Same as other society financial records.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Pay an invoice using UPI (Priority: P1)

As a FlatOwner, I can open an unpaid invoice and use a payment link or scan its QR code to pay the displayed outstanding amount to the society's configured UPI account.

**Why this priority**: This is the primary user value: owners can pay from the invoice without manually entering payment details.

**Independent Test**: Open an unpaid invoice as a FlatOwner, follow its payment link or scan its QR code with a UPI app, and verify that both present the same configured recipient, outstanding amount, and invoice-specific reference.

**Acceptance Scenarios**:

1. **Given** a FlatOwner is viewing an unpaid invoice and a valid receiving VPA is configured, **When** the owner selects Pay Now, **Then** a compatible UPI app can open a request for the invoice's outstanding amount with the configured recipient and a unique reference.
2. **Given** an unpaid invoice is displayed or downloaded, **When** the owner scans its QR code with a compatible UPI app, **Then** the app receives the same recipient, amount, and reference as the Pay Now link.
3. **Given** an invoice is paid, cancelled, or has no outstanding balance, **When** the owner views it, **Then** no active Pay Now action or payment QR is offered.
4. **Given** the receiving VPA is not configured, **When** an owner views an invoice, **Then** no unusable payment link or QR is shown and the invoice remains available through its existing flow.

### User Story 2 - Reconcile UPI payments against a bank statement (Priority: P2)

As an authorized Treasurer, I can use the unique reference on a UPI payment to match a bank statement entry to its invoice and record the payment, so that the invoice is settled only after the funds are verified.

**Why this priority**: Reliable reconciliation preserves accurate society financial records and prevents a payment request from being mistaken for a completed payment.

**Independent Test**: Use a sample statement entry containing a payment reference to find its invoice, confirm the entry's amount, and record the verified payment; confirm the invoice reflects the recorded payment and retains its history.

**Acceptance Scenarios**:

1. **Given** a Treasurer has a bank statement entry with a payment reference, **When** they look up that reference, **Then** the matching invoice and requested amount are identifiable.
2. **Given** a statement entry matches an invoice reference and its amount is no greater than the outstanding balance, **When** an authorized Treasurer records the verified payment, **Then** the payment is recorded against that invoice with its statement date and reference, the balance is reduced, and the invoice remains unpaid if a balance remains.
3. **Given** a statement entry has no match, a duplicate bank transaction ID, or cannot otherwise be verified, **When** reconciliation is attempted, **Then** the discrepancy is surfaced and the invoice is not settled without an authorized correction.
4. **Given** an invoice payment has been recorded, **When** another statement entry has the same bank transaction ID, **Then** the existing payment is identified and is not recorded a second time; distinct bank transaction IDs with the same invoice payment reference may be recorded as separate verified payments.
5. **Given** a verified statement entry exceeds the invoice's outstanding balance, **When** an authorized Treasurer records it, **Then** the invoice is settled and the excess is credited to the invoiced flat's account.
6. **Given** a flat has available resident credit and multiple unpaid invoices, **When** the credit is applied, **Then** it reduces the oldest-due invoice first and continues in due-date order, with any remainder staying available for a later invoice.

### Edge Cases

- The receiving VPA is missing or invalid; payment actions must not imply that payment is available.
- The invoice has no outstanding balance, is cancelled, or changes after its payment request was created.
- The owner opens the link more than once or scans the QR more than once; the same active invoice payment request must retain its reference and amount while those values remain unchanged.
- The invoice outstanding amount changes; a newer request reflects the new balance and a stale request is no longer shown as current. Superseded references remain available for reconciling transfers already made. If a verified transfer exceeds the remaining balance, the excess is recorded as a resident credit.
- A statement entry's invoice payment reference is absent or unmatched, its bank transaction ID is duplicated or already reconciled, or its amount cannot otherwise be verified.
- A UPI app is unavailable or cannot open the payment request; the invoice and its amount remain accessible, and the payment is not recorded as complete.
- A payment request is initiated but funds do not appear in the bank statement; the invoice remains unpaid until verified and recorded by an authorized user.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST offer a Pay Now action on an eligible unpaid invoice to its authorized FlatOwner.
- **FR-002**: The system MUST use the receiving UPI VPA configured for the invoice's society when preparing an invoice payment request.
- **FR-003**: A payment request MUST specify the invoice's exact current outstanding amount in INR to two decimal places, without further rounding, and a unique transaction reference associated with that invoice.
- **FR-004**: The payment reference and amount MUST remain consistent between the Pay Now link, invoice QR code, and any repeated view of the same active request while the invoice balance is unchanged.
- **FR-005**: The invoice MUST display a QR code that a compatible UPI app can scan to open the payment request with the same recipient, amount, and reference as the Pay Now link.
- **FR-006**: The Pay Now action and QR code MUST NOT be offered for invoices that are paid, cancelled, or have no outstanding balance.
- **FR-007**: If the receiving VPA is unavailable or invalid, the system MUST NOT present a payment request that could direct funds incorrectly and MUST leave the invoice's existing viewing and download behavior available.
- **FR-008**: Creating or opening a payment request MUST NOT mark an invoice paid or change its balance.
- **FR-009**: An authorized Treasurer MUST be able to identify an invoice by its current or superseded payment reference and record a verified matching bank statement payment against it.
- **FR-010**: A recorded reconciliation MUST retain the invoice association, payment amount in INR to two decimal places, statement date, invoice payment reference, bank transaction ID, and responsible user for financial history.
- **FR-011**: The system MUST prevent a bank transaction ID from being recorded as a payment more than once for the same society, while permitting distinct bank transaction IDs to be reconciled against the same invoice payment reference; any amount exceeding the outstanding balance MUST be handled as a resident credit under FR-012.
- **FR-012**: The system MUST surface unmatched statement entries, duplicate bank transaction IDs, and other unverified amount mismatches for review. An authorized Treasurer MUST be able to record a verified statement amount below the outstanding balance as a partial payment, reducing the balance without settling the invoice. For a verified amount greater than the outstanding balance, the system MUST settle the invoice and record the excess as a credit to the invoiced flat's account.
- **FR-013**: Access to payment details and reconciliation actions MUST follow existing society- and role-based authorization; FlatOwners MUST NOT access Treasurer reconciliation actions.
- **FR-014**: Available resident credit MUST be automatically applied to unpaid invoices for the same flat in oldest-due-first order, up to each invoice's outstanding balance; any unused amount MUST remain as credit for later invoices.
- **FR-015**: Payment references, bank transaction IDs, reconciliation records, and resident credits MUST follow the same retention and deletion rules as other society financial records.

### Key Entities

- **Invoice payment request**: A request to pay an invoice's outstanding amount; associates the invoice with its receiving VPA, unique reference, and active amount.
- **Payment reference**: A unique identifier carried by the invoice payment request and used to find the corresponding invoice during statement reconciliation; it may appear on multiple statement entries for separate transfers.
- **Bank statement entry**: A statement transaction presented for reconciliation, including its bank transaction ID, date, amount, and invoice payment reference.
- **Reconciled payment**: A verified statement entry recorded against an invoice, including its bank transaction ID, responsible user, and reconciliation history.
- **Resident credit**: The verified amount of a reconciled payment that exceeds the invoice's outstanding balance, credited to the invoiced flat's account, automatically applied to its unpaid invoices in oldest-due-first order, and traceable to the invoice and bank transaction.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: In all reviewed eligible invoices, the Pay Now link and QR code open a UPI request with the configured recipient, exact outstanding amount in INR to two decimal places, and matching invoice reference.
- **SC-002**: 100% of generated active payment references are unique and resolve to exactly one invoice.
- **SC-003**: In a usability review, at least 90% of FlatOwners can find the payment link or scan the invoice QR and reach a correctly prefilled UPI request without assistance.
- **SC-004**: 100% of reviewed payment requests leave the invoice unpaid until an authorized Treasurer records a verified payment.
- **SC-005**: In reconciliation scenarios, all matching statement entries can be associated with the correct invoice, and unmatched, duplicate, or amount-mismatched entries do not cause an incorrect settlement.
- **SC-006**: 100% of recorded reconciliations retain the invoice, amount, statement date, invoice payment reference, bank transaction ID, and responsible user for later review.
- **SC-007**: 100% of verified overpayments settle the invoice and retain the excess as a credit to the invoiced flat's account, traceable to the reconciled payment.
- **SC-008**: 100% of available resident credits are automatically applied to unpaid invoices for the same flat in oldest-due-first order, with any unused balance retained for later invoices.
- **SC-009**: All payment references, reconciliation records, and resident credits follow the same retention and deletion lifecycle as other society financial records.

## Assumptions

- Each society has its own receiving VPA configured through application configuration; the VPA is not supplied by an individual FlatOwner.
- A payment request covers the invoice's full current outstanding balance; partial payments through the generated request are not included.
- An invoice has one active payment reference while its outstanding amount remains unchanged. If the balance changes, a new request reflects the new balance; earlier references remain available for reconciliation but are no longer treated as current payment requests.
- Resident credit is automatically applied to unpaid invoices for the same flat in oldest-due-first order; any remaining balance stays available for later invoices.
- Payment records and resident credits follow the existing retention and deletion rules for society financial records.
- The UPI app and bank execute payment outside the society application. Opening a link or scanning a QR code is not proof of payment.
- A Treasurer verifies statement information and records reconciliation in the application. Direct bank connectivity and statement-file import are outside this feature.
- Existing invoice access, authorization, download, and payment-history behavior remains in place except where this feature adds the payment request and verified reconciliation details.
- Payment records and corrections follow the project's financial-history and authorization principles.
