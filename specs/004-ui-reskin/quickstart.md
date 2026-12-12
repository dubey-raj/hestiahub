# Quickstart: Smart Society UI Reskin Validation

## Purpose

Validate that the reskin is complete without changing Smart Society behavior.

## Prerequisites

- Existing Smart Society local backend and frontend configuration.
- Current migrations applied and backend running.
- Synthetic accounts covering:
  - PlatformAdministrator
  - SocietyAdministrator/Secretary
  - Treasurer
  - FlatOwner/Member
  - One multi-role society user
- At least one society containing buildings, floors, flats, residents, a billing cycle, charge
  rule, invoice, and payment.

## Start the application

Use the existing `front-end/README.md` and `specs/001-smart-society-mvp/quickstart.md` commands.
No new backend or database setup is required for this feature.

## Validation sequence

### 1. Public and authentication shell

1. Open the overview in light and dark themes.
2. Confirm the brand, typography, controls, and responsive layout match the reskin.
3. Sign in and sign out; verify no extra step or changed result.
4. Reproduce an invalid credential response and confirm user-safe feedback.

### 2. Platform role

1. Sign in as PlatformAdministrator.
2. Confirm **Register society** is visible.
3. Open a registered society and confirm only initial-administrator setup is available unless a
   society role also exists.
4. Confirm no society administration, resident, billing, or payment work is exposed solely by
   platform status.

### 3. SocietyAdministrator / Secretary

1. Open profile, premises, residents, memberships/users, and permissions.
2. Open charge rules and billing cycles.
3. Confirm invoice/payment write controls that belong to Treasurer remain hidden unless the
   account also has Treasurer.
4. Confirm user creation role labels preserve Secretary and Member mapping.

### 4. Treasurer

1. Confirm administration and charge-configuration controls are hidden.
2. Generate an invoice for a representative flat and review every created/skipped/failed
   outcome.
3. Record a payment, review balance changes, and download the receipt.
4. Export a report and confirm the selected filters are unchanged.

### 5. FlatOwner / Member

1. Confirm only authorized invoice and payment review destinations are present.
2. Download an authorized invoice and receipt.
3. Confirm no invoice-generation, charge-rule, billing-cycle, payment-entry, or society
   administration control is present.
4. Confirm dashboard and report data are role-appropriate.

### 6. Responsive and accessibility review

Check at 375, 768, 1024, and 1440 pixel widths:

- No unintended page-wide horizontal overflow.
- Sidebar/header/mobile navigation does not block primary actions.
- Wide tables scroll within their own region.
- Forms, dialogs, menus, tabs, theme control, and downloads are keyboard reachable.
- Focus is visible in light and dark themes.
- Long names, values, and messages do not hide required actions.

### 7. Functional regression comparison

For representative actions, compare the reskinned result with the established current-scope
behavior:

- Same request outcome and user-visible values.
- Same permission denial.
- Same validation.
- Same confirmation.
- Same invoice/payment status.
- Same report totals, rows, filters, and pagination.
- Same invoice, receipt, PDF report, and spreadsheet download content.

## Build checks

From the frontend directory:

```powershell
npm run build
```

From the repository root:

```powershell
dotnet build .\backend\SmartSociety.Api\SmartSociety.Api.csproj --no-restore
```

## Expected outcome

The frontend displays the template-inspired shell and component language on every current-scope
screen, while all role visibility, authorization outcomes, record values, validations, financial
writes, and downloads remain unchanged.
