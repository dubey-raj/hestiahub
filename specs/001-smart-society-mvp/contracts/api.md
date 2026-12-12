# API Contract: Smart Society First Release

Status: proposed interface, subject to owner approval and unresolved policy gates in
[research.md](../research.md). Paths are relative to `/api/v1`. These are interface contracts,
not implemented endpoints.

## Shared Conventions

- All requests use HTTPS. Except for authentication and explicitly authorized platform
  operations, a society id is part of the path and the server verifies active membership,
  permissions, and resource visibility on every operation.
- JSON request and response fields use camelCase. IDs are opaque strings, dates are ISO 8601,
  monetary values are decimal strings, and times include an offset. Currency, decimal precision
  and rounding rules require approval before use.
- Collection responses have `{ "items": [], "page": 1, "pageSize": 20, "total": 0 }`;
  supported filters and sort fields are specified per resource before implementation.
- Errors use Problem Details with a machine-readable type, title, status and trace identifier;
  errors must not reveal credentials, private data, or cross-society record existence.
- Invalid input returns 400, unauthenticated requests 401, forbidden actions 403 or
  non-disclosing 404, missing records 404, conflicting writes 409, and unexpected failures
  500. Rate-limited requests return 429.
- Financial commands require an `Idempotency-Key` scoped to society, actor and operation. An
  identical authorized retry returns the prior committed outcome; reuse with different content
  returns 409. The idempotency record, financial changes and audit commit together.
- Authenticated state changes using browser cookies require antiforgery protection; cookies are
  Secure, HttpOnly and SameSite. CORS allows only approved origins. Login and refresh tokens
  provide signed role claims for role-appropriate frontend navigation. API authorization never
  relies on hiding frontend navigation; backend authorization and non-disclosing errors remain
  required.

## Identity and Society

| Method and path | Contract |
|---|---|
| GET `/auth/antiforgery` | Issue an antiforgery request token and protected cookie for authentication requests. |
| POST `/auth/login` | Authenticate and issue a 15-minute signed access token plus a protected refresh credential. |
| POST `/auth/refresh` | Rotate refresh credentials and issue a new 15-minute signed access token; deny revoked or expired sessions. |
| POST `/auth/logout` | Revoke the active session. |
| GET `/auth/session` | Confirm a valid bearer token and active session without returning society data. |
| GET `/me/societies` | List societies the authenticated user may select. |
| POST `/societies` | Platform administrator registers a society with name, address and financial year. |

| GET `/societies` | Platform administrator lists registered societies for initial setup. |
| POST `/societies/{societyId}/initial-administrator` | Platform administrator creates the first Identity account, active membership and initial SocietyAdministrator grants for a society. Allowed only when no society administrator is assigned. |
| POST `/societies/{societyId}/users` | Active, effective society administrator with `SocietyMembership` / `Create` creates a new Identity account, active membership and one effective society-role assignment atomically. |
| GET, PATCH `/societies/{societyId}` | Read or update an authorized society profile. |
| GET, POST `/societies/{societyId}/memberships` | List or assign society memberships and roles; role grants require authorized administration. |
| GET, PUT `/societies/{societyId}/permissions` | Read or update the approved role/permission matrix and directory visibility policy. |
| GET, POST `/societies/{societyId}/buildings` | List or create buildings. |
| GET, POST `/societies/{societyId}/wings` | List or create wings associated with buildings. |
| GET, POST `/societies/{societyId}/floors` | List or create floors associated with their premises. |
| GET, POST `/societies/{societyId}/flats` | List or create flats with location, identifier, type, area and occupancy. |
| GET, PATCH `/societies/{societyId}/flats/{flatId}` | Read or update an authorized flat. |
| GET, POST `/societies/{societyId}/residents` | List visible residents or create an authorized resident record. |
| GET, PATCH `/societies/{societyId}/residents/{residentId}` | Read or update permitted resident, family and contact details. |
| GET, POST `/societies/{societyId}/flats/{flatId}/ownerships` | Read or add dated ownership history. |
| GET, POST `/societies/{societyId}/flats/{flatId}/occupancies` | Read or add dated occupancy history. |

Updates to premises, memberships and history records require matching society permissions;
ending an ownership or occupancy period must preserve its prior values. The exact mutation
routes and field-level permission matrix require approval.

The implemented new-society-user schema is:

```text
POST /societies/{societyId}/users
Request:
{
  "email": "string",
  "password": "string",
  "role": "SocietyAdministrator | Treasurer | CommitteeMember | FlatOwner | Tenant | MaintenanceStaff",
  "effectiveFrom": "YYYY-MM-DD",
  "effectiveUntil": null | "YYYY-MM-DD"
}
Response 201:
{
  "userId": "string",
  "membershipId": "uuid",
  "role": "string",
  "status": "Active",
  "effectiveFrom": "YYYY-MM-DD",
  "effectiveUntil": null | "YYYY-MM-DD"
}
```

