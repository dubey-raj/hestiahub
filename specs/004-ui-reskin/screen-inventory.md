# Screen Inventory: Smart Society UI Reskin

This inventory records the pre-reskin functional baseline and the completed reskin presentation.
Screen behavior and record actions remain unchanged.

## Public and session screens

| Screen id | Current surface | Role set | Existing actions | Current states | Responsive notes |
|---|---|---|---|---|---|
| `public-overview` | Reskinned landing overview with shared header, status section, and capability cards | Signed-out users | Sign in; switch light/dark theme | Loading session; normal overview; session error | Two-column hero to stacked layout; validated 375/768/1024/1440 without horizontal overflow |
| `sign-in` | Reskinned split email/password sign-in | Signed-out users | Back to overview; submit sign-in | Busy; invalid credentials; unavailable; changed session | Two-column intro/form to stacked layout and full-width form actions |
| `session-feedback` | Global session/retry/sign-out messaging | All signed-in users | Retry; sign in after changed session; sign out | Loading; changed; error; sign-out error; signed-out | Header controls wrap on narrow screens |
| `society-selection` | Reskinned active society list plus registered societies for platform access | All signed-in users; platform-only registration | Select society; open workspace; previous/next page; register society for platform role | Loading; error; empty; selected | Cards and actions stack on small screens |

## Platform workspace

| Screen id | Current surface | Role set | Existing actions | Current states | Responsive notes |
|---|---|---|---|---|---|
| `society-registration` | Society name/address/financial-year form | PlatformAdministrator | Register society; back to societies | Busy; validation; success by transition | Form occupies standard setup layout |
| `initial-administrator` | First society administrator account form | PlatformAdministrator | Create initial administrator | Busy; validation; duplicate/state error; success with account message | Form fields stack in narrow grid |

## Society administrator / Secretary workspace

| Screen id | Current surface | Role set | Existing actions | Current states | Responsive notes |
|---|---|---|---|---|---|
| `society-profile` | Society profile read/update | SocietyAdministrator | Save name, address, financial year | Loading; save busy; error; retry; current status | Two-column page shell and form grid |
| `buildings` | Building list and create form | SocietyAdministrator | Create building; retry list | Loading; empty; validation; denied/unavailable | Cards and form grid |
| `wings` | Wing list and create form | SocietyAdministrator | Create wing with building ID | Loading; empty; validation; denied/unavailable | Cards and form grid |
| `floors` | Floor list and create form | SocietyAdministrator | Create floor with wing ID | Loading; empty; validation; denied/unavailable | Cards and form grid |
| `flats` | Flat list and create form | SocietyAdministrator | Create flat/location/area/status | Loading; empty; validation; denied/unavailable | Form grid collapses |
| `society-users` | New Identity user plus society role assignment | SocietyAdministrator | Create account and assign role | Busy; validation; success with user ID; credential clearing | Form grid; long IDs wrap |
| `memberships` | Existing-user membership/role assignment and list | SocietyAdministrator | Assign role to existing user | Loading; empty; validation; denied; retry | Cards/list; ID-heavy text |
| `permissions` | Role permission list and grant replacement | SocietyAdministrator | Add exact role/resource/action grant | Loading; empty; validation; denied; retry | Resource text can be long |
| `resident-directory` | Resident register and visible directory | SocietyAdministrator | Add resident; view permitted fields | Loading; empty; validation; denied | Form/list stack |
| `resident-history` | Ownership and occupancy relationship history | SocietyAdministrator | Select history type; load; save dated relationship | Busy; validation; empty; error | Multi-field form collapses |
| `resident-privacy` | Directory visibility rules | SocietyAdministrator | Add audience/field rule; view current rules | Loading; empty; validation; denied | Cards/form grid |
| `resident-documents` | Private resident-document upload | SocietyAdministrator | Select and upload supported file | Busy; validation; size/type/error; success | File control and action stack |
| `charge-rules` | Effective fixed/area charge configuration and list | SocietyAdministrator | Create rule; view effective period/rate/tax | Loading; empty; validation; denied | Wide rule table scroll |
| `billing-cycles` | Billing-cycle form and list | SocietyAdministrator | Create cycle | Loading; empty; validation; denied | Form/list stack |
| `authorized-invoices` | Invoice list and PDF download | SocietyAdministrator, Treasurer, FlatOwner | Review invoice; download PDF | Loading; empty; denied/unavailable | Wide invoice table scroll |
| `dashboard` | SocietyAdministrator-specific overview | SocietyAdministrator | Review cards; open report/notification sections | Loading; empty; error; retry | Responsive metric grid |

