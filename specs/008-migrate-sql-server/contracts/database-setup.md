# Database Setup and Operations Contract

## Inputs and prerequisites

- A provisioned target SQL Server database selected explicitly in an SSMS query window.
- A confirmed engine build and compatible database compatibility level; setup and
  future EF-generated SQL must support that level.
- An operator identity authorized to inspect dependencies and create/drop the
  application-owned schema objects. Both API runtime logins receive only the
  permissions required by their operations and transaction-owned application locks.
- A script header and operator guide that state database scope, full object ownership,
  prerequisites, permissions, expected results, rerun consequences and recovery.
- External provisioning of the first administrator; no embedded user, password or
  production data in the script.

## Execution and destructive boundary

1. The operator confirms the SSMS connection, selected database and impact before
   executing the single delivered script. Require an explicit expected database name
   and destructive confirmation, reject a mismatch or system database, and stop before
   making changes. The script must not choose another database or run automatically
   during application startup.
2. On an empty target, the script creates all required schema objects and required
   reference data for both hosts.
3. On a target with application-owned tables, it deletes and recreates those tables
   and their data. It must not drop or modify the database or unrelated objects.
4. Before destructive work, validate object ownership, permissions and external
   dependencies. If safe recreation would require modifying unrelated objects or
   ownership is ambiguous, stop visibly without making destructive changes.
5. Failure must be visible to the operator; success must not be reported after a
   failed batch. Document the transaction/batch behavior and recovery or retry steps.
   Do not claim atomic rollback for interruption modes that cannot guarantee it.

## Completion

- A successful run yields one coherent schema usable by both hosts without a separate
  schema-creation command; schema version bookkeeping matches the actual baseline.
- Initial required reference data is present, but no existing users, society records,
  credentials, documents or financial history are transferred.
- Future schema changes have one documented owner and reviewed deployment order.
- Output and logs contain no passwords, personal information or sensitive record data.

## Database connection contract

Both hosts use the protected `ConnectionStrings__Society` deployment setting with a
SQL Server login and password. Remote connections require encryption and validated
server identity; secrets must not be committed or displayed. Existing host-specific
configuration requirements remain in force. Hosts share one database and compatible
schema and never require a running PostgreSQL server.
