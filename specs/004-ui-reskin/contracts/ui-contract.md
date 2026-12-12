# UI Contract: Smart Society Reskin

## Navigation visibility

| Role | Required workspace destinations |
|---|---|
| PlatformAdministrator | Register society, registered society selection, initial-administrator setup |
| SocietyAdministrator / Secretary | Profile, premises, residents, user/membership management, permissions, charge rules, billing cycles, dashboards/reports/notifications |
| Treasurer | Invoice generation and list/download, payment entry/history/balance/receipt, dashboards/reports/notifications |
| FlatOwner / Member | Invoice list/download, payment history/receipts, dashboards/reports/notifications; read-only |

Multi-role users receive the union of these destinations. Hiding a destination is a usability
decision only and never grants authorization.

## Shell contract

- The signed-out overview and sign-in form share the same reskin tokens and state language.
- The authenticated shell contains a consistent header, society context, navigation, account
  controls, theme control, and main content region.
- Desktop navigation may collapse; mobile navigation must be opened through an explicit control
  and must not hide primary page actions.
- Every destination has a page title, contextual subtitle where useful, and a stable content
  region.

## Form contract

- Existing field labels, values, formats, required rules, and validation messages are preserved.
- Destructive or consequential submissions retain confirmation.
- Saving, loading, and error feedback remains attached to the action without clearing unrelated
  page data.
- Passwords and credentials must continue to clear after relevant attempts and must never be
  shown in success/history UI.

## Record presentation contract

- Record list values are not changed or recomputed solely for display.
- Monetary values retain their existing precision and currency.
- Existing identifiers, dates, statuses, payer references, and download actions remain visible
  or available through the current screen.
- Status meaning may be reinforced with text/icon, but not color alone.
- Wide record tables scroll inside a contained region on narrow viewports.

## Dashboard and report contract

- Metric cards and report tables display only backend-provided authorized values.
- Report type, filters, sort, page, total, columns, and rows preserve current semantics.
- PDF and spreadsheet export actions use the same current report selection and filters.
- Template charts, orders, products, people, or other sample metrics are prohibited.

## Feedback contract

- Loading feedback is explicit.
- Empty feedback states that no authorized/current records are available without implying a
  failure.
- Error feedback retains the current user-safe message and provides retry when meaningful.
- Denied feedback does not disclose cross-society resource existence.
- Download and financial success states identify the outcome without exposing sensitive data.

## Theme contract

- Light and dark themes support all public and authenticated screens.
- Switching theme does not reset the selected society, active tab, entered form state, or current
  report filter.
- Focus, text, border, state, and action contrast remain usable in both themes.
