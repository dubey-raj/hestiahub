---
description: "Implementation tasks for UPI invoice payments"
---

# Tasks: UPI Invoice Payments

**Input**: Design documents in `specs/005-upi-invoice-payments/`

**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/`, and `quickstart.md`

**Testing**: No test tasks are included. Tests were not requested, and the project constitution defers creating test cases to a separately approved phase. Use the builds and manual scenarios in `quickstart.md`.

**Organization**: Tasks are grouped by user story. US2 depends on the persisted invoice request/reference model delivered in US1.

## Phase 1: Setup

**Purpose**: Project initialization.

No additional project initialization is needed; the .NET solution, React application, EF migration setup, authorization, and payment ledger already exist. The QRCoder dependency is feature-specific and is added in US1.

## Phase 2: Foundational

**Purpose**: Shared prerequisites that block user stories.

No separate shared foundation tasks are required. The request model is first needed by US1 and is implemented there; US2 follows it.

## Phase 3: User Story 1 - Pay an invoice using UPI (Priority: P1) - MVP

**Goal**: Give an authorized FlatOwner a stable, invoice-specific Pay Now link and scannable QR using the society's configured VPA and exact outstanding balance, without changing financial state.

**Independent Test**: As a FlatOwner, open an eligible unpaid invoice with a configured VPA. Verify the Pay Now link, UI QR, and downloaded-PDF QR encode the same VPA, INR amount to two decimals, and request reference; repeat the request without changing balance/VPA and verify the reference is unchanged and no payment was recorded. Verify ineligible invoices and missing/invalid VPA show no payment action while invoice access remains available.

### Implementation

- [X] T001 [P] [US1] Add QRCoder 1.9.0 as a package reference in `backend/SmartSociety.Infrastructure/SmartSociety.Infrastructure.csproj`.
- [X] T002 [P] [US1] Add the `InvoicePaymentRequest` entity, society-scoped EF mapping, current-request filtered unique index, and EF migration in `backend/SmartSociety.Domain/Billing/InvoicePaymentRequest.cs`, `backend/SmartSociety.Infrastructure/Persistence/SocietyDbContext.cs`, and `backend/SmartSociety.Infrastructure/Persistence/Migrations/`; follow the canonical definitions in [data-model.md](./data-model.md) for `InvoicePaymentRequest.Id`, `InvoicePaymentRequest.SocietyId`, `InvoicePaymentRequest.InvoiceId`, `InvoicePaymentRequest.Reference`, `InvoicePaymentRequest.Amount`, `InvoicePaymentRequest.Currency`, `InvoicePaymentRequest.RecipientVpa`, `InvoicePaymentRequest.IsCurrent`, `InvoicePaymentRequest.CreatedAt`, and `InvoicePaymentRequest.SupersededAt`.
- [X] T003 [P] [US1] Define request/response records and `IInvoicePaymentRequestService` operations for idempotent current-request creation and reference lookup in `backend/SmartSociety.Application/Billing/InvoicePaymentRequests.cs`, matching `contracts/invoice-payments-api.md`.
- [X] T004 [US1] Implement `InvoicePaymentRequestService` in `backend/SmartSociety.Infrastructure/Billing/InvoicePaymentRequestService.cs` to resolve exact outstanding amount and society VPA, validate configuration, serialize the `upi://pay` URI, generate its SVG with QRCoder, and persist/supersede request versions safely under concurrent calls.
- [X] T005 [P] [US1] Register `IInvoicePaymentRequestService` and its Infrastructure implementation in `backend/SmartSociety.Api/Program.cs`; read society VPAs from `Payments:Upi:Societies:{societyId}:Vpa` without adding real VPA values to committed settings.
- [X] T006 [P] [US1] Add `PUT /api/v1/societies/{societyId}/invoices/{invoiceId}/upi-payment-request` to `backend/SmartSociety.Api/Billing/InvoiceEndpoints.cs`, enforcing existing invoice-read authorization, auditing access, returning the contract's available/unavailable response, and leaving invoice balance unchanged.
- [X] T007 [P] [US1] Update `backend/SmartSociety.Infrastructure/Billing/InvoiceService.cs` to obtain the current request before PDF serialization, and update `backend/SmartSociety.Infrastructure/Documents/SocietyDocumentPdf.cs` to render its QR modules as printable vector marks; omit the QR when payment is unavailable while preserving the existing PDF.
- [X] T008 [US1] Add Pay Now and a QR presentation to eligible invoice rows in `front-end/src/features/billing/InvoicesPage.tsx`; call the request endpoint, use the same returned URI for the link and QR, and surface request errors without hiding invoice/PDF access.

**Checkpoint**: The owner link and both QR renderings work for eligible invoices; repeated request creation is stable and has no financial effect.

## Phase 4: User Story 2 - Reconcile UPI payments against a bank statement (Priority: P2)

**Goal**: Let an authorized Treasurer resolve current or superseded references and record verified statement transactions once, against the referenced invoice, with auditable partial-payment and credit behavior.

**Independent Test**: After US1 creates requests, use the Treasurer UI to look up a current and a superseded reference. Record a partial transfer, a distinct second transfer under the same request reference, and an overpayment; verify invoice allocation, duplicate-bank-ID rejection, flat credit, oldest-due-first credit application, and denial of reconciliation access to a FlatOwner.

