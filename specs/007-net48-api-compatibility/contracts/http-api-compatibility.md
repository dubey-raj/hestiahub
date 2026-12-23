# HTTP API Compatibility Contract

## General contract

`SmartSocietynet48.Api` exposes the same public contract as `SmartSociety.Api`:

- Base path remains `/api/v1`.
- HTTPS is mandatory.
- JSON property names use the current browser-facing camel case.
- Civil dates use `YYYY-MM-DD`.
- Decimal, pagination, enum, and nullable-field behavior matches the existing API.
- Protected routes return 401/403 semantics equivalent to the current host.
- Validation and operational errors use Problem Details fields without exposing
  secrets, SQL, stacks, or sensitive infrastructure details.
- File responses preserve content type, length, and attachment filename behavior.
- Existing refresh cookie, antiforgery, CORS, and bearer-token flows remain unchanged
  from the client's perspective.

## Authentication

| Method | Path | Contract emphasis |
|--------|------|-------------------|
| GET | `/api/v1/auth/antiforgery` | Returns `requestToken`; sets secure token cookie |
| POST | `/api/v1/auth/login` | Antiforgery + credentials; access token + secure refresh cookie |
| POST | `/api/v1/auth/refresh` | Antiforgery + refresh cookie; atomic token rotation |
| POST | `/api/v1/auth/logout` | Antiforgery; revokes cookie session; optional bearer match |
| GET | `/api/v1/auth/session` | Authenticated session check |

## Society profile and platform

| Method | Path |
|--------|------|
| GET | `/api/v1/platform/dashboard` |
| GET | `/api/v1/me/societies` |
| GET | `/api/v1/societies` |
| POST | `/api/v1/societies` |
| GET | `/api/v1/societies/{societyId}` |
| PATCH | `/api/v1/societies/{societyId}` |
| POST | `/api/v1/societies/{societyId}/initial-administrator` |
| POST | `/api/v1/societies/{societyId}/users` |
| GET | `/api/v1/societies/{societyId}/users/options` |
| GET | `/api/v1/societies/{societyId}/my-flats` |

## Premises, membership, and permissions

| Method | Path |
|--------|------|
| GET | `/api/v1/societies/{societyId}/buildings` |
| POST | `/api/v1/societies/{societyId}/buildings` |
| GET | `/api/v1/societies/{societyId}/wings` |
| POST | `/api/v1/societies/{societyId}/wings` |
| GET | `/api/v1/societies/{societyId}/floors` |
| POST | `/api/v1/societies/{societyId}/floors` |
| GET | `/api/v1/societies/{societyId}/flats` |
| POST | `/api/v1/societies/{societyId}/flats` |
| GET | `/api/v1/societies/{societyId}/flats/{flatId}` |
| PATCH | `/api/v1/societies/{societyId}/flats/{flatId}` |
| GET | `/api/v1/societies/{societyId}/memberships` |
| POST | `/api/v1/societies/{societyId}/memberships` |
| GET | `/api/v1/societies/{societyId}/permissions` |
| PUT | `/api/v1/societies/{societyId}/permissions` |

## Residents and documents

| Method | Path |
|--------|------|
| GET | `/api/v1/societies/{societyId}/residents` |
| POST | `/api/v1/societies/{societyId}/residents` |
| GET | `/api/v1/societies/{societyId}/residents/{residentId}` |
| PATCH | `/api/v1/societies/{societyId}/residents/{residentId}` |
| GET | `/api/v1/societies/{societyId}/residents/{residentId}/family` |
| POST | `/api/v1/societies/{societyId}/residents/{residentId}/family` |
| GET | `/api/v1/societies/{societyId}/flats/{flatId}/ownerships` |
| POST | `/api/v1/societies/{societyId}/flats/{flatId}/ownerships` |
| GET | `/api/v1/societies/{societyId}/flats/{flatId}/occupancies` |
| POST | `/api/v1/societies/{societyId}/flats/{flatId}/occupancies` |
| GET | `/api/v1/societies/{societyId}/flat-relationships` |
| GET | `/api/v1/societies/{societyId}/directory-visibility` |
| PUT | `/api/v1/societies/{societyId}/directory-visibility` |
| POST | `/api/v1/societies/{societyId}/documents` |
| GET | `/api/v1/societies/{societyId}/documents/{documentId}` |

