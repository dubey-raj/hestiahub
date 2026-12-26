# Smart Society frontend

The society workspace uses usernames rather than email addresses for sign-in.
Newly created and reset accounts are routed through the required password-change
flow before a session is issued. Society administrators see separate Administration
and User Management sections, while residents use Person profiles, Household
assignments, Household members, and Tenant onboarding/approvals rather than separate
User, Resident, and Occupancy screens.

The frontend supports sign-in, in-memory access tokens, session refresh, sign-out, active
society selection, society administration, residents and private documents, billing, payments,
dashboards, reports, exports, and in-app notifications. The frontend uses signed role claims only
to present role-appropriate screens; the server
still enforces every operation. Complaints and notices are
separate deferred features and are not shown as current-scope tabs.

## Development

Use Node.js 22.12 or later in the Node 22 LTS line. Install dependencies if they are missing:

```powershell
npm install
```

The frontend may run over HTTP for local development. Vite proxies same-origin `/api` requests
to the HTTPS backend at `https://localhost:44377`, so the browser continues to use the secure API
and its protected cookies. Start the backend in a separate terminal first. Use only a synthetic
development account because the local database permits `trust` authentication.

```powershell
Set-Location C:\Raj\RnD\scm\front-end
npm run dev -- --host localhost --port 5173 --strictPort
```

Open `http://localhost:5173`. Do not set `VITE_API_ORIGIN` for this mode. To target a different
development API, set `SMART_SOCIETY_API_TARGET` to its HTTP or HTTPS origin before starting
Vite. For a self-signed HTTPS backend, the Vite development proxy does not verify the backend
certificate; use this only on a trusted local machine. The proxy presents
`https://localhost:5173` as the approved Origin to the backend. If the API permits another
development origin, set `SMART_SOCIETY_PROXY_ORIGIN` to that exact HTTPS origin and ensure it
also appears in the backend's `AllowedOrigins` configuration. Never use this proxy exception in
production.

If direct frontend HTTPS is required, set both `SMART_SOCIETY_DEV_PFX` and
`SMART_SOCIETY_DEV_PFX_PASSWORD` to a restricted password-protected development PFX, then run
the same command and open `https://localhost:5173`.

Sign in with a synthetic account and select an active society. Society administrators manage
profile, premises, users, memberships, permissions, residents, and private documents.
Treasurers generate invoices, record payments, and view financial reports. Society
administrators configure charges and billing cycles. Owners and tenants see only records allowed by server-side ownership and
society policies. All screens provide loading, empty, validation, denied, and unavailable states.
Never share credentials, tokens, cookies, or a private key. Production HTTPS and certificate
handling remain mandatory.

The access token exposes only presentation claims: `platform_admin` and a `society_roles` map
of currently effective roles by society. A PlatformAdministrator sees society registration and
initial-administrator setup. SocietyAdministrator/Secretary sees administration and charge
configuration. Treasurer sees invoice generation and payment recording. FlatOwner/Member sees
invoice, payment-history, balance, and receipt access in read-only mode. Role claim changes are
visible after token refresh or sign-in; hiding a control never grants or denies an API operation
by itself.

The Residents workspace provides the resident directory, ownership and occupancy history, directory
privacy rules, and private document upload. UI visibility is presentation only; the server
enforces resident, field, role, society, and document authorization. Files over 5 MB and
unsupported types are rejected. Uploaded files are not malware-scanned in the MVP.

Billing screens display effective charge rules, billing cycles, invoice generation outcomes,
invoice status, and PDF downloads. Payment screens show flat balances and history, confirm
financial writes before submission, and download receipts. Dashboard and Reports provide
role-specific summaries, collection/dues/payment/occupancy reports, pagination and date filters,
PDF/XLSX exports, and the current user's notifications. Wide tables scroll within their panel on
small screens.

## Reskinned workspace

The signed-in workspace uses a responsive Smart Society application shell with role-aware
sidebar navigation, a collapsible desktop layout, mobile drawer, society/role context, theme
control, sign-out, and a stable content frame. The visual language is based on the downloaded
TailAdmin reference at `ui-template/`, but the production application keeps its existing
Material UI runtime and does not import the template application or template-only dependencies.

Shared presentation components under `src/components/ui/` cover page headings, section cards,
metric cards, states, action groups, and responsive tables. Theme tokens live under `src/theme/`.
The TailAdmin MIT notice and adaptation boundary are documented in `THIRD_PARTY_NOTICES.md`.

Current role visibility is:

- PlatformAdministrator: registration and initial society administrator setup.
- SocietyAdministrator/Secretary: society profile, premises, users/memberships, permissions,
  residents, charge rules, billing cycles, and reporting.
- Treasurer: invoice generation/download, payment entry/history/receipt, and reporting.
- FlatOwner/Member: authorized invoice and payment review/download with read-only financial
  controls and reporting.

The shell and controls remain usable at 375, 768, 1024, and 1440 pixel widths. Wide record
tables scroll within their own containers. Light/dark appearance, focus visibility, reduced
motion, keyboard labels, and mobile navigation are part of the shared presentation layer.

Run `npm run build` to type-check and build. The UI reskin validation matrix is documented in
`specs/004-ui-reskin/quickstart.md`. Test cases are deferred under the project constitution.

## Production deployment

The production frontend is served by the backend at the same HTTPS origin as `/api`. The IIS
publish script clears inherited `VITE_*` settings and rejects local Vite environment files; the
container build excludes them. For host prerequisites and deployment steps, see
[Windows IIS](../docs/deployment-iis.md), [Linux containers](../docs/deployment-linux.md), and
[shared operations](../docs/deployment-operations.md). Deployment support does not constitute
production-readiness approval.
