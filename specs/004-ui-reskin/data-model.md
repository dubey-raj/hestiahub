# Data Model: Smart Society UI Reskin

The reskin introduces presentation models only. It does not introduce persistent backend records,
change existing records, or change authorization data.

## Screen

| Field | Meaning | Rules |
|---|---|---|
| id | Stable name for the current screen or workflow section | Unique within the frontend. |
| title | User-visible page title | Required and role-neutral unless the role is part of the screen meaning. |
| role set | Roles that may see the screen in the client shell | Presentation aid only; server authorization remains authoritative. |
| actions | Existing actions available on the screen | Action visibility must match the existing role matrix. |
| data states | Loading, empty, ready, partial, denied, unavailable, and error states | State meaning and content must match the pre-reskin behavior. |
| responsive behavior | Desktop/tablet/mobile presentation | Primary actions must remain reachable. |

## Workspace Navigation Item

| Field | Meaning | Rules |
|---|---|---|
| id | Stable destination identifier | Unique in a society workspace. |
| label | Visible navigation label | Use consistent terminology: Secretary maps to SocietyAdministrator; Member maps to FlatOwner. |
| audience | Allowed current-scope roles | Multi-role users receive the union of their permitted items. |
| active state | Current destination | Keyboard and visual indication is required. |
| destination | Existing in-app screen selection | Must preserve the existing screen/workflow. |
| mobile state | Expanded, collapsed, or hidden navigation | Must not block primary content or keyboard navigation. |

## Visual Token Set

| Field | Meaning | Rules |
|---|---|---|
| brand scale | Smart Society accent colors | Retain recognizable green identity. |
| neutral scale | Background, surface, border, and text colors | Must support light and dark themes. |
| semantic scale | Success, warning, error, information states | Must not rely on color alone. |
| type scale | Page, section, label, body, and data typography | Long data must remain readable. |
| spacing/radius/elevation | Layout rhythm and card treatment | Applied consistently across all current screens. |
| focus treatment | Keyboard focus indicator | Must remain visible in both themes. |

## Interaction State

Supported states:

1. `loading`
2. `ready`
3. `empty`
4. `partial`
5. `success`
6. `warning`
7. `error`
8. `denied`
9. `unavailable`

State transitions are driven by the same existing session and request outcomes. The reskin does
not reinterpret an error as empty data or success.

## Reskin Acceptance Record

This is a planning/review concept rather than product data.

| Field | Meaning |
|---|---|
| screen id | Screen reviewed |
| role scenario | User role and society context |
| viewport set | Desktop, tablet, and mobile widths |
| theme set | Light and dark |
| expected outcome | Existing workflow/value to preserve |
| observed outcome | Visual and functional review result |
| result | Pass, issue, or deferred decision |

No acceptance record is required to be stored in the application.
