# Research: UPI Invoice Payments

## Decisions

### UPI payment request format

- **Decision**: Create a `upi://pay` intent containing the configured payee VPA, payee name, invoice outstanding amount formatted to exactly two decimal places, `INR`, the persisted invoice payment reference, and an invoice description. URI-encode each parameter. Encode the exact same URI in the Pay Now link and QR code.
- **Rationale**: The app initiates a payment in the owner's UPI app but does not process or verify money. NPCI describes UPI as supporting interoperable bank apps and merchant payments; the Digital India UPI overview also describes peer-to-peer collect requests. A stable request reference is required for later statement matching.
- **Alternatives considered**: Integrating a payment service provider or bank API was rejected because statement verification is explicitly manual and no PSP is selected. A static society QR was rejected because it cannot prefill the invoice amount and unique reference.
- **Compatibility note**: NPCI's public product page was inaccessible during research. The accessible official overview does not publish the intent parameter specification. The chosen interoperable URI field set must be checked against the society's target UPI apps during implementation and validated in the quickstart; it is not represented as a bank settlement API.
- **Sources**: [NPCI UPI product overview](https://www.npci.org.in/what-we-do/upi/product-overview) (linked from the [Digital India UPI overview](https://www.digitalindia.gov.in/initiative/unified-payments-interface-upi/)).

### QR generation and invoice PDF rendering

- **Decision**: Use QRCoder in the Infrastructure project to generate QR data locally. Render SVG for the browser and render the same QR modules as vector rectangles in the existing invoice PDF serializer.
- **Rationale**: QRCoder is a pure C# library with no external dependencies, supports .NET 5 and later, and offers SVG and PNG output. The current PDF writer is a small in-house vector/text serializer with no image embedding support, so drawing QR modules as vector marks avoids adding a second PDF stack or requiring platform-specific image APIs.
- **Alternatives considered**: A remote QR-generation service was rejected because payment URIs would be sent to a third party. Replacing the PDF serializer was rejected as disproportionate to this feature.
- **Source**: [QRCoder repository and documentation](https://github.com/Shane32/QRCoder), [QRCoder on NuGet](https://www.nuget.org/packages/QRCoder).

### Payment history, reconciliation, and resident credit

- **Decision**: Store each invoice payment-request version separately, but reuse the existing `Payment` and `PaymentAllocation` records for verified transfers and the existing `AdvanceBalance` / `AdvanceMovement` ledger for overpayments.
- **Rationale**: `Payment` already stores payment date, amount, currency, mode, payer reference, external reference, and actor; the society-scoped unique external-reference index supports bank transaction deduplication. The existing payment service allocates invoice payments and tracks flat credit. A request entity is still necessary to preserve superseded references and their original amount/VPA.
- **Alternatives considered**: A second UPI-only payment/credit ledger was rejected because it would duplicate the financial system of record. Storing only the current request on the invoice was rejected because older references must remain reconcilable.
- **Repository references**: `SmartSociety.Domain.Payments.Payment`, `PaymentAllocation`, `AdvanceBalance`, and `AdvanceMovement`; `SmartSociety.Infrastructure.Payments.PaymentService`; `SmartSociety.Infrastructure.Billing.InvoiceService`.

### Authorization, audit, and retention

- **Decision**: Reuse `SocietyAuthorization`, invoice read permission, existing Treasurer payment authorization, and audit patterns. Keep payment-request history under the existing financial-record retention lifecycle and add no feature-specific deletion.
- **Rationale**: Invoice ownership and Treasurer actions already have society-scoped authorization and audit patterns. Statement records are financial history and must retain their originating request and responsible user.
- **Alternatives considered**: Public payment-reference lookup and independent expiry/deletion were rejected because they would weaken access control or lose reconciliation history.
- **Repository references**: `SmartSociety.Api.Billing.InvoiceEndpoints`, `SmartSociety.Api.Payments.PaymentEndpoints`, and the auditing services.

### Validation constraints

- **Decision**: Keep invoice request and reconciliation amounts as decimal INR values with exactly two fractional digits. Accept partial and overpayments only when a Treasurer submits a verified statement entry. Reject duplicate bank transaction IDs within the society.
- **Rationale**: The spec requires paise precision, partial reconciliation, flat-level overpayment credit, and same-reference transfers distinguished by bank transaction ID. Existing payment rows use INR and have an external-reference uniqueness constraint.
- **Alternatives considered**: Settling at link-open time, rounding a request amount, or rejecting overpayments were rejected by the clarified requirements.

## Implementation Risks to Validate

- Test the generated intent against the UPI apps supported by the society because the public NPCI material available here does not specify URI parameter interoperability.
- Ensure PDF QR marks retain adequate quiet zone and print size; validate by scanning the downloaded PDF rather than checking only that it renders.
- Keep reference generation collision-safe and enforce uniqueness in PostgreSQL; application-level checks alone are insufficient under concurrent requests.
- Perform payment creation, invoice-target allocation, overpayment-credit movement, audit staging, and duplicate protection in one transaction.
