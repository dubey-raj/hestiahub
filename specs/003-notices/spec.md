# Feature Specification: Society Notices

**Feature Branch**: Not created  
**Created**: 2026-12-08  
**Status**: Deferred; extracted from Smart Society MVP Phase 8 and not required now  
**Source**: [001-smart-society-mvp/spec.md](../001-smart-society-mvp/spec.md)

## Scope

Authorized society users publish, schedule, pin, archive, and attach files to audience-restricted
notices. Residents see only notices addressed to them, and the society records read status.

This feature depends on the completed society, membership, authorization, audit, and
private-document foundations in the Smart Society MVP. It also depends on the shared in-app
notification service.

## User Story - Publish and Read Notices (Priority: P2)

An authorized committee member publishes notices so residents receive relevant society
communications.

**Why this priority**: A shared notice board reduces missed communications.

### Acceptance Scenarios

1. An authorized user can create a categorized notice with content, audience, publish time,
   optional schedule, pinned state, and authorized attachments.
2. A notice can be scheduled for future publishing, manually pinned or unpinned, and archived.
3. A resident sees only notices whose audience includes the resident's authorized role, flat, or
   society scope, and cannot infer the content of inaccessible notices.
4. The system records at most one read state per notice and user and does not expose other users'
   read states unless an approved role has aggregate read visibility.
5. Authorized recipients receive an in-app notification when a notice becomes visible.

## Functional Requirements

- **NFR-001**: Each notice MUST contain society, author, category, content, audience, publication
  schedule, pinned state, archive state, and creation timestamp.
- **NFR-002**: Only authorized committee members and society administrators MUST be able to create,
  schedule, pin, unpin, or archive notices.
- **NFR-003**: Notice visibility MUST be enforced server-side for both list and detail operations.
- **NFR-004**: Scheduled notices MUST become visible only at or after their approved publication
  time.
- **NFR-005**: Notice attachments MUST use the existing authorized private-document service.
- **NFR-006**: Read state MUST be one record per notice and user, scoped to the same society.
- **NFR-007**: Newly visible notices MUST create authorized society-scoped in-app notifications.
  Email delivery remains subject to the separately approved Gmail integration.
- **NFR-008**: Notice screens MUST provide loading, empty, denied, validation, scheduled, and
  archived states on desktop, tablet, and mobile.

## Data Model

| Entity | Key fields and relations | Rules |
|---|---|---|
| Notice | id, society_id, author, category, content, audience, publish time, pinned, archive state | Authorization applies to create, list, detail, attachments, and updates. |
| NoticeAudience | notice_id, audience type/reference | Supports society-wide and approved role/flat-specific audiences. |
| NoticeRead | notice_id, user_id, society_id, read time | Unique per notice/user; never copies sensitive notice content. |
| NoticeAttachment | notice_id, document_id | Reuses private document metadata and authorization. |

## API Scope

| Method and path | Contract |
|---|---|
| GET, POST `/societies/{societyId}/notices` | List visible notices or create a categorized, audience-restricted notice. |
| GET, PATCH `/societies/{societyId}/notices/{noticeId}` | Read or update an authorized notice, including schedule, pin, and archive state. |
| POST `/societies/{societyId}/notices/{noticeId}/read` | Record the current user's read status. |
| POST `/societies/{societyId}/notices/{noticeId}/attachments` | Attach an authorized private document. |

## Access Defaults

- Society administrator: manage notices.
- Committee member: create, schedule, pin, and archive notices.
- Flat owner and tenant: read notices addressed to them and record their own read state.
- Other roles: no notice access by default unless separately granted.

## Success Criteria

- 100% of inaccessible notice list and detail attempts are denied without exposing notice content.
- Scheduled notices are never visible before their publication time.
- At least 90% of representative users can find an applicable notice on desktop and mobile.

## Retention

Notice records and read-state metadata are retained indefinitely. There is no routine automatic
deletion; deletion is permitted only through the legally approved deletion process and must
retain required audit evidence.

## Outstanding Decisions Before Implementation

- Final audience types and flat/role targeting combinations.
- Aggregate read-status visibility and privacy rules.
- Archive, edit, and cancellation behavior after publication.
- Whether notice edits retain version history.

