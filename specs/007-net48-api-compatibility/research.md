# Phase 0 Research: .NET Framework 4.8 API Compatibility

## Shared target

- **Decision**: Retarget `SmartSociety.Domain` and `SmartSociety.Application` to
  `.NET Standard 2.0`.
- **Rationale**: .NET Standard 2.0 is consumable by both .NET Framework 4.8 and .NET
  10. It provides the required single shared asset rather than copied source or a
  duplicated model assembly.
- **Alternatives considered**: Multi-targeted libraries, .NET Standard 2.1, or linked
  source. .NET Standard 2.1 cannot be consumed by .NET Framework 4.8. Linked source
  produces separate contracts. Multi-targeting does not preserve one binary contract
  for the required boundary.

## Shared date representation

- **Decision**: Replace shared `System.DateOnly` use with a dedicated civil-date
  value object in Domain, with deterministic `YYYY-MM-DD` System.Text.Json and
  Newtonsoft.Json conversions.
- **Rationale**: `DateOnly` is unavailable to .NET Standard 2.0/.NET Framework 4.8.
  A shared value object prevents each host from interpreting local dates differently
  and preserves the browser-visible format.
- **Alternatives considered**: storing dates as strings, using nullable `DateTime`,
  or a netstandard `DateOnly` shim. Strings lose validation; `DateTime` risks timezone
  semantics; a shim in the `System` namespace would create type and serializer
  ambiguities on .NET 10.

## C# compatibility in shared projects

- **Decision**: Retain modern source syntax only where the compiler can lower it for
  .NET Standard 2.0, adding compatibility attributes for records and replacing
  framework-only APIs such as `ThrowIfNull`, `ThrowIfNullOrWhiteSpace`,
  `TimeProvider`, and primary constructors in shared code.
- **Rationale**: This minimizes source churn while preventing net48 from depending
  on runtime members absent from the target framework.
- **Alternatives considered**: downgrading all shared source to old C# syntax. This is
  unnecessary and increases maintenance noise.

## Shared business logic boundary

- **Decision**: Domain and Application are shared; the existing and new
  Infrastructure projects remain runtime-specific and implement common Application
  ports.
- **Rationale**: Current service implementations are in `SmartSociety.Infrastructure`
  and depend directly on EF Core 10, ASP.NET Core Identity, and `TimeProvider`.
  Sharing Domain/Application alone initially shares only contracts, so orchestration
  that is truly business behavior must be extracted into Application behind ports.
- **Alternatives considered**: copying Infrastructure, downgrading EF Core and
  ASP.NET Core Identity packages in the current project, or making the existing
  Infrastructure multi-targeted. Copying creates drift. Downgrading or multi-targeting
  couples the net10 host to end-of-life APIs and risks current EF migrations.

## New web host

- **Decision**: Use ASP.NET Web API 2 on .NET Framework 4.8 under IIS.
- **Rationale**: It is the native .NET Framework 4.8 hosting model and does not
  require the .NET 10 runtime on the constrained server. The new project can map the
  existing HTTP contract without retaining ASP.NET Core Minimal API hosting.
- **Alternatives considered**: ASP.NET Core 2.x on .NET Framework, self-hosted
  Kestrel, or requiring Hosting Bundle installation. ASP.NET Core 2.x is outside
  mainstream security support, and self-hosting still does not remove unsupported
  runtime concerns. Requiring another runtime contradicts the hosting constraint.

## Dependency injection and middleware

- **Decision**: Use a .NET Framework-compatible DI container or a small explicit
  ASP.NET Web API dependency resolver, with request-scoped Infrastructure instances.
- **Rationale**: Application services and ports must have the same lifetimes as the
  current host; never share a tracked database connection or unit of work across
  requests.
- **Alternatives considered**: static service locators or singleton persistence
  adapters. Both create hidden global state and unsafe concurrency behavior.

## PostgreSQL and migrations

**Update**: Production schema changes use reviewed one-time SQL scripts.
EF Core migrations are for development, and the net48 host no longer checks
migration history or validates schema at startup. The following records the
original decision and rationale.

- **Decision**: Keep EF Core 10 and Npgsql migrations in the current Infrastructure as
  the sole schema authority. The net48 adapter uses parameterized Npgsql commands or
  a lightweight mapper against that schema and performs a read-only schema compatibility
  check at startup.
- **Rationale**: The current migration history, generated model snapshot, PostgreSQL
  checks, and composite relationships are already authoritative. The net48 host does
  not need to own an ORM model to expose the same records.
- **Alternatives considered**: Entity Framework 6/Npgsql, EF Core 3.1/Npgsql, or
  generating a second migration history. EF6 maps legacy date/identity constructs
  differently. EF Core 3.1 is outside current security support and would require a
  second schema model. A second migration history risks concurrent schema drift.

## Identity and password compatibility

- **Decision**: Read and update the existing ASP.NET Core Identity tables; verify and
  create hashes with an ASP.NET Core Identity password-verification implementation
  that can run on .NET Framework, not ASP.NET Identity 2 hashing.
- **Rationale**: Existing user password hashes and role tables must continue to work.
  ASP.NET Identity 2 uses a different password format and would require password
  resets or insecure migration logic.
- **Alternatives considered**: replacing Identity storage, supporting dual hash
  formats, or a one-time password reset. All add avoidable migration and operational
  risk for a compatibility host.

## JWT, refresh sessions, and antiforgery

