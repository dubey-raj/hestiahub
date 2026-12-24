# Feature Specification: Migrate Both APIs to SQL Server

**Feature Branch**: Not created

**Created**: 2026-12-24

**Status**: Approved for implementation

**Input**: User description: "postgressql is not supported by server so I need to migrate existing postgresql to sql server db. I need to implement this in both Api project." Follow-up: "data is not important it can be lost, only migrate db without data. Final output for db will be sql script that I can run on ms sql server db directly"

## Clarifications

### Session 2026-12-24

- The authorized requestor approved this specification and confirmed or extended the existing .NET Framework 4.8 exception for this migration on 2026-12-24. This does not approve production deployment.
- Q: Must existing PostgreSQL data be transferred? → A: No. Existing data may be lost; the target is a fresh database.
- Q: What database deliverable is required? → A: A SQL script that the operator can run directly on a Microsoft SQL Server database.
- Q: Which Microsoft SQL Server version must the database script and both APIs support? → A: The target reports version 16.0.1230.4.
- Q: What should the setup script do if the target database already contains application tables? → A: Delete and recreate the existing application tables.
- Q: How will you run the SQL Server setup script? → A: In a SQL Server Management Studio query window.
- Q: How should the two APIs authenticate to SQL Server? → A: Each uses a SQL Server login and password.
- Q: How should the first administrator be created for a fresh database? → A: Administrator provisioning is handled externally.
- Q: What format and SQL Server type should user and role IDs use? → A: GUID-format IDs stored as `uniqueidentifier`, including externally provisioned identities; API IDs remain GUID strings.
- Q: May identifiers differing only by trailing spaces be treated as equal? → A: No. Preserve the PostgreSQL comparison behavior.
- Q: May internal Identity external-login provider, provider-key and token-name values be limited for SQL Server indexes? → A: Yes, limit each to 128 characters and reject longer values without truncation. Current email/password sign-in is unchanged.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Prepare a New Database (Priority: P1)

An operator runs the supplied database script against a prepared, empty SQL Server database so that both existing API hosts can use it without PostgreSQL.

**Why this priority**: A directly runnable database script is the requested database deliverable and enables deployment on the supported server.

**Independent Test**: Run the supplied script in a prepared, empty target database using the documented prerequisites, then start each host against it.

**Acceptance Scenarios**:

1. **Given** a prepared empty SQL Server database and the documented permissions, **When** the operator runs the supplied script in a SQL Server Management Studio query window against it, **Then** the database contains the schema and required initial reference data needed by both hosts.
2. **Given** the script has completed successfully, **When** either host starts with valid target configuration, **Then** it can use the database without a PostgreSQL service or a separate schema-creation step.
3. **Given** the script fails or the target does not meet its prerequisites, **When** the operator reviews the result, **Then** the failure is visible and the operator can follow documented cleanup or retry instructions.
4. **Given** the target already contains application tables, **When** the operator runs the setup script, **Then** those tables and their data are removed and recreated for a fresh setup, while unrelated database objects remain unchanged.

---

### User Story 2 - Operate Both APIs on the Supported Database (Priority: P1)

An operator deploys either existing API host to its intended environment with SQL Server so that authorized users can use Smart Society on servers that do not support PostgreSQL.

**Why this priority**: Both API hosts must work with the database supported by the deployment environment.

**Independent Test**: Configure each host independently against the prepared database, use an externally provisioned authorized account, and complete the same society-record journey through each.

**Acceptance Scenarios**:

1. **Given** the prepared database and valid configuration, **When** either API host starts, **Then** it can serve its currently supported operations without a running PostgreSQL service.
2. **Given** both API hosts point to the same target database, **When** an authorized user creates or changes a society record through one host, **Then** the other host sees the same change and enforces the same access rules.
3. **Given** missing, invalid, or unavailable database configuration, **When** either host starts or accesses data, **Then** it fails clearly and safely without exposing credentials or sensitive records.

---

### User Story 3 - Preserve Existing Application Behavior (Priority: P2)

An authorized resident, society administrator, or operator uses existing workflows on newly created data, while maintainers can provision and manage the database for either host.

**Why this priority**: Starting with an empty database must not weaken permissions, financial controls, client contracts, or operational accountability.

**Independent Test**: Create representative new records and complete resident, document, billing, payment, report, notification, and audit workflows through both hosts.

**Acceptance Scenarios**:

1. **Given** a newly established account and assigned permissions, **When** the user accesses a permitted society record, **Then** the outcome matches existing behavior; access outside the user's role or society remains denied.
2. **Given** a newly created invoice, **When** an authorized user records and views a payment, **Then** balances, history, audit attribution, and duplicate-submission safeguards remain correct.
3. **Given** both hosts use the prepared database, **When** a supported client calls the existing operations, **Then** request and response behavior remains compatible with the current client contract.

### Edge Cases

