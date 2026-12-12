# Research: Smart Society First Release

The choices below are proposed for planning. Business policies, service providers, approved
versions, and legal requirements remain owner decisions; this document does not supply legal
advice or authorize implementation.

## Application Structure and Stack

**Decision**: Use React with TypeScript and an ASP.NET Core .NET 10 modular monolith, backed
by PostgreSQL and EF Core, as identified in the product brief and constitution. Organize
modules by use case and maintain one deployment boundary.

**Rationale**: The mandated frontend/backend and explicitly requested database support a
single coherent first release without introducing distributed operations.

**Alternatives considered**: Angular conflicts with the constitution; microservices introduce
unnecessary operational complexity.

## Identity, Authorization and Society Isolation

**Decision**: Use ASP.NET Core Identity with short-lived JWT access tokens and rotating
refresh credentials, as proposed in the brief. Keep access tokens in memory rather than
persistent browser storage. Protect refresh credentials with Secure, HttpOnly, SameSite
cookies, explicit origin controls and antiforgery protection for cookie-authenticated state
changes. Enforce server-side society membership, role permission, and record-level access;
never trust a client-selected society without server verification. Deny by default, including
for a platform administrator without a society role.

**Rationale**: Tokens support the requested client/API design, while cookie and antiforgery
controls reduce exposure of refresh credentials. Permission and resource checks are both
needed for privacy and tenant isolation.

**Alternatives considered**: Unrestricted platform administrator access violates the spec.
Long-lived browser-stored bearer tokens increase exposure. A server-side cookie-only session
is a viable alternative but differs from the requested token approach.

**Sources**: [Microsoft resource-based authorization](https://learn.microsoft.com/en-us/aspnet/core/security/authorization/resource-based?view=aspnetcore-10.0);
[Microsoft CSRF guidance](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0).

## Financial Consistency and Retries

**Decision**: Use exact decimal amounts, transactional financial writes and append-only
correction records. Enforce society-scoped foreign keys and invoice uniqueness in the database.
Serialize conflicting operations on a flat's financial records, and commit payment, allocations,
audit and idempotency outcome atomically. Scope each submission key by society, actor and
operation; replay only after authorization and reject reuse with different content.

**Rationale**: Database constraints and concurrency control protect invariants even when
requests overlap or are retried.

**Alternatives considered**: Frontend-only checks and nontransactional read-then-write logic
cannot protect against overlapping requests. Floating point is unsuitable for exact balances.

**Source**: [PostgreSQL transaction isolation](https://www.postgresql.org/docs/current/transaction-iso.html).

## Runtime Penalty and Payment Correction

**Decision**: Store the society's effective fixed monthly penalty policy and actual penalty
settlements, but do not store projected accrued penalty. For every authorized read, calculate
late-month boundaries after the invoice due date through the India-local calculation date,
counting a partial late month once the due date has passed. Continue accrual while original invoice charges remain outstanding; stop adding future
months when original charges are fully settled, while retaining previously accrued unpaid
penalty. For payment recording, calculate as of `paymentDate`, settle available penalty before
original charges, and atomically record a penalty-settlement fact. For cancellation or
replacement, reverse the original settlements and recalculate using the replacement date.

**Rationale**: Runtime projection prevents stale or rapidly changing penalty balances from
being copied onto invoices and keeps invoice pages consistent over time. Persisting only actual
settlements and policy preserves the auditability and reversibility required by financial
records. Fixed late-month boundaries avoid the escalating triangular formula.

**Alternatives considered**: Storing one penalty invoice line per month would make runtime
values stale and require a recurring batch process. The triangular formula penalized later
months more heavily and conflicts with the approved "fixed amount per missed month" rule.

## Missed-Month Convention

**Decision**: The first missed month begins the day after the due date and is counted once even
when the calculation occurs partway through that late month. For later boundaries, use the
same calendar day or the target month's final calendar day when the original day does not exist.

**Rationale**: This matches the A-101 schedule of four, three, two, one, and zero missed months
in May and gives a deterministic rule for January 31, February, and leap years.

## Private Documents and Notifications

**Decision**: Store attachments privately behind a storage interface; authorize each download,
enforce approved file types and size limits on the server, and generate storage names. The
owner approved a private persistent server folder and accepted the risk of not scanning
uploads for malware in the MVP. In-app notifications are required. The owner selected Gmail
for email delivery, using each society's Gmail account and app password; delivery failures
must be visible to an authorized administrator.

**Rationale**: Attachments may include sensitive personal information; controlled storage and
explicit delivery outcomes prevent public exposure and silent failure.

**Alternatives considered**: Public static files bypass record permissions. An unapproved
external storage or email provider would violate the constitution's technology constraint.
Malware scanning before storage is recommended by the source below but deferred by explicit
owner decision; unscanned uploads remain a security risk.

**Source**: [Microsoft file-upload guidance](https://learn.microsoft.com/en-us/aspnet/core/mvc/models/file-uploads?view=aspnetcore-10.0).

## Remaining Release Prerequisites

These are deployment and operational prerequisites rather than unresolved penalty-policy
decisions:

- Confirm document access details beyond the approved initial role matrix when those records
  are extended.
- Implement the approved legal-deletion process if a legally required deletion occurs.
- Configure the deployment path and access controls for private document storage and Gmail
  app passwords.
- Select and verify the production hosting environment, backup/recovery process, and runtime
  operations.

The runtime penalty design and payment-adjustment contract are approved and ready for task
breakdown and implementation. Test cases, including unit tests, remain deferred under the
constitution.
