# Feature Specification: .NET Framework 4.8 API Compatibility

**Feature Branch**: Not created

**Created**: 2026-12-24

**Status**: Draft

**Input**: User description: "I need to migrate SmartSociety.Api to .net framework 4.8. Keep the current SmartSociety.Api as is.
- Create a new project for .net framework 4.8 with name SmartSocietynet48.Api
- Make other layers reusable and build those in .net standard compatible version so that same library can be used in .net 4.8 and .net as well."

## Clarifications

### Session 2026-12-24

- Q: Which non-API layers must be reusable as the same .NET Standard-compatible asset across both runtimes? → A: Option B - share Domain and Application; allow separate runtime-specific Infrastructure adapters.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Deploy an API on the Legacy-Compatible Server (Priority: P1)

An operator deploys a second API build to a web server that supports .NET Framework 4.8 so authorized users can access the same Smart Society capabilities without replacing or changing the existing SmartSociety.Api.

**Why this priority**: Deployment to the restricted server is the primary business need.

**Independent Test**: Publish the legacy-compatible API to a prepared .NET Framework 4.8 host, start it with valid production configuration, and complete a representative authorized user journey.

**Acceptance Scenarios**:

1. **Given** a prepared web server with the required .NET Framework 4.8 prerequisites, **When** an operator publishes the new SmartSocietynet48.Api, **Then** the application starts successfully with no reference to or modification of the existing SmartSociety.Api deployment.
2. **Given** valid production configuration and an authorized account, **When** a user signs in and requests a representative society record, **Then** the same access decision and business result are returned as by the existing API.
3. **Given** an invalid required setting, **When** the legacy-compatible API starts, **Then** startup fails clearly without exposing secrets or sensitive data.

---

### User Story 2 - Share Business Capabilities Across Both Runtimes (Priority: P1)

A maintainer changes an existing shared business capability once and can use that change from both the current API and the .NET Framework 4.8 API without duplicating its business rules.

**Why this priority**: Reusing the non-hosting layers prevents the two API versions from drifting in behavior, authorization, and financial rules.

**Independent Test**: Build a representative shared capability and reference the resulting shared assets from both API entry points without copying its business implementation.

**Acceptance Scenarios**:

1. **Given** an existing domain or application capability, **When** it is included in the shared compatibility work, **Then** both API entry points can consume the same compatible asset without duplicating its implementation.
2. **Given** a change to a shared validation, permission, or financial rule, **When** both API builds are produced, **Then** neither host requires a second copy of that rule.
3. **Given** a hosting, persistence, identity, document, or notification dependency that cannot operate on .NET Framework 4.8, **When** the compatibility boundary is assessed, **Then** that dependency is isolated behind an explicit runtime-specific Infrastructure adapter rather than changing shared behavior.

---

### User Story 3 - Preserve the Existing API (Priority: P1)

A developer continues to build, test, publish, and operate the current SmartSociety.Api without changing its deployment target, public behavior, or project identity.

**Why this priority**: The legacy-compatible option is additive and must not put the established .NET deployment at risk.

**Independent Test**: Produce the existing SmartSociety.Api after the compatibility work and compare its representative endpoints, configuration requirements, and published identity with the current baseline.

**Acceptance Scenarios**:

1. **Given** the compatibility work is complete, **When** the solution is built, **Then** the existing SmartSociety.Api remains a separate, buildable .NET 10 project with its existing name and hosting path.
2. **Given** both API projects are configured, **When** their representative business flows are compared, **Then** they produce equivalent status, authorization decisions, and business outcomes for the same inputs and persisted data.
3. **Given** the new API is removed from a deployment, **When** the existing API is started, **Then** it continues to operate without a dependency on the new project.

---

### Edge Cases

