---
description: "Implementation tasks for cross-platform deployment"
---

# Tasks: Cross-Platform Deployment

**Input**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md), [data-model.md](data-model.md), [deployment contract](contracts/deployment.md), and [quickstart.md](quickstart.md).

**Gate**: The owner approved the specification for implementation on 2026-12-21. Production access additionally requires the existing production-readiness and security review.

**Validation**: The constitution defers formal test-case planning and unit tests to a separately approved phase. The tasks below use existing build commands and operational review; they do not create test cases.

## Phase 1: Setup

- [X] T001 Obtain explicit owner approval of [spec.md](spec.md) and record its approved status only after confirmation; do not begin implementation before approval.

## Phase 2: Foundational

**Purpose**: Shared application hosting and operational prerequisites for both platforms.

- [X] T002 Add same-origin frontend default-file and static-file hosting in `backend/SmartSociety.Api/Program.cs` after the existing HTTPS check; reserve `/api/` for the backend and restrict navigation fallback so missing assets and unknown API routes are not returned as successful frontend HTML.
- [X] T003 Add production deployment preflight or startup validation for the existing private document store in `backend/SmartSociety.Api/Program.cs` and, only if needed, `backend/SmartSociety.Infrastructure/Documents/DocumentStore.cs`; preserve development behavior, existing security checks, and safe actionable errors. Follow [data-model.md](data-model.md#deployment-configuration), `Deployment configuration.Documents root`.
- [X] T004 Create `docs/deployment-operations.md` with protected configuration, prerequisites, paths, permissions and dependency-failure guidance for [data-model.md](data-model.md#deployment-configuration), `Deployment configuration.Public origin and allowed host`, `Deployment configuration.Database connection`, `Deployment configuration.Authentication settings`, `Deployment configuration.Documents root`, `Deployment configuration.Data-protection key root`, `Deployment configuration.Data-protection certificate`, `Deployment configuration.HTTPS certificate`, and `Deployment configuration.Optional email settings`.
- [X] T005 Extend `docs/deployment-operations.md` with a concrete, operator-initiated EF migration artifact generation, review and application procedure using `backend/dotnet-tools.json`; document protected configuration and explicitly prohibit automatic schema updates during build, deployment and startup. Follow [data-model.md](data-model.md#deployment-release), `Deployment release.Schema version` and `Deployment release.Configuration references`.

**Checkpoint**: Shared hosting and configuration are in place; either platform can be implemented independently.

## Phase 3: User Story 1 - Windows IIS without containers (Priority: P1)

**Goal**: Publish the frontend and backend together to a native IIS site.

**Independent verification**: On a prepared Windows host, publish and start the application over HTTPS, sign in, and access an authorized society record as specified in [spec.md](spec.md).

- [X] T006 [P] [US1] Create `scripts/publish-iis.ps1` to build the locked frontend and publish the .NET application with frontend build output in its public web root, without bundling secrets, private data, or stale unrelated assets. Follow [data-model.md](data-model.md#deployment-release), `Deployment release.Application artifact`.
- [X] T007 [P] [US1] Create `docs/deployment-iis.md` with .NET 10 Hosting Bundle, IIS in-process site, HTTPS binding, restricted application-pool identity, protected configuration, storage permissions, and direct client-IP prerequisites; reference `docs/deployment-operations.md` for shared settings.
- [X] T008 [US1] Extend `docs/deployment-iis.md` with the actual `scripts/publish-iis.ps1` invocation, generated `web.config` review, site startup, protected diagnostics, restart and operator verification instructions; require production-readiness approval before public access.
- [X] T009 [US1] Review the Windows publish and IIS workflow against [quickstart.md](quickstart.md), including same-origin access, existing authorization, and persisted records and documents after restart; record actual results or a specific environment blocker in `docs/deployment-iis.md`.

**Checkpoint**: The Windows path is usable without Docker and can be reviewed independently.

## Phase 4: User Story 2 - Linux container (Priority: P2)

**Goal**: Build and run the combined application in a Linux container using a root-level Dockerfile.

**Independent verification**: On a prepared Linux host, build and run the image over HTTPS, sign in, and access an authorized society record as specified in [spec.md](spec.md).

- [X] T010 [P] [US2] Create root `.dockerignore` excluding private settings, certificates, development launch settings, local build outputs, `node_modules`, logs, and unrelated working data while retaining all build manifests and source needed by `Dockerfile`.
- [X] T011 [P] [US2] Create `docs/deployment-linux.md` with Linux container prerequisites, direct HTTPS and certificate handling, non-root mount permissions, external PostgreSQL, persistent resources, and client-IP preservation requirements; reference `docs/deployment-operations.md` for shared settings.
- [X] T012 [US2] Create root `Dockerfile` using separate Node 22 frontend-build, .NET 10 publish, and non-root ASP.NET runtime stages with globalization and time-zone data; include only public frontend output and backend release files, no secrets or automatic migrations. Follow [data-model.md](data-model.md#deployment-release), `Deployment release.Application artifact`.
- [X] T013 [US2] Extend `docs/deployment-linux.md` with the actual image build and container startup procedure, direct Kestrel HTTPS configuration, protected secret inputs, persistent mounts, replacement, diagnostics and operator verification; do not require a separate proxy.
- [X] T014 [US2] Review the Linux image and deployment against [quickstart.md](quickstart.md), including image contents, same-origin access, authorization, client IP and persistence after container recreation; record actual results or a specific environment blocker in `docs/deployment-linux.md`.

**Checkpoint**: The Linux path is usable independently of the Windows path.

## Phase 5: User Story 3 - Safe operation and updates (Priority: P3)

**Goal**: Make configuration, upgrades, diagnosis and recovery repeatable without silently losing data.

**Independent verification**: On either prepared deployment, follow the configuration, upgrade and recovery guidance against an existing installation as specified in [spec.md](spec.md).

- [X] T015 [P] [US3] Extend `docs/deployment-operations.md` with coordinated database, document, key, certificate and signing-configuration backup and restore, write quiescence, prior-release recovery, schema compatibility and explicit authorization for potential loss of post-backup writes. Follow [data-model.md](data-model.md#deployment-release), `Deployment release.Recovery point`.
- [X] T016 [P] [US3] Update `backend/README.md` to point operators to `docs/deployment-operations.md`, distinguish deployment support from production approval, and preserve the existing privacy, HTTPS, authentication and migration warnings.
- [X] T017 [US3] Review the documented update, missing-configuration, dependency-failure and recovery workflows for either deployment using [quickstart.md](quickstart.md); record actual results or a specific environment blocker in `docs/deployment-operations.md`.

**Checkpoint**: Operators have an explicit update and recovery path with protected persistent resources.

## Phase 6: Polish & Cross-Cutting Concerns

- [X] T018 Update `front-end/README.md` to describe the same-origin production build and link to `docs/deployment-iis.md` and `docs/deployment-linux.md`, while retaining the existing development workflow.
- [X] T019 Update `specs/006-cross-platform-deployment/quickstart.md` with the implemented publish, image, operator configuration and review procedures, replacing planning-stage caveats without introducing formal test cases.
- [X] T020 Run the existing frontend build and .NET Release build, review the publish/image output and relevant existing behavior, and document actual outcomes and any unavailable platform or production-readiness checks in `specs/006-cross-platform-deployment/quickstart.md`.

## Dependencies & Execution Order

### Phase Dependencies

- Setup approval (T001) precedes all implementation.
- Foundation (T002-T005) follows approval and blocks all user stories.
- US1 (T006-T009) and US2 (T010-T014) depend on the foundation but not on one another.
- US3 (T015-T017) depends on the foundation and at least one completed deployment path for its operational review.
- Polish (T018-T020) follows the relevant stories; T019 and T020 run sequentially because both update the same file.

### Story Dependencies

- **US1**: Foundation only; recommended MVP.
- **US2**: Foundation only; no dependency on US1.
- **US3**: Foundation plus either US1 or US2 for independent operational review; final cross-platform completion requires both paths.

### Parallel Opportunities

- After foundation, T006 and T007 can run together; T008 requires both.
- After foundation, T010 and T011 can run together; T012 follows T010 and T013 follows T011 and T012.
- After foundation, T015 and T016 can run together; T017 follows T015 and a completed deployment path.
- US1 and US2 can proceed in parallel when their shared foundation is complete. Do not edit the same file concurrently.

## Parallel Examples

### User Story 1

- T006: Implement `scripts/publish-iis.ps1`.
- T007: Draft IIS prerequisites in `docs/deployment-iis.md`.

### User Story 2

- T010: Implement `.dockerignore`.
- T011: Draft Linux prerequisites in `docs/deployment-linux.md`.

### User Story 3

- T015: Document recovery in `docs/deployment-operations.md`.
- T016: Update `backend/README.md`.

## Implementation Strategy

### MVP First

1. Obtain specification approval and complete the shared foundation.
2. Deliver US1 and review it independently on a prepared Windows IIS host.
3. Keep production access disabled until the separate readiness and security gate is met.

### Incremental Delivery

1. Add US2 without requiring US1's Windows packaging.
2. Add US3 and review operations against either prepared deployment.
3. Complete cross-platform documentation and record actual build and review results; do not claim unperformed checks passed.