Multipart upload remains limited to the existing owner/media/signature/size contract.

## Billing

| Method | Path |
|--------|------|
| GET | `/api/v1/societies/{societyId}/charge-rules` |
| POST | `/api/v1/societies/{societyId}/charge-rules` |
| GET | `/api/v1/societies/{societyId}/billing-cycles` |
| POST | `/api/v1/societies/{societyId}/billing-cycles` |
| GET | `/api/v1/societies/{societyId}/penalty-policy` |
| PUT | `/api/v1/societies/{societyId}/penalty-policy` |
| POST | `/api/v1/societies/{societyId}/invoices/generate` |
| GET | `/api/v1/societies/{societyId}/invoices` |
| GET | `/api/v1/societies/{societyId}/invoices/{invoiceId}` |
| PUT | `/api/v1/societies/{societyId}/invoices/{invoiceId}/upi-payment-request` |
| GET | `/api/v1/societies/{societyId}/invoices/{invoiceId}/pdf` |

## Payments

| Method | Path |
|--------|------|
| POST | `/api/v1/societies/{societyId}/payments` |
| GET | `/api/v1/societies/{societyId}/payments` |
| GET | `/api/v1/societies/{societyId}/upi-payment-requests/{reference}` |
| POST | `/api/v1/societies/{societyId}/payment-reconciliations` |
| GET | `/api/v1/societies/{societyId}/payments/{paymentId}/receipt-details` |
| GET | `/api/v1/societies/{societyId}/payments/{paymentId}/receipt` |
| GET | `/api/v1/societies/{societyId}/flats/{flatId}/balance` |
| POST | `/api/v1/societies/{societyId}/financial-adjustments` |
| GET | `/api/v1/societies/{societyId}/financial-adjustments` |

## Reports and notifications

| Method | Path |
|--------|------|
| GET | `/api/v1/societies/{societyId}/dashboard` |
| GET | `/api/v1/societies/{societyId}/reports/{reportType}` |
| GET | `/api/v1/societies/{societyId}/reports/{reportType}/export` |
| GET | `/api/v1/societies/{societyId}/notifications/email-failures` |
| GET | `/api/v1/me/notifications` |
| PATCH | `/api/v1/me/notifications/read` |
| PATCH | `/api/v1/me/notifications/{notificationId}/read` |
| DELETE | `/api/v1/me/notifications/{notificationId}` |

## Compatibility verification

Every route is verified for:

1. Anonymous, valid, expired, revoked, locked, and unauthorized principals.
2. Valid and invalid route/query/body values.
3. Status, headers, JSON/binary shape, and audit result.
4. Persisted state visible from the other host.
5. Financial replay/conflict semantics where applicable.

## Implementation inventory review (2026-12-24)

The contract inventory contains **72 method/path combinations**: 5 authentication,
10 society/platform, 14 premises/membership/permission, 15 resident/document, 11
billing, 9 payment, and 8 report/notification routes.

Static registration inventory matched all 72 combinations in:

- the ASP.NET Core mappings in `SmartSociety.Api`; and
- the ASP.NET Web API attribute routes in `SmartSocietynet48.Api`.

There is no missing or additional public route and therefore **no approved route
exception**. Route constraints such as `:guid` are implementation details; they
do not change the browser-visible method/path contract. The two empty-suffix
society routes in the Web API host resolve to the contract paths without a
trailing slash.

This static review confirms route registration, not live response parity. T074,
T081, T091, and T092 remain environment-dependent and require configured IIS,
PostgreSQL, representative requests, and latency observations before the route
contract can be treated as fully exercised.
