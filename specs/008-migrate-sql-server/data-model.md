# Data Model: SQL Server Migration

The current [EF model](../../backend/SmartSociety.Infrastructure/Persistence/SocietyDbContext.cs)
and shared Domain classes are the detailed source of truth. This is a new empty
database, not a transfer. Identity and domain IDs and relationships must be compatible
with both hosts; table/column inventories, nullability, constraints and seed data must
be derived from the complete current model rather than this summary alone.

## Entities and relationships

| Entity group | Key fields and relationships | Required invariant |
|---|---|---|
| Identity and refresh sessions | User and role IDs, normalized names, role membership; session ID, user ID, token hash, expiry and revocation | Unique normalized values and session identifiers; no seeded administrator. Existing authentication and rotation semantics remain. |
| Society and access | Society ID, name, address, financial year and status; membership links society and user; role assignments link membership; permissions link society, role, resource and action | Society/user membership and society/role/resource/action combinations remain unique; authorization is society-scoped. |
| Premises | Buildings, wings, floors and flats with IDs, society ownership, parent links, names/flat identifiers, area, parking and occupancy status | Preserve composite society-scoped relationships, uniqueness, valid occupancy, positive area and nonnegative parking checks. |
| Residents and relationships | Resident ID, society, optional user, name, contact and status; family members, ownerships and occupancies link residents and flats with effective dates | Preserve society ownership, valid status and effective date constraints; resident access remains authorized. |
| Documents | ID, society, owner type/ID, file name, media type, size, storage name, uploader and upload time | Unique storage name and authorized society access; only metadata is stored in the database; files remain protected separately. |
| Billing | Charge rules and penalty policies with dates, rates and version; billing cycles; invoices and lines with society, flat, cycle, status, amounts, currency and actor | Preserve unique society/flat/cycle/invoice-group combinations, date checks, decimal precision and current invoice status transitions. |
| Payment requests | ID, society, invoice, reference, amount, current status and creation/supersession times | Preserve unique references and at most one current request per invoice using an equivalent filtered unique index. |
| Payments and adjustments | Payment ID, society, flat, date, amount, mode, reference, status and actor; allocations, advance balances/movements, settlements, corrections and original snapshots | Preserve financial amounts, relationships, history, correction attribution and current recorded/reversed and movement transitions. |
| Financial submissions | ID, society, actor, operation, submission identifier, request fingerprint and stored outcome | Unique `(SocietyId, ActorId, Operation, SubmissionIdentifier)`; replay remains atomic with financial changes and audit. |
| Notifications | Recipient/society, channel, state, timestamps and delivery-failure details | Preserve existing recipient isolation, state transitions and failure visibility. |
| Audit | ID, optional society/actor/resource, action, resource type, time, outcome and trace ID | Preserve actor and society attribution, existing outcomes and protected transaction boundaries. |
| Schema baseline | Application-owned objects and, if used, the migration-history baseline | Script and future schema changes represent the same schema; history must not claim migrations that were not applied. |

## Mapping and integrity rules

- Preserve GUID identity, SQL Server `date` civil dates, offset-aware timestamps and
  explicit financial decimal precision/scale. Confirm nullable and default semantics
  for every field in both adapters.
- Store identity user and role IDs and their corresponding foreign keys as SQL Server
  `uniqueidentifier`; both hosts and external administrator provisioning use GUIDs,
  while client-facing identifiers remain strings.
- Identity external-login provider names and keys, and token provider names and token
  names, are limited to 128 characters. Reject longer values rather than truncating.
  EF stores these internal keys with a trailing U+0001 marker so their indexed
  comparisons distinguish trailing spaces; direct SQL writers must use that encoding.
- Convert PostgreSQL boolean checks and partial index predicates to valid SQL Server
  expressions; preserve filtered uniqueness and composite society foreign keys.
- Inventory SQL Server indexed-string byte limits and explicitly bound indexed
  columns without silently truncating accepted values. Match application validation.
- Specify comparison/collation rules for normalized identity names, user-visible text
  and external references, including case, accents, trailing spaces and nullable
  unique fields. Preserve existing observable behavior, including the distinction
  between identifiers that differ only by trailing spaces.