- A shared dependency supports the target runtime but not a current feature; the affected capability must be explicitly isolated or replaced without weakening behavior.
- A database migration created by either API must remain compatible with the other API using the same existing schema.
- Authentication, refresh-token, CSRF, CORS, upload, export, and file-storage behavior must fail safely when host features differ.
- A runtime-specific hosting feature must not force duplicated domain, application, authorization, or financial logic.
- Configuration required by one runtime must be documented separately without exposing its secrets to the other runtime.
- If a shared asset cannot honestly serve both runtimes, the specification must identify the boundary and require equivalent observable behavior rather than unsafe source sharing.
- Concurrent deployment of both APIs must not corrupt financial records, audit history, documents, or identity sessions.
- Framework support limitations or end-of-life security conditions must be documented as an operational constraint before production approval.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The solution MUST add a separate API project named `SmartSocietynet48.Api` for deployment to a .NET Framework 4.8 host.
- **FR-002**: The existing `SmartSociety.Api` project MUST remain unchanged in identity and target runtime and MUST continue to build and deploy independently.
- **FR-003**: The new API MUST preserve the existing Smart Society business scope, including society access, residents, documents, billing, payments, reports, notifications, auditing, and authorization behavior.
- **FR-004**: The Domain and Application layers MUST each have a single compatible representation consumed by both API entry points; duplicated domain or application business implementations are prohibited.
- **FR-005**: Infrastructure concerns, including hosting, persistence, identity, document storage, and notifications, MAY use runtime-specific adapters while preserving the same Application contracts and observable behavior.
- **FR-006**: Both API entry points MUST use the same logical persisted records, constraints, and history, and changes made through either entry point MUST be valid and visible to the other.
- **FR-007**: The new API MUST preserve existing security requirements, including role- and society-based authorization, protected financial operations, safe errors, secret handling, HTTPS, and auditability.
- **FR-008**: The new API MUST preserve the current client contract for all supported routes, request fields, response shapes, status behavior, and authentication flows unless an explicitly approved migration contract records an unavoidable exception.
- **FR-009**: Shared compatibility assets MUST be consumable by both .NET Framework 4.8 and the current .NET deployment without requiring callers to duplicate generated types or business behavior.
- **FR-010**: Build and deployment workflows MUST be able to produce the existing API and the new API independently.
- **FR-011**: Documentation MUST identify the prerequisites, configuration, runtime-specific limitations, deployment steps, and verification steps for the .NET Framework 4.8 API without replacing the existing API guidance.
- **FR-012**: Any difference in runtime capability MUST fail closed and MUST NOT bypass authorization, audit, transaction, upload, or data-integrity controls.
- **FR-013**: The new project MUST NOT require changing the current frontend to select basic application features; any deployment-specific routing or address configuration MUST remain operational configuration.
- **FR-014**: Production enablement of the .NET Framework 4.8 path MUST require the constitutional exception to the .NET 10-only backend constraint, including its security and support implications, to be approved by the project owner.

### Functional requirement implementation review (2026-12-24)

| Requirement | Static/build evidence | Review result |
|---|---|---|
| FR-001 | Separate `SmartSocietynet48.Api` project targets `net48` and publishes with the Compatibility IIS profile. | Verified |
| FR-002 | `SmartSociety.Api` remains `net10.0` and independently published; no net48 project/assembly reference exists in its graph, and publishing with both net48 source directories absent produced the same 38-file path/SHA-256 set. | Verified |
| FR-003 | Net48 controllers and adapters cover the current authentication, society, resident/document, financial, report, notification, and audit modules. | Implemented; live parity remains pending |
| FR-004 | Domain and Application each have one `netstandard2.0` representation consumed by both hosts; no duplicated shared implementation was found in net48. | Verified |
| FR-005 | Current EF Core and net48 Npgsql/identity/file/notification concerns implement shared ports behind runtime adapters. | Verified |
| FR-006 | Both hosts address the same PostgreSQL schema and document configuration; the existing EF project is the sole migration owner. | Implemented; live shared-state write/read remains pending |
| FR-007 | Static review found validated-principal identity, deny-by-default society policies, safe errors/audits, parameterized persistence, HTTPS checks, and privacy-safe logging. | Static review passed; live checks remain pending |
| FR-008 | Both route inventories contain all 72 contract method/path pairs; no approved exception was required. | Static route parity verified; live shape/status checks remain pending |
| FR-009 | Both host builds consume the same Domain/Application `netstandard2.0` binaries without caller-generated type copies. | Verified |
| FR-010 | The solution built with zero errors/warnings and each API published directly through its own project. | Verified |
| FR-011 | Backend, deployment, net48 configuration, compatibility, research, route, and quickstart documentation were updated. | Verified |
| FR-012 | Missing settings fail configuration, endpoints fail closed, schema mismatch prevents enablement, and protected mutations use transaction/authorization checks. | Static review passed; live failure paths remain pending |
| FR-013 | The net48 host maps the established `/api/v1` routes and no frontend selection change is required. | Verified statically |
| FR-014 | The owner-approved exception is recorded for this additive implementation, with production support and live-operation gates explicitly unresolved. | Implementation exception verified; production enablement not granted |