- When application tables already exist, running the script deletes their data; operators must be warned before execution, and unrelated database objects must not be deleted or modified.
- If existing dependencies or insufficient permissions prevent safe recreation without changing unrelated objects, the script must report failure instead of removing those objects.
- An interrupted or failed script must report failure; its documented cleanup and retry procedure must leave an operator able to prepare a usable target.
- Missing permissions or an unsupported server configuration must be reported without exposing secrets.
- Generated identifiers must remain unique when both hosts create records concurrently.
- Concurrent operations through both hosts must preserve transaction integrity, including payments, audit records, and duplicate-submission outcomes.
- Dates, times, precision, text, optional values, and ordering-sensitive behavior must retain their business meaning.
- Missing database configuration or a schema mismatch must be surfaced safely and must not permit unsafe operation.
- The new empty database contains no existing users, society records, or document associations; the operator must arrange external initial administrator provisioning without distributing default credentials.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Both existing API projects, `SmartSociety.Api` and `SmartSocietynet48.Api`, MUST support their current business capabilities using SQL Server without requiring PostgreSQL at runtime.
- **FR-002**: Both hosts MUST be independently deployable and able to use the same logical target data, with changes made through either host visible to the other.
- **FR-003**: The deliverable MUST include a SQL script that an operator can run directly in a SQL Server Management Studio query window against a prepared, empty Microsoft SQL Server database to create the schema and required initial reference data for both hosts.
- **FR-004**: A successful script run MUST leave the database ready for both hosts without requiring a separate schema-creation or migration step.
- **FR-005**: The script and its instructions MUST state prerequisites, required permissions, target selection, expected effects including data loss, and how to identify successful completion or failure.
- **FR-006**: The operator instructions MUST explain safe cleanup and retry after an interrupted or failed script run and MUST warn before execution that existing application tables and their data will be removed.
- **FR-007**: Transfer or preservation of existing PostgreSQL records, accounts, credentials, document associations, and history MUST NOT be required; the target starts without existing user or society data.
- **FR-008**: Existing role- and society-based authorization, protected document access, and retention and deletion behavior MUST remain unchanged for newly created records.
- **FR-009**: Financial operations MUST preserve amounts, dates, associations, transaction atomicity, actor attribution, correction history, and duplicate-submission protections, including when both hosts operate concurrently.
- **FR-010**: Existing supported client-facing routes, request and response shapes, status behavior, and business outcomes MUST remain unchanged unless an exception is explicitly approved and documented.
- **FR-011**: Provisioning and future schema changes MUST result in one compatible schema for both hosts and MUST have a documented owner and application order.
- **FR-012**: Database credentials and sensitive records MUST NOT appear in application errors, script output, or logs; configuration and database failures MUST be clearly reported.
- **FR-013**: Operator documentation MUST describe prerequisites, secure configuration, script execution, the external administrator provisioning responsibility and requirements, and verification for both hosts without distributing default credentials.
- **FR-014**: The prepared schema MUST support existing identity, society, resident, document metadata, billing, payment, notification, and audit capabilities and their relationships.
- **FR-015**: The script and required initial data MUST NOT contain production credentials or personal data.
- **FR-016**: The setup script and both API hosts MUST support the target server reported as SQL Server version 16.0.1230.4.
- **FR-017**: When existing application tables are present, running the script MUST remove and recreate them for a fresh setup without deleting or modifying unrelated database objects; if that cannot be done safely, it MUST fail visibly.
- **FR-018**: Both hosts MUST support connecting with a SQL Server login and password supplied through protected deployment configuration.
- **FR-019**: Initial administrator provisioning MUST be handled externally; the delivered script MUST NOT create an administrator account or embed administrator credentials.

### Key Entities *(include if feature involves data)*

- **API host**: An independently deployed entry point used to access the same society data and business rules.
- **Database setup script**: The directly runnable deliverable that creates the shared schema and required initial reference data in an empty target database.
- **Society and access records**: Societies, users, memberships, roles, permissions, residents, premises, assets, registers, and related ownership or visibility information created after setup.
- **Financial record**: Invoices, payments, charges, adjustments, submission outcomes, and associated amounts, dates, society references, and responsible actors.
- **Document and communication records**: Protected document metadata and file associations, notifications, and delivery history created after setup.
- **Audit history**: Traceable actions, responsible actors, affected records, and historical changes recorded after setup.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: One operator can prepare a fresh target and verify access through both hosts within 60 minutes using the supplied script and instructions, excluding infrastructure provisioning.
- **SC-002**: Both hosts independently complete sign-in and a permitted society-record journey on the target environment without a running source database.
- **SC-003**: Each of the two hosts can create and read representative identity, society, resident, document, billing, payment, notification, and audit records using the same prepared database.
- **SC-004**: In representative sign-in, society access, resident, document, billing, payment, reporting, notification, and audit journeys with newly created data, both hosts produce the same authorized outcomes and persisted effects as the existing application behavior.
- **SC-005**: All attempted cross-society or otherwise unauthorized access in the agreed acceptance review is denied by both hosts.
- **SC-006**: Every observed setup failure is visibly reported, and an operator can follow the documented recovery instructions to obtain a usable fresh target.

## Assumptions

- The two in-scope hosts are the existing `SmartSociety.Api` and `SmartSocietynet48.Api`; their identities, target runtimes, and shared business capabilities remain unchanged.
- The operator has a provisioned SQL Server database and sufficient permissions to run the delivered script; any existing application tables and their data may be removed.
- The target server version is reported as 16.0.1230.4; its engine version and database compatibility level must be verified during planning.
- The target server permits SQL Server login and password authentication for the application.
- An external administrator-provisioning process compatible with the application's identity and authorization requirements is available before authenticated verification.
- Existing PostgreSQL data may be discarded. Data transfer, reconciliation, and preservation of existing accounts, history, or document associations are out of scope.
- The target database is the shared source of truth after deployment. Ongoing dual-database synchronization and continued PostgreSQL runtime support are out of scope.
- Existing privacy, retention, deletion, audit, financial, and document-access policies remain in force for newly created records; this feature does not introduce new business rules.
- SQL Server is the database technology explicitly requested for this feature; production deployment remains subject to project governance and the existing approval and operational readiness requirements for the .NET Framework host.
- Acceptance scenarios describe desired outcomes; detailed test-case planning remains deferred in accordance with the project constitution.
