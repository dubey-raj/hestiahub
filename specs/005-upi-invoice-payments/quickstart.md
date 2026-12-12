# Quickstart: UPI Invoice Payments

This guide validates the planned feature after implementation. It uses a development society and test UPI setup only; do not use production account details or real transfers for validation.

## Prerequisites

- .NET 10 SDK and Node.js/npm installed.
- PostgreSQL configured for the development API.
- An authorized development society with an unpaid invoice and FlatOwner/Treasurer test accounts.
- A test receiving VPA configured outside source control:

```json
{
  "Payments": {
    "Upi": {
      "Societies": {
        "<society-guid>": {
          "Vpa": "<test-vpa>"
        }
      }
    }
  }
}
```

- A compatible UPI app or test scanner for checking the decoded URI.

## Build and migrate

From the repository root in PowerShell:

```powershell
dotnet build .\backend\SmartSociety.sln
dotnet ef database update --project .\backend\SmartSociety.Infrastructure\SmartSociety.Infrastructure.csproj --startup-project .\backend\SmartSociety.Api\SmartSociety.Api.csproj
Set-Location .\front-end
npm ci
npm run build
```

Use the development connection already configured for the API; do not place database credentials in this guide or commit them to appsettings.

## Owner request and QR

1. Sign in as a FlatOwner and open an unpaid invoice with a non-zero INR balance.
2. Download the invoice PDF before selecting Pay Now. Scan its printed QR and verify the configured society VPA, exact outstanding amount to two decimals, INR, and invoice payment reference.
3. Use Pay Now and verify the UPI app receives the same recipient, amount, currency, and reference as the PDF QR.
4. Scan the invoice UI QR. Decode it and verify its UPI URI is identical to the Pay Now URI.
5. Refresh/reopen the invoice without changing the amount or VPA. Verify the same reference is returned and no payment or balance change occurs.
6. Change the outstanding amount through a verified partial payment, or change the configured VPA in the development environment. Verify the old request becomes superseded, a new request is shown, and the old reference remains available to Treasurer lookup.
7. Test a paid, cancelled, or zero-balance invoice and an invoice whose society has no valid VPA. Verify neither Pay Now nor a payment QR is shown and normal invoice/PDF access still works.

## Treasurer reconciliation

1. Sign in as a Treasurer and look up a current request reference. Confirm the associated invoice, flat, and original request amount.
2. Submit a verified statement entry with a unique bank transaction ID and an amount smaller than the outstanding amount. Verify a payment is recorded with the statement date, request reference, bank transaction ID, and Treasurer actor, and the invoice remains partially unpaid.
3. Submit a second verified entry with the same request reference but a different bank transaction ID. Verify it is recorded separately.
4. Retry one of those bank transaction IDs. Verify the API reports a duplicate and does not create another payment.
5. Submit a verified amount greater than the referenced invoice's remaining balance. Verify the invoice is settled and the excess is recorded in the same flat's advance ledger and applied to unpaid invoices oldest-due-first.
6. Repeat lookup and reconciliation using a superseded request reference. Verify it still identifies its original invoice and reconciliation uses the current outstanding amount, with any excess treated as flat credit.
7. Sign in as a FlatOwner and attempt Treasurer lookup/reconciliation. Verify backend authorization denies access regardless of UI visibility.

## Validation notes

- Confirm all financial mutations and the audit record commit together; a failed/duplicate reconciliation must not leave partial financial state.
- Verify printed QR scanning, not only PDF rendering.
- The API does not receive a bank callback. Only a Treasurer's verified statement submission records payment.
- The repository has no backend test project; this plan adds no test cases, consistent with the project constitution.
