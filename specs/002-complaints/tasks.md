---
description: "Deferred implementation tasks extracted from Smart Society MVP Phase 7"
---

# Tasks: Society Complaints

**Status**: Deferred; do not implement until this feature is separately approved and planned.

## Dependencies

Requires completed society/resident authorization, private documents, audit, and shared
notification service. Tasks run in ID order.

## Phase 1: Complaint Workflow

- [ ] T038 [P] Model complaint, comments, attachments, and status history in `backend\SmartSociety.Domain\Complaints\Complaint.cs`; apply the `Complaint.number`, `Complaint.status`, and append-only history rules from this spec.
- [ ] T039 Implement authorized complaint workflow, comments, feedback, assignment, reopening, and historical changes in `backend\SmartSociety.Application\Complaints\ComplaintService.cs` after T038.
- [ ] T040 Expose complaint, comment, history, reopen, and attachment endpoints in `backend\SmartSociety.Api\Complaints\ComplaintEndpoints.cs` after T039 and private-document authorization verification.
- [ ] T041 Create complaint submission, assignment, status, history, and resolution screens in `front-end\src\features\complaints\ComplaintsPage.tsx` after T040.
- [ ] T042 Integrate complaint-update notifications in `backend\SmartSociety.Application\Complaints\ComplaintNotifications.cs` after T039 and the shared notification service.

