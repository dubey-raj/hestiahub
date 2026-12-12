# Quickstart: Smart Society First Release

The current implementation includes society and resident administration, private documents,
maintenance billing, payment allocation, dashboards, reports, exports, notifications, and
optional Gmail delivery. Complaints and notices are separate deferred features.

## Prerequisites

- .NET 10 SDK, Node.js and npm versions approved for the frontend, and an approved PostgreSQL
  instance.
- Society-scoped configuration, a private document store, and non-production credentials.
  Keep secrets outside source control. Gmail delivery uses society-specific app passwords.
- Completed and approved financial, authorization, retention and deletion policies; see
  [data-model.md](./data-model.md) and [plan.md](./plan.md).

## Migrations

Apply migrations before starting a new or updated local database:

```powershell
dotnet tool restore
dotnet tool run dotnet-ef database update `
  --project .\backend\SmartSociety.Infrastructure\SmartSociety.Infrastructure.csproj `
  --startup-project .\backend\SmartSociety.Api\SmartSociety.Api.csproj
```

EF tooling uses the same secure API configuration described in the backend README.

## Local Run

From the repository root, configure the settings documented in
[backend README](../../backend/README.md) through secure environment configuration, then run:

```powershell
dotnet restore .\backend\SmartSociety.Api\SmartSociety.Api.csproj
dotnet run --project .\backend\SmartSociety.Api\SmartSociety.Api.csproj
```

In another PowerShell terminal, follow the local HTTP or optional HTTPS frontend setup in
[frontend README](../../front-end/README.md). The default development command is:

```powershell
Set-Location .\front-end
npm run dev -- --host localhost --port 5173 --strictPort
```

Open `http://localhost:5173`. The frontend signs in, lists active society memberships, and uses
signed JWT role claims to show role-appropriate controls. PlatformAdministrator sees society
registration and initial-administrator setup; SocietyAdministrator/Secretary sees society
administration and charge setup; Treasurer sees invoice and payment operations; FlatOwner/Member
sees authorized invoices and payment history read-only. Backend authorization remains mandatory
and is never replaced by hidden navigation.
The API requires database and authentication configuration but does not automatically apply
migrations or verify database connectivity at startup.
For backend account management, an active and effective society administrator with the
`SocietyMembership` / `Create` grant can call
`POST /api/v1/societies/{societyId}/users` with `email`, `password`, `role`,
`effectiveFrom`, and optional `effectiveUntil`. The API creates the Identity account,
membership, role assignment, and audit together; credentials are not returned. Existing-account
assignment remains available through `POST /api/v1/societies/{societyId}/memberships`.
Resident and document records are available through the Phase 3 society setup screen's
Residents tab. Configure the private `Documents__RootDirectory` before uploading files.
Private storage requires an absolute existing directory outside the application and web roots.
Uploads are not malware-scanned. Follow the
[backend README](../../backend/README.md) to secure the local PostgreSQL configuration before
using sensitive data.

Billing and payment workflows are under the Billing and Payments tabs. Invoice and payment
submissions require distinct client-generated submission identifiers and the API replays only
matching authorized retries. The UI confirms invoice generation and payment recording before a
financial write. Dashboard and Reports provide role-appropriate summaries, filtered reports,
PDF/XLSX exports, and in-app notifications.

## Runtime penalty validation scenario

Use a synthetic flat with INR 1,000 monthly invoices and a society penalty policy of INR 50
per completed missed month:

1. Verify January, February, March, April, and May invoices have due dates in their
   respective next months.
2. On May 20, 2026, inspect the authorized flat balance and invoice details. Expected penalty:
   January INR 200, February INR 150, March INR 100, April INR 50, May INR 0; total INR 500.
3. Confirm the database contains no projected penalty invoice line.
4. Record an INR 2,500 payment dated May 20. Confirm penalty due is settled before original
   charges under oldest-due ordering. Expected actual penalty settled is INR 450 because the
   remaining April penalty is not reached until the March invoice's original charge is older
   and fully allocated. Expected resulting balance is INR 3,000.
5. Cancel or replace that payment. Confirm prior penalty settlement is reversed atomically,
   then replacement penalty is recalculated from its own payment date.
6. Reopen the invoice as treasurer and linked flat owner. Both see the same runtime penalty
   and calculation date for authorized records.
7. Advance the calculation date to a later missed-month anniversary and confirm the projection
   increases by INR 50 for each still-unpaid original invoice without creating a stored
   projected penalty amount.

This guide describes manual validation only; it does not create test cases or unit tests.

For optional Gmail delivery, configure only the society sender email, Gmail app password, and
approved SMTP settings documented in the backend README. Missing society configuration leaves
in-app delivery active and does not expose credentials. Configured delivery failures are
persisted and visible only through the authorized administrator endpoint.

Before any shared deployment, review the role matrix, tenant isolation, financial and retention
gates and the documented [API contracts](./contracts/api.md). Do not use real resident or
financial data for local setup. Test cases and unit tests are deferred to a later approved phase.
