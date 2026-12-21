# Implementation Plan: Cross-Platform Deployment

**Branch**: `006-cross-platform-deployment` (feature identifier; no Git branch created) | **Date**: 2026-12-21 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from [spec.md](spec.md)

## Summary

Publish the existing React frontend as public static assets of the existing .NET API. Host the combined application in-process under IIS on Windows and as one Linux container built from the root `Dockerfile`. Each deployment exposes one HTTPS origin, uses external PostgreSQL and protected persistent storage, and applies schema updates only through an explicit operator action. This is a deployment design, not approval to expose the application to production.

## Technical Context

**Language/Version**: C#/.NET 10; TypeScript and React 19; Node.js 22.12 or later in the Node 22 LTS line for frontend builds.

**Primary Dependencies**: Existing ASP.NET Core, EF Core/Npgsql, Vite and React; IIS with the matching .NET 10 Hosting Bundle; Docker-compatible Linux container runtime. Existing PostgreSQL is external to the application image.

**Storage**: External PostgreSQL; private persistent document directory; persistent data-protection key directory; externally supplied protected certificates and secrets.

**Testing**: Formal test-case planning and unit tests are deferred by the constitution. Use documented build and operational review checks only in this phase; obtain separate approval before planning test cases.

**Target Platform**: Prepared Windows server with IIS, and a prepared Linux host running Linux containers. The supported baseline is one application instance, direct HTTPS, and one public origin.

**Project Type**: Web frontend and backend published as a single application artifact.

**Performance Goals**: Meet the specification's 45-minute prepared-host deployment objective; no new throughput, concurrency, or availability target is specified.

**Constraints**: Root-level `Dockerfile`; no container required for IIS; no automatic database migrations; no secrets in source, image, public web root, or distributable artifact; preserve HTTPS, existing authorization, privacy-safe logging, and per-client rate limits.

**Scale/Scope**: Single-server deployment baseline; infrastructure provisioning, orchestration, high availability, Windows containers, native Linux installation, and changes to business workflows are out of scope.

## Constitution Check

*GATE: evaluated before Phase 0 and re-evaluated after Phase 1.*

| Principle or rule | Result and required safeguard |
|---|---|
| Society-centered records and accountable assets | Pass: no record model, ownership, retention, or asset lifecycle changes; existing access paths remain authoritative. |
| Financial integrity | Pass with operational safeguard: migrations are explicit; coordinate a consistent database and document backup, preserve audit history, and document recovery and potential loss of writes after the backup. No financial calculation or workflow changes. |
| Privacy and access control | Pass: retain backend authorization and HTTPS, protect secrets, private documents, keys and certificates, and keep sensitive values out of logs and public assets. |
| Simplicity and maintainability | Pass: reuse one application and its existing frontend/backend contracts; document both deployment paths and operational failures. |
| Technology | Pass: retain React and .NET 10 and existing PostgreSQL. IIS and Linux containerization are explicit user-selected deployment technologies. |
| Test planning | Pass: no new test cases or unit tests are created or planned in this phase; operational review is documented without a formal test suite. |
| Approved specification before implementation | Pass: the owner approved the specification for implementation on 2026-12-21. |
| Production readiness | **Release gate**: existing production configuration and remaining security controls require independent verification before production access is enabled. |

Post-design result: the same safeguards and gates apply; no exception is requested. In particular, do not enable untrusted forwarded headers or bypass HTTPS to make hosting work.

## Project Structure

### Documentation (this feature)

```text
specs/006-cross-platform-deployment/
├── spec.md
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── deployment.md
└── tasks.md             # Later /speckit-tasks output; not created here
```

### Source Code (repository root)

