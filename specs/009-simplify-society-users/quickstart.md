# Quickstart: Operational Validation

## Purpose

Validate the feature across the React client, .NET 10 API, and net48 API without
creating test cases. The checks below are manual operational checks for a controlled
environment. Refer to [data-model.md](data-model.md) and
[http-api.md](contracts/http-api.md) for the record and request definitions.

## Prerequisites

- SQL Server database containing the migration from this feature.
- Platform administrator username and current password.
- Reachable .NET 10 API URL and net48 API URL pointing to the same controlled
  database, using separate deployment slots.
- Frontend configured with the API URL under validation.
- Approved society/building/wing prefixes and temporary-password delivery path.
- No production personal data.

## Build Validation

From the repository root:

```powershell
dotnet build .\backend\SmartSociety.Api\SmartSociety.Api.csproj
dotnet build .\backend\SmartSocietynet48.Api\SmartSocietynet48.Api.csproj
cd .\front-end
npm run build
```

Expected: all three commands complete without compile/type errors. Any behavioral
or migration verification remains a separate approved gate.

## Repeat the Following Against Each API Base URL

Perform the same operations first against the .NET 10 API and then against the net48
API. Use a fresh controlled society or a resettable environment.

### 1. Validate username login

1. Obtain the platform administrator's username.
2. POST `/api/v1/auth/login` with `username` and `password`.
3. Confirm a normal token is returned.
4. Confirm the old email-login lookup is not used by signing in with an account's
   contact email when it differs from `UserName`; the request must fail.

### 2. Create a society and administrator atomically

1. POST `/api/v1/societies` with prefix `validation`, valid profile fields, and no
   administrator credentials.
2. Confirm one `validation_admin` account and temporary password are returned.
3. Attempt a duplicate prefix and confirm no second society or account is created.
4. Sign in as `validation_admin`.
5. Confirm the normal token is withheld until the mandatory password change is
   completed.
6. POST `/api/v1/auth/password/change`, then sign in normally.

### 3. Validate unit statuses and recipient rules

1. Create an unsold unit and a society-owned unit.
2. Generate a controlled invoice for each.
3. Confirm the society is displayed as recipient.
4. Change a vacant unit to occupied only through a primary-assignment request.
5. Confirm the occupied-unit invoice displays the active primary person.
6. End or replace the assignment and reopen the old invoice; its recipient must
   remain unchanged.

### 4. Validate one primary account per unit

1. Create owner assignment `validation_validation_a_101`.
2. Confirm the response includes a new temporary password and forced-change state.
3. Attempt a second active assignment for the same unit.
4. Confirm the request creates no concurrent account access and no partial record.
5. Replace the owner with an approved effective-dated change.
6. Confirm the old account loses unit access, the new account has access, and both
   assignments remain in household history.

### 5. Validate family members

1. Sign in as the active primary resident.
2. Add one family member.
3. Confirm the member appears once in the household and no account or username is
   created for that person.
4. Attempt to use the family member as the primary resident through the member
   endpoint; confirm access is denied.

### 6. Validate tenant approval

1. As owner or society administrator, submit a tenant request with future
   effective dates.
2. Confirm it remains Pending and no primary account or access is active.
3. Attempt approval as a SocietyAdministrator without CommitteeMember role and
   confirm denial.
4. Approve as CommitteeMember.
5. Confirm assignment/account activation is aligned with the effective date and no
   overlap is possible.
6. Reject another request with a reason and confirm it remains non-activatable.

### 7. Validate password administration

1. As a regular user, change the user's own password with the correct current
   value.
2. Reset another user's password as PlatformAdministrator.
3. Confirm the returned temporary password is not present in audit/log messages.
4. Confirm the old password and previous sessions no longer work.
5. Confirm the reset account must change its password before normal access.

### 8. Validate menus and society isolation

1. Open the React client as SocietyAdministrator.
2. Confirm Administration and User Management are separate sections.
3. Confirm Residents no longer see society-only menus.
4. Attempt to read or mutate a different society's account, unit, person, or
   approval; confirm both APIs deny it.

## Implementation validation recorded on 2026-12-26

- `.NET 10 API`: `dotnet build` completed with zero errors and zero warnings.
- `net48 Infrastructure`: `dotnet build` completed with zero errors; existing
  nullability warnings remain in the compatibility project.
- `React`: `npm run build` completed with zero type errors. Vite reports the existing
  large-bundle warning.
- `net48 API`: this environment does not provide Visual Studio/MSBuild ASP.NET
  reference targets, and `dotnet build` does not resolve the classic web project's
  `System.Web.Http`, Web API, Swashbuckle, JWT, Newtonsoft, or Dapper references.
  The shared Domain/Application and net48 Infrastructure portions compile, but the
  API host requires the documented Visual Studio Developer PowerShell build.
- Manual SQL Server scenarios and legacy reconciliation were not executed because no
  deployable database target or credentialed legacy environment was provided.

## Release Gate

Do not approve production rollout until:

- Both API hosts and React build successfully.
- Each manual flow has equivalent outcomes in both hosts.
- Ambiguous legacy units have been reconciled or explicitly blocked.
- Invoice PDFs, notifications, reports, and lists show the snapshotted recipient.
- Credential values are absent from logs and audit messages.
- Separately approved behavioral, concurrency, and migration test planning has been
  completed.