The server derives the actor from the authenticated principal, requires that actor's active and
effective `SocietyAdministrator` membership plus the exact `SocietyMembership` / `Create`
grant, and applies Identity password and unique-email validation. The new Identity user,
membership, role assignment, and access audit commit in one database transaction. The password
is never returned or audited. An email matching an existing account is rejected, and the actor
cannot assign a role to their own account.

In the current development-only implementation, `GET /me/societies` returns the shared
collection shape with society `id` and `name`, including only the caller's active
memberships. `page` defaults to 1 and `pageSize` to 20; `pageSize` is limited to 100.

The owner selected manual database provisioning for the first platform administrator on
2026-12-06. Credentials must use ASP.NET Core Identity's password hashing; plaintext passwords
must never be stored in the database.

### Initial Role Matrix - Approved 2026-12-06

The owner approved these initial defaults and delegation rules on 2026-12-06. All grants are
scoped to one society. Actions not listed are denied by default.

| Role | Proposed default capabilities | Limits |
|---|---|---|
| Platform administrator | Register societies and maintain their platform-level profile. | No resident or financial record access without an explicit society role granting it. |
| Society administrator | Manage society settings, premises, resident records, membership and society permissions; view society financial records and reports. | Cannot access another society without membership. |
| Treasurer | Configure charges, issue invoices, record and correct payments, and view financial reports; read flat identifiers and resident names needed for billing. | No role management or resident emergency contacts and documents by default. |
| Committee member | View approved aggregate financial summaries. | No financial corrections, payment entry, role management or resident documents by default. |
| Flat owner | View their own linked flat's details, bills, receipts and payment history. | No payment recording or access to other flats by default. |
| Tenant | View their own permitted flat information. | No billing, payment, financial report or other flat access by default. |
| Maintenance staff | No current-scope operational records are assigned by default. | No resident, financial, or role-management access by default. |

**Delegation and privacy rules**:

- Society administrators may assign only permissions they themselves hold and may not grant
  themselves additional permissions, change their own roles, or expand a role they hold.
- A platform administrator may designate the initial society administrator during society
  registration, but does not automatically receive a society role or private-record access.
- Users with multiple roles receive the union of their active grants within the selected
  society; each grant's record-level ownership, assignment and audience restrictions apply.
- Platform administrators and society administrators with the applicable society-profile grant
  may edit the society name, address, and financial-year definition. The owner deferred
  initial society-administrator assignment to a later account-management workflow.
- Other residents' directory information is hidden by default. A society administrator may
  explicitly enable selected directory fields for a defined audience; emergency contacts,
  resident documents and financial records are not directory fields.
- Society permission and role changes are audited. Owners, tenants, staff and committee
  members cannot delegate permissions by default.

Login and refresh access tokens include a lowercase string `platform_admin` claim derived from
the Identity `PlatformAdministrator` role and a `society_roles` string claim containing compact
JSON keyed by society UUID. Society role arrays contain distinct, currently effective assignments
for active memberships; effective-from and effective-until bounds are inclusive using the
India-local date. `PlatformAdministrator` is never a society role. These navigation claims do
not replace endpoint authorization, which continues to recheck server-side access on every
request.

## Billing and Collection

| Method and path | Contract |
|---|---|
| GET, POST `/societies/{societyId}/charge-rules` | List or create effective charging rules with approved calculation and rounding configuration. |
| GET, POST `/societies/{societyId}/billing-cycles` | List or create billing periods and due dates. |
| GET, PUT `/societies/{societyId}/penalty-policy` | Read or replace the fixed monthly late-penalty amount and effective tax policy. Authorized treasurer or society administrator. Policy changes use append-only effective history and do not create invoice penalty lines. |
| POST `/societies/{societyId}/invoices/generate` | Generate one or multiple flat invoices for a cycle. Input: `cycleId`, `flatIds`; response: per-flat created, skipped or failed result and reason. |
| GET `/societies/{societyId}/invoices` | List authorized invoices with original charges, filters, pagination, and runtime penalty projection. |
| GET `/societies/{societyId}/invoices/{invoiceId}` | Retrieve authorized invoice, original line items, due date, status, and runtime penalty projection. |
| GET `/societies/{societyId}/invoices/{invoiceId}/pdf` | Download the authorized invoice PDF including the runtime penalty projection and calculation date. |
| POST `/societies/{societyId}/payments` | Record a payment with `flatId`, `amount`, `date`, `mode`, payer and optional external reference. Return payment id, allocations, advance and resulting balances. |
| GET `/societies/{societyId}/payments` | List authorized payment history. |
| GET `/societies/{societyId}/payments/{paymentId}/receipt` | Download the authorized receipt PDF. |
| POST `/societies/{societyId}/financial-adjustments` | Record an authorized correction or cancellation with original record, reason and correction details; preserve prior history. |

