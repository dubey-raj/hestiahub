# Feature Specification: Society Complaints

**Feature Branch**: Not created  
**Created**: 2026-12-08  
**Status**: Deferred; extracted from Smart Society MVP Phase 7 and not required now  
**Source**: [001-smart-society-mvp/spec.md](../001-smart-society-mvp/spec.md)

## Scope

Residents and permitted society staff manage society-scoped complaints from submission through
assignment, resolution, closure, reopening, and retained feedback. Attachments reuse the
authorized private-document workflow.

This feature depends on the completed society, resident, membership, authorization, audit, and
private-document foundations in the Smart Society MVP. It also depends on the shared in-app
notification service.

## User Story - Resolve Complaints (Priority: P2)

A resident reports a problem and staff track its resolution so issues are visible and addressed.

**Why this priority**: Complaint handling supports daily society operations.

### Acceptance Scenarios

1. A resident or tenant can create a categorized complaint with a title, description, priority,
   flat, and optional authorized attachments, then view its status and permitted comments.
2. Society administrators can assign complaints. Committee members and maintenance staff can
   access complaints assigned to them, add comments and attachments, record progress, and supply
   resolution details.
3. Authorized users can move a complaint through `Open`, `Assigned`, `InProgress`, `Resolved`,
   and `Closed`. Status, assignee, expected-date, and resolution changes retain append-only
   history.
4. Authorized users can reopen a complaint. Prior status history and resolution feedback remain
   available to permitted users.
5. A user cannot read or mutate another society's complaint or a complaint they are not
   authorized to access. Missing and denied records return indistinguishable protected-record
   responses.

## Functional Requirements

- **CFR-001**: Each complaint MUST have a society-unique number, creator, society, optional flat,
  title, description, category, priority, status, creation date, and responsible actor history.
- **CFR-002**: Residents and tenants MUST be able to create and view complaints permitted by their
  role and record relationship.
- **CFR-003**: Authorized society users MUST be able to assign complaints, set expected and
  actual resolution dates, add comments and attachments, update status, and record resolution
  details and feedback.
- **CFR-004**: Complaint mutations MUST preserve append-only status and comment history and MUST
  be auditable without exposing complaint text in logs.
- **CFR-005**: Supported states are `Open`, `Assigned`, `InProgress`, `Resolved`, and `Closed`;
  reopening retains previous history.
- **CFR-006**: Attachment operations MUST use the existing authorized private-document service and
  approved upload constraints. Malware scanning remains explicitly deferred.
- **CFR-007**: Complaint updates MUST create society-scoped in-app notifications for authorized
  recipients. Email delivery remains subject to the separately approved Gmail integration.
- **CFR-008**: Complaint endpoints and screens MUST provide loading, empty, validation, denied,
  and unavailable states on desktop, tablet, and mobile.

## Data Model

| Entity | Key fields and relations | Rules |
|---|---|---|
| Complaint | id, society_id, unique number, creator, flat, title, description, category, priority, assignee, status, expected/resolved dates | All records are society-scoped; supported status transitions are validated. |
| ComplaintHistory | complaint_id, actor, timestamp, prior/new state, assignee and date changes | Append-only; never overwrite prior workflow events. |
| ComplaintComment | complaint_id, actor, timestamp, content, optional feedback flag | Only authorized participants can create or read comments. |
| ComplaintAttachment | complaint_id, document_id | Reuses private document metadata and authorization. |

## API Scope

| Method and path | Contract |
|---|---|
| GET, POST `/societies/{societyId}/complaints` | List permitted complaints or create a categorized complaint. |
| GET, PATCH `/societies/{societyId}/complaints/{complaintId}` | Read or update assignment, dates, status, and resolution details with retained history. |
| GET, POST `/societies/{societyId}/complaints/{complaintId}/comments` | List or add authorized comments and feedback. |
| POST `/societies/{societyId}/complaints/{complaintId}/attachments` | Attach an authorized private document. |
| POST `/societies/{societyId}/complaints/{complaintId}/reopen` | Reopen a closed complaint while retaining history. |

## Access Defaults

- Society administrator: manage complaints and assignments.
- Committee member: view and update complaints assigned to them.
- Maintenance staff: view assigned complaints and authorized attachments; add comments, status,
  and resolution details.
- Flat owner and tenant: create complaints and view their permitted complaints.
- Treasurer: no complaint access unless separately granted.

## Success Criteria

- 100% of attempted cross-society or unauthorized complaint access is denied.
- Every complaint status change is traceable to an actor and timestamp.
- At least 90% of representative residents can submit a complaint and understand its current
  status without assistance.

## Retention

Complaint records and authorized history are retained indefinitely. There is no routine
automatic deletion; deletion is permitted only through the legally approved deletion process
and must retain required audit evidence.

## Outstanding Decisions Before Implementation

- Final status-transition matrix and allowed actors for each transition.
- Exact priority/category values and whether they are society-configurable.
- Detailed attachment authorization by owner, assignee, and participating resident.
- Final complaint-number format.