- **Decision**: Issue and validate the same JWT format, claims, signing key, issuer,
  audience, expiration, and session identifier. Keep refresh tokens in the existing
  database and preserve the existing cookie path, Secure/HttpOnly/SameSite behavior.
  Use a net48-native antiforgery implementation that exposes the same request/response
  contract.
- **Rationale**: Tokens must be accepted by either host while each host independently
  rechecks session and account state.
- **Alternatives considered**: separate token keys or framework-specific sessions.
  These would break host interchangeability and frontend behavior.

## HTTP and JSON compatibility

- **Decision**: Treat the existing route inventory and wire behavior as the source of
  truth. Configure camel-case JSON, ISO civil dates, string enum behavior where
  currently exposed, UTF-8, Problem Details-compatible errors, and explicit file
  headers in the net48 host.
- **Rationale**: The current React frontend depends on status, field names, query
  binding, multipart upload, and binary responses; an object-model rewrite is not an
  acceptable compatibility implementation.
- **Alternatives considered**: adapting the frontend per host or exposing a v2 API.
  The feature requires no frontend rewrite for basic features.

## Rate limiting and concurrency

- **Decision**: Implement an in-process fixed-window limiter in the net48 host matching
  the current 120/minute global and 20/minute authentication limits. Financial
  concurrency remains protected by PostgreSQL transactions and unique submission
  identifiers.
- **Rationale**: The current specification explicitly assumes a single-server
  deployment. Database constraints provide stronger financial consistency than
  process-local counters.
- **Alternatives considered**: IIS Dynamic IP Restrictions or shared distributed
  counters. Neither is guaranteed on the restricted host, and distributed rate
  limiting is not needed for the stated deployment.

## Build and deployment model

- **Decision**: Build and publish the new host independently with MSBuild/Visual
  Studio .NET Framework tooling. It can share the solution but not the .NET 10 publish
  output. Deploy it in IIS through its own application pool/site.
- **Rationale**: Independent artifacts let operators replace or remove the net48 host
  without affecting `SmartSociety.Api`.
- **Alternatives considered**: a single combined publish output or retargeting the
  solution. Combined outputs create dependency and runtime conflicts; retargeting
  violates FR-002.

## Constitution exception

- **Decision**: Treat the owner-approved exception to the .NET 10-only backend rule as
  a hard implementation gate.
- **Rationale**: The requested host directly conflicts with the current constitution.
  Planning can define the safe migration, but implementation and production support
  require an explicit project decision.
- **Alternatives considered**: modifying the constitution immediately or treating the
  request as implicit approval. The governance section requires an explicit approved
  exception and impact record.

## Implemented boundary review

The implementation matches the approved boundary:

| Layer | Authoritative implementation | Permitted runtime-specific responsibility |
|---|---|---|
| Domain | One `SmartSociety.Domain` `netstandard2.0` assembly | None |
| Application | One `SmartSociety.Application` `netstandard2.0` assembly | None; workflows, authorization composition, civil-date behavior, validation, and financial orchestration remain shared |
| Existing Infrastructure | `SmartSociety.Infrastructure` on .NET 10 | EF Core 10, Identity, filesystem, notifications, exports, transactions, and migrations |
| Net48 Infrastructure | `SmartSocietynet48.Infrastructure` on .NET Framework 4.8 | Npgsql/Dapper ports, identity-table adapter, IIS-compatible files, and notifications/transactions only |
| Existing host | `SmartSociety.Api` on .NET 10 | ASP.NET Core hosting, routing, serialization, middleware, and dependency injection |
| Net48 host | `SmartSocietynet48.Api` on .NET Framework 4.8 | ASP.NET Web API routing, IIS/SYSTEM.Web hosting, security handlers, and serialization |

Static inspection found no Domain/Application rule copy in the net48
Infrastructure or controllers, no `DateOnly` in the shared compatibility
surface, and no reference from the existing API/Infrastructure projects to a
net48 project. Runtime-specific SQL and document/notification code remains
adapter-only behind shared Application contracts.

The rejected alternatives remain rejected after implementation:

- Retargeting the existing API would violate FR-002 and remove the supported
  .NET 10 path.
- EF6, EF Core 3.1, or a second migration history would duplicate schema
  authority or depend on unsupported stacks.
- Copying Infrastructure would duplicate security and financial behavior.
- ASP.NET Core 2.x/self-hosting would retain unsupported or extra runtime
  requirements instead of using the requested native IIS/.NET Framework path.
- Linked/shared source for Domain/Application would produce separate compiled
  contracts rather than the one authoritative `netstandard2.0` asset.

## Build and static-review evidence

On 2026-12-24:

- the complete Release solution built with zero errors and zero warnings;
- direct Release publishes of `SmartSociety.Api` and
  `SmartSocietynet48.Api` succeeded independently;
- the current publish graph contained no net48 project or assembly;
- a direct .NET 10 publish with both net48 source directories absent matched
  the normal 38-file path and SHA-256 set;
- all EF migration files remained under
  `SmartSociety.Infrastructure/Persistence/Migrations`, while the net48 host
  retained only a read-only schema-version query;
- the contract contained 72 method/path entries and static source inventories
  matched all 72 on both hosts with no approved route exception.

This evidence does not replace configured IIS/PostgreSQL, cross-host state,
rollback, or route-latency observations. Those remain deferred to the
environment-dependent tasks in `tasks.md`.