Payment allocation, advances, penalty and tax calculations follow the approved policy in
[data-model.md](../data-model.md). The narrow reversal-and-replacement schemas below are the
approved implementation boundary for Phase 6.

The current payment schemas are extended as follows for this planned penalty behavior:

```text
GET /societies/{societyId}/penalty-policy
Response 200:
{
  "monthlyAmount": "decimal",
  "taxRate": "decimal",
  "effectiveFrom": "YYYY-MM-DD",
  "effectiveUntil": null | "YYYY-MM-DD"
}

PUT /societies/{societyId}/penalty-policy
Request:
{
  "monthlyAmount": "decimal",
  "taxRate": "decimal",
  "effectiveFrom": "YYYY-MM-DD",
  "submissionIdentifier": "string"
}
Response 200: the resulting active policy.
```

```text
POST /societies/{societyId}/payments
Request:
{
  "flatId": "uuid",
  "amount": "decimal",
  "paymentDate": "YYYY-MM-DD",
  "mode": "string",
  "payerReference": "string",
  "externalReference": null | "string",
  "submissionIdentifier": "string"
}
Response 201:
{
  "id": "uuid",
  "flatId": "uuid",
  "date": "YYYY-MM-DD",
  "amount": "decimal",
  "advance": "decimal",
  "mode": "string",
  "payerReference": "string",
  "externalReference": null | "string",
  "allocations": [{ "invoiceId": "uuid", "amount": "decimal" }],
  "penaltySettled": "decimal",
  "resultingBalance": "decimal",
  "currency": "INR"
}

GET /societies/{societyId}/payments
Response 200:
{
  "items": [{
    "id": "uuid",
    "flatId": "uuid",
    "flatIdentifier": "string",
    "date": "YYYY-MM-DD",
    "amount": "decimal",
    "advance": "decimal",
    "allocations": [{ "invoiceId": "uuid", "amount": "decimal" }],
    "penaltySettled": "decimal",
    "resultingBalance": "decimal",
    "currency": "INR"
  }],
  "page": 1,
  "pageSize": 20,
  "total": 0
}

GET /societies/{societyId}/flats/{flatId}/balance
Response 200:
{
  "flatId": "uuid",
  "flatIdentifier": "string",
  "originalOutstanding": "decimal",
  "penaltyDue": "decimal",
  "penaltyTaxDue": "decimal",
  "outstanding": "decimal",
  "advance": "decimal"
}

GET /societies/{societyId}/payments/{paymentId}/receipt
Response 200: application/pdf bytes.
```

Financial correction uses one explicit append-only operation. A missing `replacement` cancels
the original payment; a supplied `replacement` reverses it and records replacement data.
Replacement payments must remain on the original flat.

Invoice list and detail responses for an authorized treasurer or linked flat owner include a
runtime `penalty` projection:

```text
{
  "monthlyAmount": "decimal",
  "missedMonths": 4,
  "accrued": "200.00",
  "settled": "0.00",
  "due": "200.00",
  "tax": "0.00",
  "asOfDate": "2026-05-20"
}
```

The projection is calculated on every request in the India time zone and is not persisted as
an invoice line. A flat owner receives projections only for permitted linked flats. The invoice
PDF includes the same projection and calculation date shown by the authorized API read.

The server recalculates penalty as of `paymentDate`, allocates valid penalty due before original
charges, and creates a settlement fact linked to that payment and invoice. Payment responses
include `penaltySettled`. A correction:

1. reverses original payment allocations and penalty settlements atomically;
2. restores affected invoice, advance, and balance state;
3. if a replacement is supplied, recalculates penalty as of the replacement payment date;
4. records original, reversing, and replacement facts plus actor, reason, and trace; and
5. leaves no stored projected penalty after reversal.

