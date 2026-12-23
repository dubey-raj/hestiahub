# Application Ports Contract

## Purpose

The Domain and Application assemblies may be consumed by both runtime hosts. Each
port below is implemented by the active Infrastructure adapter. Port contracts must
not expose EF Core, ASP.NET Core request types, `System.Web`, Npgsql, file-system
classes, or HTTP response types.

## Shared workflow boundary

Runtime-neutral validation and orchestration live in the Application workflow
classes for societies, residents/documents, billing/payments, reports/notifications,
and financial submissions. A host adapter may:

- query or mutate its runtime's persistence implementation;
- perform EF Core/Npgsql, filesystem, PDF/XLSX, QR, and email I/O;
- map persisted/runtime entities to Application records;
- provide a transaction/unit-of-work implementation; and
- perform post-commit dispatch after the shared workflow has classified the result.

An adapter must not copy these decisions: identity and role resolution rules,
effective civil-date checks, overlap validation, file signature/media rules, charge
and penalty arithmetic, payment allocation/correction rules, financial-year and
report filtering/sorting rules, notification transition rules, or financial replay and
conflict handling. The future `SmartSocietynet48` projects are adapter-only consumers
of the Domain/Application assemblies and must not contain a second business-rule
implementation.

## Cross-cutting ports

### Clock

- Read current UTC instant.
- Convert to the application's India-local civil date through shared rules.

### Audit writer

- Stage one audit event in the current unit of work.
- Stage and persist actor, society, resource, action, result, trace identifier, and
  timestamp without exposing sensitive payloads.

### Unit of work

- Begin/commit/roll back one transaction.
- Report whether pending writes exist.
- Reject workflows that attempt a commit from an inner operation.

### Identity store

- Find active user by identifier or normalized email.
- Read roles and lockout state.
- Verify an existing Core Identity password hash.
- Create users and assign roles for the existing platform/society workflows.

### Session store

- Create a refresh session using a hashed token.
- Atomically rotate a valid token.
- Atomically revoke a valid token.
- Validate an active session for JWT use.

## Domain ports

### Society store

- Society CRUD/profile operations.
- Premises and membership reads/writes.
- Role assignment and permission reads/writes.
- Effective-role resolution as of an application civil date.

### Resident store

- Resident, family, ownership, occupancy, flat relationship, and directory-rule
  queries and mutations.
- Society and record-boundary predicates for resource authorization.

### Document store

- Validate supported file metadata and signature.
- Atomically stage final storage and metadata.
- Open stored content with media type, filename, and expected length.
- Remove temporary/final files after a failed workflow.

### Billing store

- Charge rules, billing cycles, invoices, penalty policy, penalties, invoice request
  references, and flat visibility queries.
- Atomic generation of invoices, lines, and financial submission outcomes.

### Payment store

- Payment, allocation, advance, balance, reconciliation, correction, and adjustment
  reads/writes.
- Deterministic ordering for allocation and history.

### Notification store

- User notifications, unread transitions, deletion rules, and delivery failures.
- Best-effort outbound email dispatch after financial commit.

### Report/export store

- Authorized dashboard/report data access.
- PDF/XLSX generation with the same columns, sorting, paging, filenames, and media
  types.

## Authorization contract

All protected workflows provide:

- Authenticated user identifier supplied by the host, never the request body.
- Society identifier.
- Resource type.
- Requested action.
- Resource identifier.

Application authorization:

1. Validates the request.
2. Resolves effective society roles for the actor.
3. Evaluates resource policies in deny-by-default order.
4. Returns a boolean decision without mutating persistence.
5. Requires the host to audit allowed and denied outcomes.

## Financial transaction contract

Inputs:

- Society, actor, operation, submission identifier, SHA-256 request fingerprint, trace.
- Read-only authorization callback.
- Mutation callback producing a successful status and canonical JSON body.

Results:

- `Committed`: persisted once and returns the produced outcome.
- `Replayed`: same identifier/fingerprint returns the prior outcome.
- `Conflict`: same identifier with different fingerprint.
- `Denied`: authorization failure with audit and no financial mutation.

Invariants:

- Authorization is evaluated inside the transaction before and after conflict insertion.
- A dirty unit of work is rejected.
- Financial changes, outcome, and audit commit together.
- External notification effects occur only after commit.

Implementation boundary:

- `FinancialTransactionWorkflow` in Application owns scope validation, clean-context
  enforcement, double authorization, fingerprint comparison, replay/conflict/denied
  classification, outcome validation, and audit ordering.
- `IFinancialTransactionStore` owns only the active transaction and persistence
  mechanics, including the current host's conflict-insert implementation.
- The EF Core 10 adapter retains PostgreSQL transaction locking and `ON CONFLICT`;
  financial business orchestration must not move back into that adapter.
