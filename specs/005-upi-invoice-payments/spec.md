# Feature Specification: UPI Invoice Payments

**Feature Branch**: Not created

**Created**: 2026-12-12

**Status**: Draft

**Input**: User description: "I want to do payment by UPI, a pay now link should be available to flat owners on their invoice. UPI account details will be provided by configuration in appsettings. UPI VPA link should be generated with amount and vpa account and unique transaction id which will be later used for reconciliation of payment by statement of bank account. Invoice will have QR code to be scanned by UPI app."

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
2. **Given** a statement entry matches an invoice reference and amount, **When** an authorized Treasurer records the verified payment, **Then** the payment is recorded against that invoice with its statement date and reference, and the invoice balance is updated.
3. **Given** a statement entry has no match, a duplicate reference, or an amount that differs from the outstanding amount, **When** reconciliation is attempted, **Then** the discrepancy is surfaced and the invoice is not incorrectly marked paid.
4. **Given** an invoice payment has been recorded, **When** another statement entry is matched to the same payment reference, **Then** the existing payment is identified and is not recorded a second time.

### Edge Cases

- The receiving VPA is missing or invalid; payment actions must not imply that payment is available.
- The invoice has no outstanding balance, is cancelled, or changes after its payment request was created.
- The owner opens the link more than once or scans the QR more than once; the same active invoice payment request must retain its reference and amount while those values remain unchanged.
- The invoice outstanding amount changes; a stale request must not represent a different amount as though it were current.
- A statement entry's reference is absent, duplicated, already reconciled, or does not match the invoice amount.
- A UPI app is unavailable or cannot open the payment request; the invoice and its amount remain accessible, and the payment is not recorded as complete.
- A payment request is initiated but funds do not appear in the bank statement; the invoice remains unpaid until verified and recorded by an authorized user.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST offer a Pay Now action on an eligible unpaid invoice to its authorized FlatOwner.
- **FR-002**: The system MUST use the configured receiving UPI VPA when preparing an invoice payment request.
- **FR-003**: A payment request MUST specify the invoice's current outstanding amount and a unique transaction reference associated with that invoice.
- **FR-004**: The payment reference and amount MUST remain consistent between the Pay Now link, invoice QR code, and any repeated view of the same active request while the invoice balance is unchanged.
- **FR-005**: The invoice MUST display a QR code that a compatible UPI app can scan to open the payment request with the same recipient, amount, and reference as the Pay Now link.
- **FR-006**: The Pay Now action and QR code MUST NOT be offered for invoices that are paid, cancelled, or have no outstanding balance.
- **FR-007**: If the receiving VPA is unavailable or invalid, the system MUST NOT present a payment request that could direct funds incorrectly and MUST leave the invoice's existing viewing and download behavior available.
- **FR-008**: Creating or opening a payment request MUST NOT mark an invoice paid or change its balance.
- **FR-009**: An authorized Treasurer MUST be able to identify an invoice by its payment reference and record a verified matching bank statement payment against it.
- **FR-010**: A recorded reconciliation MUST retain the invoice association, payment amount, statement date, statement reference, and responsible user for financial history.
- **FR-011**: The system MUST prevent a payment from being recorded more than once against the same payment reference.
- **FR-012**: The system MUST surface unmatched, duplicate, or amount-mismatched statement entries for review and MUST NOT settle the invoice from those entries without an authorized correction.
- **FR-013**: Access to payment details and reconciliation actions MUST follow existing society- and role-based authorization; FlatOwners MUST NOT access Treasurer reconciliation actions.

### Key Entities

- **Invoice payment request**: A request to pay an invoice's outstanding amount; associates the invoice with its receiving VPA, unique reference, and active amount.
- **Payment reference**: A unique identifier carried by the payment request and used to find the corresponding invoice during statement reconciliation.
- **Bank statement entry**: A statement transaction presented for reconciliation, including its date, amount, and reference.
- **Reconciled payment**: A verified statement entry recorded against an invoice, including the responsible user and reconciliation history.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: In all reviewed eligible invoices, the Pay Now link and QR code open a UPI request with the configured recipient, exact outstanding amount, and matching invoice reference.
- **SC-002**: 100% of generated active payment references are unique and resolve to exactly one invoice.
- **SC-003**: In a usability review, at least 90% of FlatOwners can find the payment link or scan the invoice QR and reach a correctly prefilled UPI request without assistance.
- **SC-004**: 100% of reviewed payment requests leave the invoice unpaid until an authorized Treasurer records a verified payment.
- **SC-005**: In reconciliation scenarios, all matching statement entries can be associated with the correct invoice, and unmatched, duplicate, or amount-mismatched entries do not cause an incorrect settlement.
- **SC-006**: 100% of recorded reconciliations retain the invoice, amount, statement date and reference, and responsible user for later review.

## Assumptions

- One receiving VPA is configured for the society through application configuration; the VPA is not supplied by an individual FlatOwner.
- A payment request covers the invoice's full current outstanding balance; partial payments through the generated request are not included.
- An invoice has one active payment reference while its outstanding amount remains unchanged. If the balance changes, a new request reflects the new balance and the earlier request is no longer treated as current.
- The UPI app and bank execute payment outside the society application. Opening a link or scanning a QR code is not proof of payment.
- A Treasurer verifies statement information and records reconciliation in the application. Direct bank connectivity and statement-file import are outside this feature.
- Existing invoice access, authorization, download, and payment-history behavior remains in place except where this feature adds the payment request and verified reconciliation details.
- Payment records and corrections follow the project's financial-history and authorization principles.
