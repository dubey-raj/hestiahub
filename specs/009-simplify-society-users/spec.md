# Feature Specification: Simplify Society User and Unit Management

**Feature Branch**: `master`

**Created**: 2026-12-26

**Status**: Draft

**Input**: User description: "Simplify the existing User, Resident, and Occupancy behavior by introducing predictable society-prefixed usernames, automatic society administrator onboarding, one active primary unit account, controlled unit assignment changes, unsold and society-owned units, family member and tenant onboarding, separate administration and user-management navigation, and password self-service with platform-admin reset."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Create a Society with Its Default Administrator (Priority: P1)

As a platform administrator, I can create a society and immediately receive a usable administrator account so the society can be onboarded without a separate user-creation step.

**Why this priority**: Society administration cannot begin until an authorized administrator exists.

**Independent Test**: Create a society with a unique society prefix and verify that exactly one enabled society administrator account is created with the expected username and an initial password that requires replacement at first sign-in.

**Acceptance Scenarios**:

1. **Given** a platform administrator is creating a society with prefix `greenfields`, **When** the society is created, **Then** the system creates an enabled `greenfields_admin` account linked to that society.
2. **Given** a new society administrator signs in for the first time, **When** the initial password is accepted, **Then** the administrator is required to choose a new password before accessing society functions.
3. **Given** the proposed society prefix is already in use, **When** the administrator submits the society, **Then** no partial society or account is created and a duplicate-prefix message is shown.

---

### User Story 2 - Manage a Single Primary Resident Account for a Unit (Priority: P1)

As a society administrator, I can assign one current primary resident to a unit while the system prevents competing active unit accounts, so access and billing identify one accountable household representative.

**Why this priority**: This resolves the current ambiguity between users, residents, and occupancy and protects unit access from stale ownership.

**Independent Test**: Assign a primary resident to a vacant unit, then assign a replacement and verify that the replacement has new active access while the previous account loses unit access without losing historical records.

**Acceptance Scenarios**:

1. **Given** a sold unit has no active primary resident account, **When** the society administrator enters the unit resident details and username, **Then** a new account is created and becomes the active primary account for that unit.
2. **Given** a unit already has an active primary resident account, **When** another person is assigned as the new primary resident, **Then** the previous account is deactivated for that unit and the new person receives a newly created account.
3. **Given** an active primary resident has family members on the same unit, **When** another person attempts to become the unit's active primary resident, **Then** the system treats this as a unit assignment change rather than creating a second concurrent primary account.

---

### User Story 3 - Represent Special Unit Statuses and Bill the Correct Party (Priority: P1)

As a society administrator, I can classify a unit as occupied, vacant, unsold, or society-owned so bills for units not assigned to an external resident are issued in the society's name.

**Why this priority**: Correct unit status and bill recipient are necessary for accurate society accounting.

**Independent Test**: Mark units as unsold and society-owned, generate their bills, and verify that the society is the bill recipient and that no resident account is required.

**Acceptance Scenarios**:

1. **Given** a unit is marked unsold, **When** a bill is created for it, **Then** the bill recipient is the society and the unit has no active resident requirement.
2. **Given** a unit is classified as society-owned, **When** its bill is generated, **Then** the society is shown as the responsible party.
3. **Given** an unsold or society-owned unit is later assigned to an external resident, **When** its status changes to occupied, **Then** the next bill uses the active primary resident as the bill recipient.

---

### User Story 4 - Add and Approve Household Residents (Priority: P2)

As a unit's primary resident, I can add family members, and as an owner or authorized society representative, I can submit tenant details for committee approval so household records are complete and controlled.

**Why this priority**: It supports day-to-day resident onboarding without allowing unapproved tenants to enter the active household.

**Independent Test**: Add a family member as the primary resident, submit a tenant as the owner, and approve the tenant as a managing committee member; verify that each transition is visible and authorized.

**Acceptance Scenarios**:

1. **Given** a person is the active primary resident of a unit, **When** valid family-member details are entered, **Then** the family member is added to that household without creating another active primary account.
2. **Given** an owner or authorized society representative has entered tenant details, **When** the details are submitted, **Then** the tenant is pending and a managing committee member can review the request.
3. **Given** a tenant request is pending, **When** an authorized managing committee member approves it, **Then** the tenant can become the active primary resident for the applicable period and the prior assignment is ended.
4. **Given** a tenant request is pending, **When** an authorized reviewer rejects it with a reason, **Then** the request remains traceable and no active unit assignment is created.

---

### User Story 5 - Separate Administration and User Management (Priority: P2)

As a society administrator, I can use distinct Administration and User Management menus so operational society settings and identity tasks are not mixed together.

**Why this priority**: Clear navigation reduces errors and makes current account-management behavior understandable.

**Independent Test**: Sign in as a society administrator and verify that administration functions and user-management functions appear in separate menus with only authorized actions in each.

**Acceptance Scenarios**:

1. **Given** a society administrator opens navigation, **When** the menus are displayed, **Then** Administration and User Management are separate sections.
2. **Given** a society administrator opens User Management, **When** the administrator selects a society user, **Then** the available actions are account and access actions, not general society-configuration actions.
3. **Given** a resident opens navigation, **When** menus are displayed, **Then** society-only administration and user-management actions are not available.

---

### User Story 6 - Change and Reset Passwords (Priority: P2)

As a user, I can change my own password, and as a platform administrator, I can reset any user's password so accounts can be recovered without exposing existing credentials.

**Why this priority**: Initial and ongoing account access requires safe self-service and controlled recovery.

**Independent Test**: Change a user's password with correct verification, then reset that user's password as a platform administrator and verify that the old password is no longer usable.

**Acceptance Scenarios**:

1. **Given** a signed-in user provides the current password and a valid replacement, **When** the change is submitted, **Then** the password is updated and the user is shown a confirmation.
2. **Given** a platform administrator selects any user, **When** a password reset is performed, **Then** the user receives or is issued a temporary password that must be changed at next sign-in.
3. **Given** a user without platform-administrator access attempts to reset another user's password, **When** the action is submitted, **Then** access is denied and no credential changes occur.

### Edge Cases

- A unit is assigned a replacement resident on the same effective date: the prior assignment ends and the new assignment starts with no overlapping active period.
- A username is entered with an existing account name, including differences only in letter case or surrounding spaces: the system rejects it as a duplicate.
- A resident account is deactivated while its person still has family-member history, financial history, or previously submitted approvals: the historical records remain visible to authorized users.
- An unsold or society-owned unit has an old resident assignment: the assignment must be ended before the status and future bill recipient can change.
- A tenant approval is granted after an occupancy change has already occurred: the system prevents the approval from creating an overlapping active primary assignment.
- A family member is recorded in the household but is not granted a login account and is never treated as the unit's active primary resident.
- A society prefix changes after users exist: existing usernames and login history remain unchanged, while newly created committee accounts use the new prefix only after the change is approved.
- A platform administrator resets a password for an inactive account: the temporary credential is created for recovery but the account remains unable to access the unit until explicitly reactivated.
- Committee approval is attempted by a society administrator who is not also a managing committee member: the request is denied unless the administrator holds that approval role.
- A tenant request is withdrawn or rejected: it cannot later be approved without being resubmitted and reviewed again.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST create one enabled society administrator account as part of successful society creation.
- **FR-002**: The society administrator username MUST use `<society-prefix>_admin`, where the society prefix is unique, normalized, and required when the society is created.
- **FR-003**: Society role accounts MUST follow predictable society-prefixed names, including `<society-prefix>_secretary` and `<society-prefix>_treasurer`.
- **FR-004**: A username entered for a unit resident MUST identify the society and unit using the convention `<society-prefix>_<building-prefix>_<wing>_<flat-number>`.
- **FR-005**: The system MUST treat usernames, not email addresses, as the primary sign-in identifier.
- **FR-006**: The resident account username MUST be entered by an authorized society user during onboarding and MUST be editable only before the account is first activated.
- **FR-007**: The system MUST ensure usernames are unique across the platform and MUST reject values that differ only by capitalization or insignificant spaces.
- **FR-008**: The system MUST assign a temporary initial password to every newly created account under an administrator-configured initial-password policy, require the user to replace it at first sign-in, and never display it in ordinary account history or logs.
- **FR-009**: A unit MUST have no more than one active primary resident account at a time.
- **FR-010**: A person with the unit's primary account MUST be presented as the current primary resident, whether that person is an owner or an approved tenant.
- **FR-011**: When a unit's primary resident changes, the system MUST end the previous active assignment, deactivate the previous account's unit access, and create a distinct account for the new primary resident.
- **FR-012**: A unit assignment change MUST preserve the identity, dates, responsible actor, and reason for both the ended and new assignments.
- **FR-013**: The system MUST prevent concurrent active primary assignments for the same unit, including assignments with future or backdated effective dates.
- **FR-014**: A unit MUST support at least the statuses occupied, vacant, unsold, and society-owned.
- **FR-015**: The system MUST name the society as the bill recipient for an unsold or society-owned unit.
- **FR-016**: The system MUST use the active primary resident as the bill recipient for an occupied unit and MUST not require an active resident account for vacant, unsold, or society-owned units.
- **FR-017**: The system MUST prevent an occupied unit from retaining an ended or deactivated primary assignment as its bill recipient.
- **FR-018**: A primary resident MUST be able to add, update, and remove that unit's family-member records without creating additional active primary unit accounts.
- **FR-019**: A family member MUST be represented as a member of the household without a login account and MUST not be treated as the unit's active primary resident.
- **FR-020**: An owner, society administrator, or authorized managing committee member MUST be able to submit tenant details for approval; bulk tenant onboarding MUST be available to authorized society or committee representatives.
- **FR-021**: A tenant submitted for occupancy MUST remain pending and MUST not become the active primary resident until approved by an authorized managing committee member.
- **FR-022**: A tenant approval or rejection MUST record the reviewer, decision, reason when rejected, and decision date.
- **FR-023**: An approved tenant MUST receive a new primary account when the tenant assignment starts; approval alone MUST not activate overlapping unit access before its effective date.
- **FR-024**: The interface MUST provide separate Administration and User Management menus for society administrators.
- **FR-025**: Administration MUST contain society operations and configuration actions, while User Management MUST contain account creation, username, role, activation, family-member, and assignment actions.
- **FR-026**: Society administrators MUST see only administration and user-management functions permitted within their society.
- **FR-027**: Every user MUST be able to change their own password after supplying their current password and a replacement that meets the platform password rules.
- **FR-028**: A platform administrator MUST be able to reset the password of any user without needing to know the user's current password.
- **FR-029**: A password reset MUST invalidate the previous password and require the user to choose a new password at the next sign-in.
- **FR-030**: Unauthorized roles MUST be denied password reset, unit assignment, committee approval, and society-administration actions.
- **FR-031**: The user experience MUST use a single clearly named Account identity, Person profile, Unit, Household assignment, and Approval Request model instead of asking society users to coordinate separate "User," "Resident," and "Occupancy" records.
- **FR-032**: The system MUST preserve historical household assignments, account activation changes, approvals, and bill-recipient changes for authorized audit and correction purposes.
- **FR-033**: Corrections to a person's details or a unit assignment MUST retain the original record and identify the actor, time, and correction reason.
- **FR-034**: A society administrator MUST not be able to access account, person, or unit records belonging to another society.
- **FR-035**: Sensitive personal and credential data MUST not be exposed in user-facing errors, navigation, exports available to unapproved roles, or activity messages.

