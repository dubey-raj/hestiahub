# Feature Specification: Cross-Platform Deployment

**Feature Branch**: Not created

**Created**: 2026-12-21

**Status**: Approved (2026-12-21)

**Input**: User description: "Deploy the backend and frontend on Windows using IIS without containers, and in Linux containers. The Dockerfile must be at the project root."

## Clarifications

### Session 2026-12-21

- Q: How should users reach the frontend and backend in each deployment? → A: Use one shared public address for the frontend and backend.
- Q: When a new release requires a database update, how should that update be started? → A: An operator starts each database update separately.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Deploy on Windows without containers (Priority: P1)

An operator deploys the existing frontend and backend to a Windows server using IIS, so authorized users can use the application without a container platform.

**Why this priority**: This provides the explicitly requested native Windows deployment option.

**Independent Test**: On a prepared Windows host, follow the deployment guide to publish both components, then sign in and access an authorized society record over HTTPS.

**Acceptance Scenarios**:

1. **Given** a prepared Windows server and the required external services and configuration, **When** an operator follows the native IIS deployment instructions, **Then** the frontend loads and communicates with the backend through the same public HTTPS origin.
2. **Given** a deployed application with an authorized account and society data, **When** the user signs in and opens an authorized record, **Then** the same access controls and application behavior apply as before deployment.
3. **Given** the application is restarted, **When** the operator returns to the application, **Then** existing records and previously uploaded documents remain available to authorized users.

---

### User Story 2 - Deploy in Linux containers (Priority: P2)

An operator deploys the frontend and backend in Linux containers so that the application can run in a container-based environment.

**Why this priority**: This provides the separately requested Linux deployment option.

**Independent Test**: On a prepared Linux container host, build using the root-level Dockerfile, follow the deployment guide, then sign in and access an authorized society record over HTTPS.

**Acceptance Scenarios**:

1. **Given** a prepared Linux container host and the required external services and configuration, **When** an operator builds and starts the deployment as documented, **Then** the frontend loads and communicates with the backend through the same public HTTPS origin.
2. **Given** a deployed application with an authorized account and society data, **When** the user signs in and opens an authorized record, **Then** the same access controls and application behavior apply as in the Windows deployment.
3. **Given** a running deployment with existing records and uploaded documents, **When** the application containers are recreated using the documented persistent resources and configuration, **Then** those records and documents remain available to authorized users.

---

### User Story 3 - Operate and update a deployment safely (Priority: P3)

An operator configures, verifies, updates, and recovers either deployment using documented steps without exposing secrets or silently losing existing data.

**Why this priority**: Repeatable operation and recovery are necessary for the two deployment choices to remain usable beyond initial installation.

**Independent Test**: On either prepared deployment, follow the documented configuration, verification, update, and recovery procedures against an existing installation.

**Acceptance Scenarios**:

1. **Given** required configuration is missing or invalid, **When** an operator attempts deployment or startup, **Then** the failure is clearly reported without revealing credentials or sensitive records.
2. **Given** an existing installation and a backup prepared according to the guide, **When** the operator follows the update and recovery instructions, **Then** the prior application version and its associated data can be restored.
3. **Given** a running installation, **When** the operator follows the verification instructions, **Then** they can distinguish a working application from an unavailable dependency without exposing sensitive information to end users.
4. **Given** a release requires a database update, **When** the operator deploys or starts the application, **Then** the database update is not applied until the operator explicitly starts it.

---

### Edge Cases

- Missing or invalid production configuration prevents successful startup and produces a safe, actionable error.
- An unavailable database or protected document store is reported as an operational failure; existing data is not replaced or deleted.
- A restarted or recreated application retains access to stored records, documents, and the protected material needed for session continuity, subject to existing expiration and revocation rules.
- Incorrect public addresses, certificate configuration, or trust settings must not be bypassed by disabling existing security controls.
- An unsuccessful update does not silently reset application data; the guide explains recovery from a known-good backup.
- A required database update is not applied automatically during application deployment or startup.
- Browser navigation and refresh on supported application pages continue to work after deployment.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The deployment MUST support the existing frontend and backend together on Windows through IIS without requiring containers.
- **FR-002**: The deployment MUST support the existing frontend and backend together in Linux containers; the Dockerfile used for this deployment MUST be located at the project root.
- **FR-003**: Each deployment MUST expose the frontend and backend to the browser through the same public HTTPS origin (scheme, host, and port), without relying on development-only addresses or services.
- **FR-004**: Each deployment MUST preserve existing sign-in, session, society-level authorization, and supported frontend navigation behavior.
- **FR-005**: Each deployment MUST support HTTPS and retain the application's existing production security checks; development-only security exceptions MUST NOT be required.
- **FR-006**: Operators MUST be able to supply environment-specific settings and secrets without embedding them in source code or distributable deployment artifacts.
- **FR-007**: Each deployment MUST use persistent, protected storage for the existing database, uploaded documents, and protected application keys needed across restarts or container recreation.
- **FR-008**: Deployment and startup failures caused by missing configuration or unavailable dependencies MUST be reported clearly without exposing secrets, personal data, or sensitive database details.
- **FR-009**: Deployment guidance MUST describe prerequisites, configuration, secure connections, storage permissions, startup, and verification separately for each supported deployment path.
- **FR-010**: Deployment guidance MUST describe how an operator explicitly starts database preparation or updates, backs up and restores persistent resources, updates the application, and recovers from a failed update without silently destroying existing data. Database updates MUST NOT run automatically during deployment or application startup.
- **FR-011**: Deployment guidance MUST identify the existing production-readiness and security review as a prerequisite to enabling production access; deployment support alone MUST NOT be represented as production approval.
- **FR-012**: Operators MUST be able to verify frontend availability, backend connectivity, authenticated access, and persistent data access for each deployment path.

### Key Entities

- **Deployment configuration**: Environment-specific addresses, permitted origins, service connections, and references to protected credentials and certificates.
- **Persistent application resources**: Society records, uploaded documents, and protected application keys that must survive application restarts and replacement.
- **Deployment release**: The application version and associated configuration and recovery information used by an operator to install or restore an instance.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: An operator with a prepared host, prerequisites, and configuration can complete each of the two deployment paths and reach the sign-in screen within 45 minutes, excluding external service provisioning.
- **SC-002**: In each deployment path, an authorized user can sign in and view an existing authorized society record, while an unauthorized user cannot access that record.
- **SC-003**: After a restart on Windows and container recreation on Linux, 100% of the preselected verification records and uploaded documents remain available to authorized users.
- **SC-004**: For each deployment path, an operator can identify and correct a missing required setting using the supplied guidance without exposing its secret value.
- **SC-005**: For each deployment path, an operator can follow the documented recovery procedure to restore a previously backed-up release and its verification data.

## Assumptions

- Windows IIS without containers and Linux containers are the two required deployment targets; Windows containers and native Linux deployment are outside this feature's scope.
- The operator supplies prepared hosts, network access, a secure public address and certificate, database service, storage, and credentials; provisioning infrastructure is outside scope.
- The existing application data model, retention rules, access policies, and production security requirements remain unchanged. No new business functionality is requested.
- Existing production-readiness restrictions continue to apply until the required review and security work are completed.
- The deployment may use an existing backup and recovery process, provided the guide identifies all application resources that must be included.
