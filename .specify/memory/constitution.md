<!--
Sync Impact Report
Version change: unratified template -> 1.0.0
Modified principles: template placeholders -> five project principles
Added sections: Technology and Constraints; Development Workflow
Removed sections: none
Follow-up: Plan test cases and unit tests in a later, separately approved phase.
Remove this report before committing the constitution.
-->
# Housing Society Management Constitution

## Core Principles

### I. Society-Centered Records

Features MUST support accurate, traceable housing society records. Specifications MUST define
the records involved, their ownership, and permitted changes. Register types and their required
fields MUST be specified before implementation rather than assumed.

### II. Financial Integrity

Maintenance charges, other charges, and collections MUST be recorded with their amounts,
dates, and relevant society and account references. Financial changes MUST be traceable to
the responsible actor, and corrections MUST preserve the history of the original record.
Calculations, rounding, and payment workflows MUST be specified before implementation.

### III. Accountable Asset Management

Asset records MUST identify the asset and its society, and capture its lifecycle changes.
Specifications MUST define required asset details, responsibilities, and maintenance records
before implementation.

### IV. Privacy and Access Control

Access to resident, financial, asset, and register records MUST be authorized on the backend
according to the user's role and society. Sensitive information MUST NOT be exposed in logs
or error messages. Data retention and deletion rules MUST be specified before implementation.

### V. Simplicity and Maintainability

Designs MUST favor the simplest solution that satisfies approved requirements. Frontend and
backend responsibilities and their API contracts MUST be documented. Errors MUST be surfaced
clearly, and relevant documentation MUST be updated when behavior changes.

## Technology and Constraints

- The frontend MUST use React.
- The backend MUST use .NET 10.
- Other technologies and external integrations require an explicit project decision.
- Test cases, including unit test cases, MUST NOT be created in this phase. Their planning is
  deferred to a later, separately approved phase.

## Development Workflow

- Each feature MUST have an approved specification defining scope, roles, data, and acceptance
  criteria before implementation.
- Plans MUST identify authorization, financial integrity, and record-history impacts where
  relevant.
- Changes MUST be reviewed against the approved specification and this constitution. Until
  testing is planned, reviews MUST document the checks performed without creating test cases.
- Any exception to a principle MUST be documented and approved by the project owner before
  the affected work proceeds.

## Governance

This constitution governs project specifications, plans, implementation, and reviews. Conflicts
with other project guidance MUST be resolved in favor of this constitution.

Amendments MUST document the proposed change, rationale, and impact, and require project owner
approval. Breaking governance changes MUST include a migration plan. Versions follow semantic
versioning: MAJOR for incompatible principle changes or removals, MINOR for new principles or
materially expanded guidance, and PATCH for non-semantic clarifications. Each review MUST check
compliance and record approved exceptions.

**Version**: 1.0.0 | **Ratified**: 2026-12-06 | **Last Amended**: 2026-12-06