The review found no build-time or static preservation blocker. It does **not**
mark T074, T081, T091, or T092 complete because configured IIS/PostgreSQL,
cross-host persistence, latency, and complete manual observations were not
available.

### Key Entities

- **API host**: One of the independently buildable and deployable entry points through which users and operators access Smart Society behavior.
- **Shared capability**: Domain or Application behavior with one authoritative compatible implementation consumed by both API hosts.
- **Runtime-specific adapter**: Hosting, persistence, identity, configuration, or platform integration whose implementation differs by runtime while preserving its contract.
- **Compatibility contract**: The agreed set of client-visible routes, data shapes, status behavior, authorization outcomes, and persisted data expectations shared by both API hosts.
- **Constitutional exception**: A documented and approved deviation permitting a .NET Framework 4.8 backend entry point in addition to the constitutionally required .NET 10 backend.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: The new API can be published and started on a prepared .NET Framework 4.8 web host without modifying or replacing the existing SmartSociety.Api deployment.
- **SC-002**: The existing API and the new API both build successfully from the same solution state, and either can be published independently.
- **SC-003**: A defined compatibility suite covering 100% of supported client routes confirms identical authorization outcomes, success responses, documented error responses, and persisted effects across both hosts.
- **SC-004**: Representative end-to-end journeys for sign-in, society access, resident management, document retrieval, billing, payment, reports, and notifications complete with equivalent outcomes on both hosts.
- **SC-005**: No business rule is implemented twice across the two API hosts for any capability included in the shared compatibility scope.
- **SC-006**: An operator using the supplied instructions can deploy the new host, configure it with protected settings, verify required connectivity, and reach the sign-in flow within 60 minutes, excluding external infrastructure provisioning.
- **SC-007**: Unauthorized access, invalid input, unavailable dependencies, and unsafe configuration are rejected by the new host with no disclosure of credentials, personal data, or sensitive infrastructure details.
- **SC-008**: A production readiness review records an explicit decision on the .NET Framework 4.8 constitutional exception and operating-support risks before the new host is approved for production.

## Assumptions

- The request adds a second API host; it does not replace, retarget, rename, or remove the existing SmartSociety.Api.
- The current frontend is not being rewritten and continues to call the established Smart Society contracts through deployment-specific configuration.
- The existing PostgreSQL data store and data model remain the logical source of truth unless a separately approved migration proves otherwise.
- Reusing source or compiled assets is required only where it preserves correct behavior and security; host-dependent infrastructure may have separate implementations.
- The Domain and Application layers are shared across both hosts. Infrastructure may be implemented separately for each runtime when dependency compatibility, security, or platform support requires it, but must preserve the shared contracts and observable behavior.
- The compatibility scope starts with every currently supported production business flow; features intentionally deferred from the current product remain out of scope.
- Existing access-control, financial-integrity, privacy, audit, retention, and recovery requirements apply equally to the new host.
- The constitution's `.NET 10` backend rule remains in force for the existing API; this feature needs an approved, narrowly scoped exception for the additional .NET Framework 4.8 host.
- Production use remains subject to the existing production-readiness and security review.
