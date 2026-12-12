# Data Model: UPI Invoice Payments

## Existing records reused

### Invoice

The request is associated with the existing society-scoped invoice and flat. Its payable balance is calculated using the same invoice and penalty calculation used by invoice detail/PDF views. A request is available only while the invoice is not cancelled and has a positive outstanding balance.

### Payment

Create one existing `Payment` for each verified statement transaction:

| Field | Reconciliation value |
|---|---|
| `SocietyId`, `FlatId` | Society and flat resolved from the payment request |
| `PaymentDate` | Statement date |
| `Amount`, `Currency` | Verified amount and `INR`, with paise precision |
| `Mode` | `UPI` |
| `PayerReference` | Invoice payment request reference |
| `ExternalReference` | Bank transaction ID |
| `CreatedBy`, `CreatedAt` | Treasurer actor and reconciliation timestamp |

The existing society-scoped unique index on non-null `ExternalReference` prevents duplicate bank transaction IDs. Distinct external references may use the same request reference.

### PaymentAllocation and advance credit

Allocate the verified payment to the invoice identified by the request reference. If it exceeds that invoice's remaining payable amount, record the excess through the existing `AdvanceBalance` and `AdvanceMovement` records for the same flat. Apply available credit to eligible unpaid invoices in oldest-due-first order using the existing allocation history. Do not create a parallel UPI credit ledger.

## New record: InvoicePaymentRequest

One immutable historical row per request version.

| Field | Type / rule | Purpose |
|---|---|---|
| `Id` | UUID primary key | Stable request identity |
| `SocietyId` | UUID, required | Tenant boundary |
| `InvoiceId` | UUID, required; composite FK with society | Invoice association |
| `Reference` | Required unique string within a society | UPI transaction reference; lookup key |
| `Amount` | Decimal, required, greater than zero, two fractional digits | Exact outstanding amount at request creation |
| `Currency` | Required; `INR` | Explicit currency snapshot |
| `RecipientVpa` | Required snapshot | Identifies the VPA encoded when the request was made |
| `IsCurrent` | Boolean, required | Whether owners should be shown this request |
| `CreatedAt` | Timestamp with time zone, required | Historical request creation time |
| `SupersededAt` | Nullable timestamp with time zone | When a newer request replaced this one |

### Request invariants and lifecycle

- A society/reference pair identifies exactly one request and one invoice.
- At most one request per society/invoice is current; enforce this with a filtered unique index.
- Repeated creation for an unchanged invoice balance and configured VPA returns the existing current row and reference.
- A changed outstanding amount or receiving VPA supersedes the current row and creates a new row/reference. Existing rows remain searchable for reconciliation.
- A paid, cancelled, or zero-balance invoice has no current request. Its historical requests are retained.
- The request URI and QR payload are derived from the stored snapshot; do not persist a generated image or duplicate financial totals.

## Reconciliation validation and state changes

1. Resolve the request reference within the authenticated society, including superseded references.
2. Verify the referenced invoice and flat still belong to that society. A Treasurer's submission is the attestation that the bank statement entry was verified; link opening is never treated as proof of payment.
3. Reject an already-used bank transaction ID without creating a payment.
4. In one transaction, record the Payment with statement date, verified amount, request reference, bank transaction ID, actor, and UPI mode; allocate to the referenced invoice; put any excess into the flat's advance ledger; update invoice payment state; and record the audit event.
5. A partial amount leaves the invoice partially paid. An overpayment settles the referenced invoice and leaves any remaining excess as flat credit. Available credit is applied oldest-due-first to eligible unpaid invoices.
6. Preserve correction history through the existing financial-adjustment workflow.

## Society configuration

Read `Payments:Upi:Societies:{societyId}:Vpa` from application configuration. Do not store configuration secrets in the database. Validate the configured VPA before exposing a payment request; missing or invalid values disable the request UI and QR without affecting invoice access.
