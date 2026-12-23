# Data Model: .NET Framework 4.8 API Compatibility

## Design principle

This feature adds no new business records by default. Both API hosts use the same
PostgreSQL schema and protected document storage. The design model below records the
compatibility boundaries and the existing persisted groups that adapters must preserve.

## Compatibility entities

### API Host

| Field | Meaning |
|-------|---------|
| Identity | `SmartSociety.Api` or `SmartSocietynet48.Api` |
| Runtime | .NET 10 or .NET Framework 4.8 |
| Hosting model | ASP.NET Core / IIS ASP.NET Web API 2 |
| Contract version | Existing `/api/v1` compatibility contract |

Validation:

- Each host is independently buildable and publishable.
- The net48 host never references the net10 host assembly.
- Both hosts expose the same route and response semantics.

### Shared Capability

| Field | Meaning |
|-------|---------|
| Domain rules | One shared authoritative implementation |
| Application workflows | One shared authoritative implementation |
| Required ports | Identity, persistence, files, notifications, time, transaction, export |
| Consumers | Both runtime hosts through their Infrastructure adapters |

Validation:

- Domain/Application types target .NET Standard 2.0.
- No host copies authorization, financial, validation, or response-model logic.
- Runtime-specific I/O is reached only through an Application port.

### Civil Date

| Field | Meaning |
|-------|---------|
| Year | Gregorian year |
| Month | 1-12 |
| Day | Valid day for year/month |
| Wire form | `YYYY-MM-DD` |
| Day order | Calendar-day comparison without timezone conversion |

Validation:

- Invalid calendar dates are rejected.
- Serialization is identical on both hosts.
- Day/month arithmetic preserves the current effective-date, invoice, payment, and
  occupancy behavior.
- EF Core 10 and net48 Infrastructure map the value to the same PostgreSQL date column.

### Runtime Infrastructure Adapter

| Field | Meaning |
|-------|---------|
| Runtime | The host framework it supports |
| Implemented ports | Application contracts backed by that runtime |
| Persistence owner | Existing EF Core 10 or net48 Npgsql adapter |
| Transaction scope | One request/unit of work |

Validation:

- Adapters are stateless across requests except configured services.
- Authorization callbacks used by financial operations are read-only.
- Adapters cannot modify the schema independently.
- Adapter errors map to the same safe client error categories.

### Compatibility Contract

| Field | Meaning |
|-------|---------|
| Route set | Every currently supported method/path |
| Inputs | Query, route, JSON, multipart, and cookie forms |
| Outputs | Status, headers, JSON/file body, Problem Details |
| Security | Authentication, CSRF, CORS, rate limit, authorization, audit |
| Persistence effects | Required rows/files and replay/conflict semantics |

State:

- Planned → implemented on net48 → verified for parity → approved for deployment.

## Existing persisted model groups

### Identity and Sessions

- `AspNetUsers`, `AspNetRoles`, role/user mappings, and related ASP.NET Core Identity
  tables.
- `RefreshSessions` with unique token hash, user reference, expiration, and revocation.

Compatibility rules:

- Password verification must understand existing Core Identity hashes.
- JWT `sub` and `sid` values map to the same identity and active session.
- New hashes must remain verifiable by the .NET 10 host.

### Society and Access

- `Societies`, `SocietyMemberships`, `SocietyRoleAssignments`, and `RolePermissions`.
- Society premises: `Buildings`, `Wings`, `Floors`, and `Flats`.

Compatibility rules:

- Membership and role effective dates use civil-date semantics.
- Society boundaries are enforced in every joined relationship.
- Existing status/role check constraints remain database invariants.

### Residents and Documents

- `Residents`, `FamilyMembers`, `Ownerships`, `Occupancies`, and
  `DirectoryVisibilities`.
- `Documents` metadata linked to a protected file outside the application roots.

Compatibility rules:

- Ownership/occupancy ranges cannot overlap contrary to existing rules.
- Document signature, size, filename, path traversal, and storage cleanup behavior is
  identical.
- The two hosts may use the same protected storage root only when their service
  identities have equivalent permissions.

### Billing and Financial Submissions

- `ChargeRules`, `PenaltyPolicies`, `BillingCycles`, `Invoices`, `InvoiceLines`,
  `PenaltySettlements`, and `InvoicePaymentRequests`.
- `FinancialSubmissions` storing actor, operation, submission identifier, fingerprint,
  status, and response body.

Compatibility rules:

- Submission reuse either replays the committed result or returns a conflict.
- Authorization is rechecked inside the transaction and cannot mutate data.
- Invoice and penalty calculations use shared civil-date arithmetic and decimal rules.

### Payments and Adjustments

- `Payments`, `PaymentAllocations`, `AdvanceBalances`, `AdvanceMovements`,
  `FinancialAdjustments`, and `FinancialAdjustmentAllocations`.

Compatibility rules:

- Corrections preserve the original records and snapshots.
- Flat balances and allocation ordering are identical.
- Transactions, idempotency, and audit writes roll back together.

### Notifications and Audit

- `Notifications`, `NotificationDeliveryFailures`, and `AuditEvents`.

Compatibility rules:

- Post-commit notifications are best-effort and never reverse committed financial
  effects.
- Audit failures follow existing request/connection behavior and never expose details
  to clients.
- Delivery failures and read/delete transitions remain observable across hosts.

## Schema ownership

1. Existing EF Core 10 migrations remain authoritative.
2. The net48 host validates required migrations/schema at startup.
3. The net48 host never calls `EnsureCreated`, applies migrations, drops objects, or
   changes constraints.
4. Database evolution is deployed before enabling a net48 build that depends on it.