```text
Dockerfile                         # Planned Linux image definition
.dockerignore                      # Planned build-context exclusions
backend/
├── SmartSociety.Api/
│   ├── Program.cs                 # Existing HTTP pipeline; planned static hosting integration
│   └── SmartSociety.Api.csproj
├── SmartSociety.Infrastructure/
│   └── Persistence/Migrations/    # Existing EF migrations
├── dotnet-tools.json              # Existing EF tool manifest; discovery must be verified
└── README.md                      # Update existing backend guidance
front-end/
├── src/
├── package.json
├── package-lock.json
└── README.md                      # Update existing frontend guidance
docs/                              # Planned deployment runbook location
```

**Structure Decision**: Keep existing projects and business layers. Build the frontend separately, place only its build output in the published API `wwwroot`, and use the same published application layout for IIS and the container. Store no private document or key material under the application content root or public web root.

## Phase 0: Research Decisions

See [research.md](research.md) for choices, alternatives, constraints, and sources. No unresolved technical clarification blocks the design; operator-specific hostnames, certificates, paths, credentials, and database details are deployment inputs, not fixed defaults.

## Phase 1: Design

1. **Frontend and API routing**: Build the frontend with its existing lockfile and no production `VITE_API_ORIGIN` override. Add default-file and static-file handling after the existing HTTPS check. Route `/api/` exclusively to existing API endpoints; any frontend fallback must only handle supported browser navigation, never an unknown API route or missing asset. Do not expose source, configuration, private documents, or directory listings.
2. **Windows IIS**: Publish the API and frontend assets to a dedicated IIS site rooted at the application origin. Use a matching .NET 10 Hosting Bundle, in-process ASP.NET Core Module hosting, an application-pool service identity with least privilege, and a valid IIS HTTPS binding. Review the generated `web.config` rather than hand-editing secrets into it. Confirm the application sees HTTPS and the actual client IP before enabling access.
3. **Linux container**: At the repository root, add a multi-stage `Dockerfile`: a Node build stage for the frontend, a .NET SDK publish stage, and a .NET ASP.NET runtime stage with globalization and time-zone data. Copy only published files and frontend assets into the runtime image. Run as a non-root identity with externally mounted private storage and certificates. Direct Kestrel HTTPS is the supported baseline; do not require a separate proxy.
4. **Build boundaries**: Add a root `.dockerignore` that excludes credentials, development launch settings, existing build outputs, `node_modules`, private files, VCS metadata, and unrelated working data without excluding required project files and lockfiles. Review both image layers and published output for sensitive material.
5. **Configuration and failure reporting**: Preserve all existing startup security checks. Require environment-specific production settings through protected host configuration and validate the document store during deployment preflight or production startup; preserve development behavior. Surface safe actionable configuration/dependency failures without secrets or sensitive record details. Follow [contracts/deployment.md](contracts/deployment.md).
6. **Persistence and migration**: Provision and protect external PostgreSQL, documents, keys, data-protection certificate, signing key, and TLS credentials outside the deployment. Supply the production database connection securely. Generate and review an EF migration script or equivalent release artifact and have an operator apply it explicitly, once, before the release is activated. The local EF tool manifest is discoverable from `backend`; document and verify the full release-artifact generation procedure. Do not migrate during image build, container start, IIS start, or application startup.
7. **Recovery and operations**: Document coordinated backups and restoration of database, private documents, data-protection keys/certificate, signing configuration, and prior release. Pause writes for a consistent snapshot or use an equivalent proven coordinated process; restoration can discard writes made after the snapshot and requires operator authorization. Document configuration, startup, protected diagnostics, verification, restart, image replacement, and failed-update recovery for both platforms.
8. **Security and compatibility review**: Preserve authentication and antiforgery cookies, existing server-side authorization, audit and financial behavior, and original per-client rate limiting. Verify direct-connection client IP handling on each host/network; if a proxy or source-address-translating network prevents this, the baseline is not production-ready until separately designed and approved. Do not trust arbitrary forwarded headers. Review static routing, restart persistence, and output contents before production approval.

## Complexity Tracking

No constitutional exception or additional service is proposed.