### Implementation

- [X] T009 [US2] Add reconciliation request/result records and the reconciliation operation to `IPaymentService` in `backend/SmartSociety.Application/Payments/PaymentService.cs`, matching the request and response shapes in `contracts/invoice-payments-api.md`.
- [X] T010 [P] [US2] Implement the verified UPI reconciliation path in `backend/SmartSociety.Infrastructure/Payments/PaymentService.cs`: resolve the request (including superseded versions), target its invoice, reject reused bank transaction IDs, record partial payments, credit excess through the existing advance ledger, apply credit oldest-due-first, and stage audit history in the same transaction. Use the canonical definitions in [data-model.md](./data-model.md) for `Payment.SocietyId`, `Payment.FlatId`, `Payment.PaymentDate`, `Payment.Amount`, `Payment.Currency`, `Payment.Mode`, `Payment.PayerReference`, `Payment.ExternalReference`, `Payment.CreatedBy`, and `Payment.CreatedAt`.
- [X] T011 [P] [US2] Add Treasurer-authorized `GET /upi-payment-requests/{reference}` and `POST /payment-reconciliations` routes to `backend/SmartSociety.Api/Payments/PaymentEndpoints.cs`; return the original request snapshot/current invoice balance, surface unknown references and duplicate bank IDs, and record access/audit outcomes.
- [X] T012 [P] [US2] Add reference lookup and verified statement-entry controls to `front-end/src/features/payments/PaymentsPage.tsx`, showing them only for users permitted to record payments and refreshing payment/balance views after successful reconciliation.

**Checkpoint**: Treasurer reconciliation supports current and stale references, distinct partial transfers, deduplication, and overpayment credits; FlatOwners cannot invoke reconciliation.

## Phase 5: Polish and Cross-Cutting Validation

**Purpose**: Verify the integrated feature against the approved contract and validation guide.

- [ ] T013 Run the backend and frontend builds and execute the owner, PDF QR, authorization, duplicate, partial-payment, superseded-reference, and overpayment scenarios in `specs/005-upi-invoice-payments/quickstart.md`; update that guide only to reflect verified behavior.

## Dependencies and Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No additional work; existing solution scaffolding is reused.
- **Foundational (Phase 2)**: No separate work; request persistence is introduced in US1.
- **US1 (Phase 3)**: Can begin immediately after setup. Complete T001-T003 before T004; T005-T007 can proceed in parallel after T004; T008 integrates the API and PDF behavior.
- **US2 (Phase 4)**: Depends on US1's request entity, reference service, and migration. Complete T009 before T010-T012; T010-T012 can then proceed in parallel against the documented contract.
- **Polish (Phase 5)**: Depends on both stories being integrated.

### User Story Dependencies

- **US1 (P1)**: No dependency on another feature story; delivers the MVP.
- **US2 (P2)**: Depends on US1 to create and preserve invoice payment references.

### Parallel Opportunities

- T001, T002, and T003 edit separate files and can start in parallel.
- After T004, T005, T006, and T007 edit separate registration, endpoint, and PDF files and can proceed in parallel.
- After T009, T010, T011, and T012 work in separate backend service, API, and frontend files and can proceed in parallel against the fixed contract.

## Parallel Examples

### User Story 1

```text
Task: Add QRCoder to backend/SmartSociety.Infrastructure/SmartSociety.Infrastructure.csproj (T001)
Task: Add InvoicePaymentRequest entity, EF mapping, and migration (T002)
Task: Define request contracts in backend/SmartSociety.Application/Billing/InvoicePaymentRequests.cs (T003)
```

After T004 establishes the request service, parallelize:

```text
Task: Register the request service in backend/SmartSociety.Api/Program.cs (T005)
Task: Add the request endpoint in backend/SmartSociety.Api/Billing/InvoiceEndpoints.cs (T006)
Task: Render the request QR in backend/SmartSociety.Infrastructure/Billing/InvoiceService.cs and backend/SmartSociety.Infrastructure/Documents/SocietyDocumentPdf.cs (T007)
```

### User Story 2

After T009 defines the application contract:

```text
Task: Implement reconciliation in backend/SmartSociety.Infrastructure/Payments/PaymentService.cs (T010)
Task: Add reconciliation routes in backend/SmartSociety.Api/Payments/PaymentEndpoints.cs (T011)
Task: Add Treasurer reconciliation UI in front-end/src/features/payments/PaymentsPage.tsx (T012)
```

## Implementation Strategy

### MVP First

1. Complete US1 to provide invoice-specific payment links and matching UI/PDF QR codes.
2. Stop and validate US1 using its independent criteria before starting reconciliation.
3. Implement US2 after request persistence is stable.
4. Run the final quickstart and both application builds.

### Incremental Delivery

1. Existing project setup requires no new scaffolding.
2. Deliver US1 as the MVP without recording or implying that a link visit is payment.
3. Deliver US2 as a separate increment using the persisted references and existing financial ledger.
4. Validate integrated authorization, history, and credit behavior in the final phase.