## Treasurer workspace

| Screen id | Current surface | Role set | Existing actions | Current states | Responsive notes |
|---|---|---|---|---|---|
| `invoice-generation` | Billing cycle/flat selection and generation outcomes | Treasurer | Generate invoices for selected or all flats; review per-flat created/skipped/failed | Loading; validation; confirmation; busy; partial results; denied | Form and outcome alerts stack |
| `payment-entry` | Flat, amount, date, mode, payer, external reference form | Treasurer | Select flat; review balance; confirm and record payment | Loading; validation; confirmation; busy; success with balance; denied | Balance and action stack |
| `payment-history-treasurer` | Payment history and receipts | Treasurer | Review payment; download receipt | Loading; empty; error; denied | Wide payment table scroll |
| `treasurer-dashboard` | Treasurer summary, reports, notifications | Treasurer | Filter/paginate reports; PDF/XLSX export; review notifications | Loading; empty; export busy; error; retry | Cards, filters, table and notification cards |

## FlatOwner / Member workspace

| Screen id | Current surface | Role set | Existing actions | Current states | Responsive notes |
|---|---|---|---|---|---|
| `member-invoices` | Authorized invoice list and PDF download | FlatOwner | Review and download own linked-flat invoices | Loading; empty; denied | Wide invoice table scroll |
| `member-payments` | Authorized payment history and receipts | FlatOwner | Review payment; download receipt | Loading; empty; denied; read-only notice | Wide payment table scroll |
| `member-dashboard` | Member summary, permitted reports, notifications | FlatOwner | Filter permitted reports; export; review notifications | Loading; empty; error; retry | Same responsive dashboard shell |

## Dashboard, report, and notification sections

| Screen id | Current surface | Role set | Existing actions | Current states | Responsive notes |
|---|---|---|---|---|---|
| `dashboard-overview` | Role-specific metric cards | SocietyAdministrator, Treasurer, FlatOwner | View cards | Loading; empty; error; retry | Auto-fit metric grid |
| `report-filters` | Report type/date/sort/direction form | SocietyAdministrator, Treasurer, FlatOwner | Apply filters; reset by field edits; export PDF/XLSX | Loading; export busy; validation/error | Filter grid collapses |
| `report-results` | Dynamic-column report table and pagination | SocietyAdministrator, Treasurer, FlatOwner | Previous/next; review rows; download export | Loading; empty; denied; error | Contained wide-table scroll |
| `notifications` | Current-user notification cards | Supported current roles | Review event details and delivery state; retry list | Loading; empty; error; retry | Stacked metadata on narrow screens |

## Completed authenticated shell

The selected-society workspace now uses a collapsible desktop sidebar, mobile drawer, sticky
workspace header, current society/role context, grouped role-aware destinations, active focus
framing, theme control, society return, notifications entry, sign-out, and a polished no-scope
state. This changes presentation only; existing feature components remain the content owners.

## Invariants for every screen

- `Screen.id` is stable during the reskin.
- `Screen.role set` must continue to follow the existing server-authorized role matrix and union
  behavior.
- Existing `Screen.actions`, data values, field labels, confirmation meaning, and request outcomes
  are not changed.
- Loading, empty, partial, denied, unavailable, success, warning, and error states remain distinct.
- Mobile presentation may change layout, but primary actions and record meaning remain reachable.
- Shared components provide consistent page headers, section cards, states, metric cards, action
  groups, and contained responsive tables across all current-scope screens.

