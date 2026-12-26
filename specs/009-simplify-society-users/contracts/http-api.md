# HTTP Contract: Both API Hosts

## Contract Policy

The .NET 10 minimal API and net48 Web API expose the same `/api/v1` resource names,
JSON property names, status codes, and authorization behavior. Differences in host
internals are not visible to clients. Existing routes not listed here retain
their current behavior unless explicitly described as a compatibility projection.

Errors use the existing problem/validation format. Error bodies never include
passwords, password hashes, reset values, full personal contact details, or
database details.

## Authentication

### Sign in

`POST /api/v1/auth/login`

```json
{
  "username": "greenfields_admin",
  "password": "temporary-or-current-value"
}
```

Normal response:

```json
{
  "accessToken": "jwt",
  "expiresAt": "2026-12-26T12:15:00Z"
}
```

Forced-change response:

```json
{
  "passwordChangeRequired": true
}
```

When a change is required, no normal access token or refresh session is issued.

### Change password

`POST /api/v1/auth/password/change`

```json
{
  "username": "greenfields_a_101",
  "currentPassword": "current-value",
  "newPassword": "new-value"
}
```

- `204`: changed; the previous password and active refresh sessions are invalid.
- `400`: invalid current credential or policy failure.

This endpoint is rate-limited and can be used for voluntary and mandatory changes.

### Platform reset

`POST /api/v1/platform/accounts/{userId}/password/reset`

Authorization: PlatformAdministrator.

Response, returned only to the authorized caller:

```json
{
  "temporaryPassword": "generated-value",
  "passwordChangeRequired": true
}
```

The existing password and refresh sessions are invalidated. Response logging and
audit storage must redact `temporaryPassword`.

## Society Creation

`POST /api/v1/societies`

```json
{
  "prefix": "greenfields",
  "name": "Greenfields Society",
  "address": "Society address",
  "financialYearDefinition": "April-March"
}
```

`201`:

```json
{
  "id": "guid",
  "name": "Greenfields Society",
  "administrator": {
    "userId": "guid",
    "username": "greenfields_admin",
    "temporaryPassword": "generated-value",
    "passwordChangeRequired": true
  }
}
```

Society and administrator creation are atomic. The old separate
`/{societyId}/initial-administrator` route remains for transition but reports a
conflict after the automatic account exists.

## Committee and Society Accounts

`POST /api/v1/societies/{societyId}/accounts`

```json
{
  "username": "greenfields_secretary",
  "role": "CommitteeMember",
  "effectiveFrom": "2026-12-26",
  "effectiveUntil": null
}
```

The server derives and validates committee usernames from the society prefix for
standard secretary/treasurer accounts. The response includes a one-time temporary
password. Email is not accepted as the identity.

## Unit Status

`PATCH /api/v1/societies/{societyId}/flats/{flatId}/status`

```json
{
  "status": "SocietyOwned",
  "reason": "Transferred to society ownership"
}
```

Statuses: `Vacant`, `OccupiedOwner`, `OccupiedTenant`, `Unsold`, `SocietyOwned`.

The server rejects a status that conflicts with an active assignment. Changes
affect future invoice recipient resolution only.

## Primary Resident Assignment

`POST /api/v1/societies/{societyId}/flats/{flatId}/primary-resident`

```json
{
  "username": "greenfields_tower1_a_101",
  "fullName": "Resident Name",
  "email": "optional-contact@example.test",
  "phone": "optional",
  "kind": "Owner",
  "effectiveFrom": "2026-12-26",
  "reason": "Ownership transfer",
  "approvalRequestId": null
}
```

For a tenant, `approvalRequestId` is required and must be approved.

`201` returns the person, account identifier and username, assignment, one-time
temporary password, and effective unit status. The operation ends any prior primary
assignment and prevents overlaps.

`GET /api/v1/societies/{societyId}/flats/{flatId}/household`

Returns one current primary assignment, its person, account status, household
members, and historical assignments in one response.

## Household Members

`POST /api/v1/societies/{societyId}/flats/{flatId}/household/members`

```json
{
  "name": "Family Member",
  "relationship": "Spouse",
  "contactEmail": null,
  "contactPhone": null,
  "effectiveFrom": "2026-12-26"
}
```

Household member creation and update do not create an account. Only the active
primary resident, society administrator, or explicitly authorized committee role
may mutate this collection.

## Tenant Requests

`POST /api/v1/societies/{societyId}/tenant-requests`

```json
{
  "flatId": "guid",
  "username": "greenfields_tower1_a_101",
  "fullName": "Tenant Name",
  "email": "optional-contact@example.test",
  "phone": "optional",
  "effectiveFrom": "2027-01-01",
  "effectiveUntil": "2027-12-31",
  "reason": "Lease onboarding"
}
```

`POST /api/v1/societies/{societyId}/tenant-requests/bulk`

```json
{
  "items": [
    {
      "flatId": "guid",
      "username": "greenfields_tower1_a_101",
      "fullName": "Tenant Name",
      "email": null,
      "phone": null,
      "effectiveFrom": "2027-01-01",
      "effectiveUntil": "2027-12-31",
      "reason": "Lease onboarding"
    }
  ]
}
```

Bulk submission validates each item independently and returns item-level outcomes
without approving any item.

`POST /api/v1/societies/{societyId}/tenant-requests/{requestId}/decision`

```json
{
  "decision": "Approved",
  "reason": "Lease verified"
}
```

Authorization: managing CommitteeMember. Rejection requires a reason. Approval
cannot create overlapping assignments and returns the assignment planned or
activated for the effective date.

## Compatibility Endpoints

### Residents

Existing `/residents` endpoints remain available and represent Person Profiles.
Responses retain old JSON fields for client compatibility, while the new frontend
uses person-oriented labels. A `userId` field appears only when an account exists.

### Ownership and Occupancy

Existing `/flats/{flatId}/ownerships` and `/flats/{flatId}/occupancies` GET routes
project the canonical history. Their POST routes must delegate to the assignment
service and enforce one active primary rule; they must never insert a raw
Ownership/Occupancy row independently.

### Email login compatibility

The login transport accepts only `username`. For an explicitly configured migration
window, the old DTO field may be mapped to `username`, but the system never performs
an email-index lookup. Existing legacy accounts can therefore sign in only through
the current stored `UserName` value until their account is reconciled.