```text
POST /societies/{societyId}/financial-adjustments
Request:
{
  "originalPaymentId": "uuid",
  "reason": "string",
  "replacement": null | {
    "flatId": "uuid",
    "amount": "decimal",
    "paymentDate": "YYYY-MM-DD",
    "mode": "string",
    "payerReference": "string",
    "externalReference": null | "string"
  },
  "submissionIdentifier": "string"
}
Response 201:
{
  "id": "uuid",
  "originalPaymentId": "uuid",
  "replacementPaymentId": null | "uuid",
  "reason": "string",
  "original": {
    "id": "uuid",
    "flatId": "uuid",
    "paymentDate": "YYYY-MM-DD",
    "amount": "decimal",
    "currency": "INR",
    "mode": "string",
    "payerReference": "string",
    "externalReference": null | "string",
    "status": "Recorded",
    "allocations": [{ "invoiceId": "uuid", "amount": "decimal" }]
  },
  "correction": null | {
    "id": "uuid",
    "flatId": "uuid",
    "paymentDate": "YYYY-MM-DD",
    "amount": "decimal",
    "currency": "INR",
    "mode": "string",
    "payerReference": "string",
    "externalReference": null | "string",
    "status": "Recorded",
    "allocations": [{ "invoiceId": "uuid", "amount": "decimal" }]
  },
  "createdAt": "timestamp"
}

GET /societies/{societyId}/financial-adjustments
Response 200:
{
  "items": [same financial-adjustment response object],
  "page": 1,
  "pageSize": 20,
  "total": 0
}
```

## Documents

| Method and path | Contract |
|---|---|
| POST `/societies/{societyId}/documents` | Submit an authorized multipart attachment subject to the approved size and type rules; no malware scanning is performed in the MVP. |
| GET `/societies/{societyId}/documents/{documentId}` | Download an authorized private document. |
| GET `/me/notifications` | List notifications addressed to the authenticated user across societies. |

Complaint and notice API contracts moved to
[002-complaints/spec.md](../002-complaints/spec.md) and
[003-notices/spec.md](../003-notices/spec.md). They are not active MVP endpoints.

## Dashboards and Reports

| Method and path | Contract |
|---|---|
| GET `/societies/{societyId}/dashboard` | Return only the current user's authorized role-appropriate summaries. |
| GET `/societies/{societyId}/reports/{reportType}` | Return permitted maintenance collection, dues, payment history, or occupancy report with date filters, sorting and pagination. |
| GET `/societies/{societyId}/reports/{reportType}/export` | Export a permitted report in PDF or Excel format using the same filters and permissions. |

Each society's configured Gmail account delivers approved current-scope email notifications
using an app password. Complaint and notice events will be added only with their separate
features. Email failure must be visible to an authorized administrator; unsupported future
channels and online payment gateways are out of scope.

The implemented Phase 9 response shapes are:

```text
GET /societies/{societyId}/dashboard
Response 200:
{
  "role": "SocietyAdministrator | Treasurer | FlatOwner",
  "cards": [{
    "key": "string",
    "label": "string",
    "value": "decimal-or-count-string",
    "kind": "currency | number | null"
  }],
  "rows": null | [{ "<concreteKey>": "string" }]
}

GET /societies/{societyId}/reports/{reportType}
Query: from=YYYY-MM-DD&to=YYYY-MM-DD&page=1&pageSize=20&sort=key&direction=asc|desc
Response 200:
{
  "items": [{ "<column-key>": "string" }],
  "columns": [{ "key": "string", "label": "string" }],
  "page": 1,
  "pageSize": 20,
  "total": 0
}

GET /societies/{societyId}/reports/{reportType}/export
Query: the same filters plus format=pdf|xlsx
Response 200: report file bytes.

GET /societies/{societyId}/notifications
Response 200: the existing { items, page, pageSize, total } notification shape.

GET /societies/{societyId}/notifications/email-failures
Response 200:
{
  "items": [{
    "id": "uuid",
    "notificationId": "uuid",
    "recipientUserId": "string",
    "eventType": "string",
    "reason": "string",
    "occurredAt": "timestamp"
  }],
  "page": 1,
  "pageSize": 20,
  "total": 0
}
```

Supported report types and concrete columns are:

- `collection`: `flatId`, `flatIdentifier`, `paymentDate`, `amount`, `mode`, `status`.
- `dues`: `invoiceId`, `flatId`, `flatIdentifier`, `issueDate`, `dueDate`, `billed`,
  `collected`, `outstanding`, `status`.
- `payment-history`: `paymentId`, `flatId`, `flatIdentifier`, `paymentDate`, `amount`, `mode`,
  `payerReference`, `externalReference`, `status`.
- `occupancy`: `flatId`, `flatIdentifier`, `type`, `area`, `occupancyStatus`, `occupants`,
  `asOfDate`.

Society Gmail secrets are configuration-only:
`Notifications:Email:Societies:{societyId}:SenderEmail`,
`Notifications:Email:Societies:{societyId}:AppPassword`, and optional
`Notifications:Email:Societies:{societyId}:SenderName`; plus
`Notifications:Email:Host`, `Notifications:Email:Port`, and
`Notifications:Email:EnableSsl`.
