# Implementation Plan: UPI Invoice Payments

**Branch**: `005-upi-invoice-payments` | **Date**: 2026-12-12 | **Spec**: [spec.md](./spec.md)

## Summary

Add a society-configured UPI payment request to eligible invoices, render the same request as a QR code in the invoice UI and PDF, and provide Treasurer-only reference lookup and bank-statement reconciliation. Persist each request version so superseded references remain resolvable. Record verified transfers through the existing payment and allocation ledger, using its advance-credit ledger for overpayments and oldest-due-first credit application. No payment is considered complete until a Treasurer records a verified statement entry.

## Technical Context

**Language/Version**: C# / .NET 10; TypeScript / React 19  
**Primary Dependencies**: ASP.NET Core minimal APIs, EF Core/Npgsql, MUI; QRCoder 1.9.0 for self-hosted QR generation  
**Storage**: PostgreSQL; EF Core migrations in `backend/SmartSociety.Infrastructure/Persistence/Migrations`  
**Testing**: Backend and frontend build checks plus the manual end-to-end scenarios in [quickstart.md](./quickstart.md). No backend test project currently exists; the constitution defers creating test cases until a separately approved phase.  
**Target Platform**: ASP.NET Core web API and browser UI, with external UPI apps opening the payment URI  
**Project Type**: Full-stack web application  
**Performance Goals**: Not specified; performance NFRs are excluded as requested.  
**Constraints**: INR amounts retain paise precision; one receiving VPA per society; no PSP or bank integration; statement verification and reconciliation are performed by an authorized Treasurer; invoice access and financial changes remain server-authorized and auditable.  
**Scale/Scope**: Society-scoped requests and reconciliation, extending existing invoice, payment, and advance records.

## Constitution Check

| Principle | Plan decision | Gate |
|---|---|---|
| Society-Centered Records | Persist every request version with society, invoice, VPA snapshot, amount, reference, and lifecycle timestamps. Reconciliation resolves within the authenticated society. | PASS |
| Financial Integrity | A request never changes invoice balance. Only a verified Treasurer submission creates a payment, invoice allocation, or advance-credit movement, in a database transaction. Preserve the existing correction history. | PASS |
| Accountable Asset Management | No asset records are involved. | PASS |
| Privacy and Access Control | Apply existing society authorization to every API route; FlatOwners can request their invoice payment details but cannot reconcile. Do not log UPI URIs or bank transaction details. Preserve financial records under the same lifecycle as existing financial records; introduce no UPI-specific deletion. | PASS |
| Simplicity and Maintainability | Reuse `Payment`, `PaymentAllocation`, `AdvanceBalance`, `AdvanceMovement`, audit, and invoice authorization patterns. Generate QR codes locally rather than using a third-party service. Document the API and UI behavior. | PASS |
| Technology and Constraints | Keep React and .NET 10. Add QRCoder to Infrastructure for SVG and PDF-compatible vector QR rendering. | PASS |

No separate payment, credit, or statement-import ledger is introduced. Direct bank connectivity and statement-file import remain out of scope. The user requested that NFR questions be ignored; no performance or availability targets are added. Retention follows the existing financial-record lifecycle, with no feature-specific cleanup.

## Project Structure

### Documentation (this feature)

```text
specs/005-upi-invoice-payments/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
└── contracts/
    └── invoice-payments-api.md
```

### Source Code (repository root)

```text
backend/
├── SmartSociety.Domain/
│   ├── Billing/
│   └── Payments/
├── SmartSociety.Application/
│   ├── Billing/
│   └── Payments/
├── SmartSociety.Infrastructure/
│   ├── Billing/
│   ├── Documents/
│   ├── Payments/
│   └── Persistence/
│       └── Migrations/
└── SmartSociety.Api/
    ├── Billing/
    └── Payments/

front-end/src/features/billing/
```

**Structure Decision**: Extend the existing layered .NET solution and invoice UI. Put the request entity with billing domain records, request and reconciliation contracts/services in the existing application and infrastructure layers, HTTP routes beside current billing/payment endpoints, and UI controls in the billing invoice feature.

## Design Decisions

1. Use a persisted `InvoicePaymentRequest` version for each unique `(society, invoice, amount, recipient VPA)` state. Repeated requests for an unchanged state return the same reference. A balance or configured VPA change supersedes the current version without deleting it; paid, cancelled, or zero-balance invoices have no current request.
2. Configure VPA by society under `Payments:Upi:Societies:{societyId}:Vpa`. Missing or invalid configuration disables Pay Now/QR but does not affect invoice viewing or PDF download.
3. Generate an encoded `upi://pay` URI from the request snapshot, with recipient, exact INR amount, request reference, and invoice description. Use the same URI for the link and QR. QRCoder produces a self-hosted SVG for the UI; the PDF endpoint obtains the current request before serialization and the existing PDF serializer renders the same QR modules as vector marks. If VPA configuration is absent or invalid, the PDF endpoint still returns the normal invoice without a payment QR.
4. Resolve current and superseded references to their immutable request snapshot. Reconciliation accepts distinct bank transaction IDs for one request reference. Reuse `Payment.PayerReference` for the invoice request reference and `Payment.ExternalReference` for the bank transaction ID, backed by the existing society-scoped uniqueness constraint.
5. Add a reconciliation path to the payment service that targets the referenced invoice first, then records any excess in the existing flat advance ledger. Use the existing advance allocator to apply available credit to unpaid invoices in oldest-due-first order.
6. Require the existing invoice-read authorization for owner payment details and Treasurer authorization for reference lookup and reconciliation. Record the responsible actor in the payment and audit trail.

## Complexity Tracking

No constitution exceptions or additional architectural layers are planned.