- Preserve existing retention and deletion policies and referential delete behavior;
  this change introduces no new retention period.
- Both hosts must use equivalent serialized finance operations and idempotent replay;
  an unsuccessful lock or transaction must not publish a committed outcome.
- Track the application-owned object manifest separately from unrelated existing
  objects; rebuilding the former must not remove or alter the latter.

## Constrained field index

The fields below identify the explicit field-level invariants summarized above; the
linked EF model remains authoritative for exact limits, checks and all additional
fields. Composite constraints apply to the listed fields together.

- `IdentityUser.NormalizedUserName` and `IdentityRole.NormalizedName`: identity
  uniqueness and comparison semantics; `RefreshSession.TokenHash`: required and unique.
- `SocietyMembership.SocietyId` and `SocietyMembership.UserId`: unique membership;
  `SocietyMembership.Status`: permitted status. `RolePermission.SocietyId`,
  `RolePermission.Role`, `RolePermission.Resource`, and `RolePermission.Action`:
  unique society-scoped permission.
- `Building.SocietyId` and `Building.Name`, `Wing.BuildingId` and `Wing.Name`,
  `Floor.WingId` and `Floor.Name`, and `Flat.FloorId` and `Flat.Identifier`: scoped
  uniqueness. `Flat.Area`, `Flat.ParkingCount`, `Flat.UsesSharedParking`, and
  `Flat.OccupancyStatus`: area, parking and occupancy checks.
- `Resident.Status`: valid status. `Ownership.EffectiveFrom` and
  `Ownership.EffectiveUntil`, and `Occupancy.MoveInDate` and `Occupancy.MoveOutDate`:
  valid date order.
- `Document.StorageName`: required unique storage name.
- `ChargeRule.Rate`, `ChargeRule.TaxRate`, `ChargeRule.EffectiveFrom`,
  `ChargeRule.EffectiveUntil`, and `ChargeRule.Version`: rates, precision and
  effective-date/version checks. `PenaltyPolicy.MonthlyAmount` and
  `PenaltyPolicy.TaxRate`: monetary precision and checks.
- `Invoice.SocietyId`, `Invoice.FlatId`, `Invoice.CycleId`, and `Invoice.InvoiceGroup`:
  unique invoice group per flat and cycle. `Invoice.Status`, `Invoice.Subtotal`,
  `Invoice.TaxTotal`, and `Invoice.Total`: status and financial precision.
- `InvoicePaymentRequest.SocietyId` and `InvoicePaymentRequest.Reference`: unique
  reference per society. `InvoicePaymentRequest.InvoiceId` and
  `InvoicePaymentRequest.IsCurrent`: filtered uniqueness per society and invoice.
  `InvoicePaymentRequest.Amount`, `InvoicePaymentRequest.Currency`, and
  `InvoicePaymentRequest.SupersededAt`: amount, currency and lifecycle checks.
- `Payment.Amount`, `Payment.Currency`, `Payment.ExternalReference`, and
  `Payment.Status`: monetary, currency, filtered reference and status rules.
  `PaymentAllocation.LineAmount`, `PaymentAllocation.TaxAmount`, and
  `PaymentAllocation.Amount`: precision and allocation consistency.
- `FinancialSubmission.SocietyId`, `FinancialSubmission.ActorId`,
  `FinancialSubmission.Operation`, and `FinancialSubmission.SubmissionIdentifier`:
  unique replay scope. `FinancialSubmission.RequestFingerprint`: required and bounded.
- `Notification.RecipientUserId`, `Notification.EventType`,
  `Notification.RelatedInvoiceId`, and `Notification.RelatedPaymentId`: recipient event
  uniqueness; `Notification.DeliveryState`: existing delivery lifecycle.
  `AuditEvent.Outcome`: permitted audit outcome.

## Lifecycle boundaries

Fresh setup creates schema and required reference data only; it creates no users or
societies. An external process supplies the initial administrator according to the
existing identity contract. Subsequent record lifecycle and authorization rules are
unchanged. Rerunning the setup script intentionally destroys all application-table
data, including audit and financial history.