### Key Entities *(include if feature involves data)*

- **Account**: A username-based identity, its role, society, temporary or active credential state, enabled status, and required first-sign-in change state.
- **Person Profile**: The identity and contact details of an owner, tenant, family member, or society representative without implying that the person has login access.
- **Society**: The managed community, its unique username prefix, administrator account, committee roles, units, and account boundaries.
- **Unit**: A society property identified by building, wing, and flat number, with a status of occupied, vacant, unsold, or society-owned.
- **Household Assignment**: The time-bounded relationship identifying one current primary resident for a unit, the bill recipient, the relationship type, and the actor who made the change.
- **Household Member**: A person associated with the same unit as a family member or other non-primary resident, normally without a primary unit account.
- **Approval Request**: A pending, approved, rejected, or withdrawn request containing tenant details, proposed effective date, submitter, reviewer, decision, and reasons.
- **Audit Record**: A traceable history of account access, assignment, approval, bill-recipient, and credential-administration events.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of successfully created societies have exactly one enabled default administrator account before onboarding is considered complete.
- **SC-002**: 100% of unit-owner and tenant assignment changes result in no more than one active primary account for the unit.
- **SC-003**: 100% of bills for unsold or society-owned units use the society as recipient and 100% of bills for occupied units use the active primary resident.
- **SC-004**: Society administrators can create a primary unit account and assign an existing vacant unit in under 3 minutes on a standard working session.
- **SC-005**: At least 90% of first-time society administrators can locate and distinguish Administration and User Management without assistance.
- **SC-006**: A primary resident can add a family member in under 2 minutes with no additional active primary login created.
- **SC-007**: At least 95% of tenant submissions reach an approval decision without administrator intervention caused by missing or duplicated household records.
- **SC-008**: 100% of password resets remove access through the previous password and require replacement credentials at the next sign-in.
- **SC-009**: Authorized users can retrieve the complete assignment and approval history for a unit without consulting more than one user-facing record.
- **SC-010**: Support requests about which entity to create or update for a resident decrease by at least 50% after rollout compared with the MVP baseline.

## Assumptions

- The society prefix is an immutable unique identifier at onboarding; if a project owner later permits changes, the change affects only newly created usernames while existing usernames remain stable.
- The initial-password policy is configured by the platform, is secure, and is communicated to the intended user through an approved channel; a universal human-readable password value is intentionally not specified in this feature specification.
- A resident username follows the required unit convention and is entered explicitly by an authorized society user rather than generated from an email address. Every onboarded unit supplies the building, wing, and flat-number components needed by that convention.
- A family member is a Person Profile and Household Member record, not an Account, and does not change billing responsibility.
- A tenant becomes a primary resident only after committee approval and on the approved effective date. Owner status and occupancy are related but remain distinct facts.
- Bulk onboarding is a user workflow for submitting multiple person and tenant requests; it does not bypass per-request validation or required approval.
- Society administrators can manage records only in their own society. Platform administrators have cross-society recovery and oversight rights but do not replace society-level operational authorization.
- Existing historical data is migrated into the simplified model without deletion. Ambiguous legacy records require administrative reconciliation before a new active assignment is created.
- Password policy, data retention, and deletion behavior continue to follow approved platform-wide rules; this feature does not alter retention periods.

