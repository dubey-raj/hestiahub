---
description: "Deferred implementation tasks extracted from Smart Society MVP Phase 8"
---

# Tasks: Society Notices

**Status**: Deferred; do not implement until this feature is separately approved and planned.

## Dependencies

Requires completed society membership, authorization, audit, private documents, and shared
notification service. Tasks run in ID order.

## Phase 1: Notice Publishing

- [ ] T043 [P] Model notices, audiences, attachments, schedule, archive, and read state in `backend\SmartSociety.Domain\Notices\Notice.cs`; apply the audience, publication-time, and read-state rules from this spec.
- [ ] T044 Implement scheduled publishing, pinning, archiving, audience visibility, attachment authorization, and read tracking in `backend\SmartSociety.Application\Notices\NoticeService.cs` after T043.
- [ ] T045 Expose notice, read-state, schedule, and authorized attachment endpoints in `backend\SmartSociety.Api\Notices\NoticeEndpoints.cs` after T044 and private-document authorization verification.
- [ ] T046 Create notice authoring, scheduling, reading, pinning, archive, and read-state screens in `front-end\src\features\notices\NoticesPage.tsx` after T045.
- [ ] T047 Integrate notice notifications in `backend\SmartSociety.Application\Notices\NoticeNotifications.cs` after T044 and the shared notification service.

