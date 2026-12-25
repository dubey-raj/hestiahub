/*
HestiaHub one-time master data

Run this script after sqlserver-setup.sql. It is idempotent and changes only
master/application reference rows; it never recreates schema or transfers data.

The database-wide Identity master record is the PlatformAdministrator role.
Society roles are not ASP.NET Identity roles: they are values assigned through
SocietyRoleAssignments.

Set @ExpectedDatabase. Leave @SocietyId NULL to seed only the global role. Once a
society exists, set @SocietyId to its Id and rerun to seed that society's default
role-permission matrix. Existing permission rows are retained.

No other global master rows are currently defined in the application model.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;

DECLARE @ExpectedDatabase sysname = N'SET_DATABASE_NAME';
DECLARE @SocietyId uniqueidentifier = NULL;
DECLARE @PlatformRoleId uniqueidentifier;

IF NULLIF(@ExpectedDatabase, N'') IS NULL
   OR @ExpectedDatabase = N'SET_DATABASE_NAME'
    THROW 53000, 'Set @ExpectedDatabase to the intended database name.', 1;
IF DB_NAME() COLLATE Latin1_General_100_BIN2 <> @ExpectedDatabase COLLATE Latin1_General_100_BIN2
   OR DATALENGTH(DB_NAME()) <> DATALENGTH(@ExpectedDatabase)
    THROW 53001, 'The selected database does not match @ExpectedDatabase.', 1;
IF DB_ID() <= 4
    THROW 53002, 'Do not seed master data in a system database.', 1;
IF @SocietyId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM [dbo].[Societies] WHERE [Id] = @SocietyId)
    THROW 53003, 'The selected society does not exist.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    IF NOT EXISTS (
        SELECT 1 FROM [dbo].[AspNetRoles]
        WHERE [NormalizedName] = N'PLATFORMADMINISTRATOR'
          AND DATALENGTH([NormalizedName]) = DATALENGTH(N'PLATFORMADMINISTRATOR'))
    BEGIN
        INSERT INTO [dbo].[AspNetRoles]
            ([Id], [Name], [NormalizedName], [ConcurrencyStamp])
        VALUES
            (NEWID(), N'PlatformAdministrator', N'PLATFORMADMINISTRATOR',
             CONVERT(nvarchar(36), NEWID()));
    END;

    SELECT @PlatformRoleId = [Id]
    FROM [dbo].[AspNetRoles]
    WHERE [NormalizedName] = N'PLATFORMADMINISTRATOR'
      AND DATALENGTH([NormalizedName]) = DATALENGTH(N'PLATFORMADMINISTRATOR');

    IF @PlatformRoleId IS NULL
        THROW 53004, 'The PlatformAdministrator role could not be resolved.', 1;

    IF @SocietyId IS NOT NULL
    BEGIN
        DECLARE @Permissions TABLE (
            [Role] nvarchar(50) COLLATE Latin1_General_100_BIN2 NOT NULL,
            [Resource] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
            [Action] nvarchar(50) COLLATE Latin1_General_100_BIN2 NOT NULL,
            PRIMARY KEY ([Role], [Resource], [Action]));

        INSERT INTO @Permissions ([Role], [Resource], [Action]) VALUES
            (N'SocietyAdministrator', N'SocietyProfile', N'Read'),
            (N'SocietyAdministrator', N'SocietyProfile', N'Update'),
            (N'SocietyAdministrator', N'Building', N'Read'),
            (N'SocietyAdministrator', N'Building', N'Create'),
            (N'SocietyAdministrator', N'Wing', N'Read'),
            (N'SocietyAdministrator', N'Wing', N'Create'),
            (N'SocietyAdministrator', N'Floor', N'Read'),
            (N'SocietyAdministrator', N'Floor', N'Create'),
            (N'SocietyAdministrator', N'Flat', N'Read'),
            (N'SocietyAdministrator', N'Flat', N'Create'),
            (N'SocietyAdministrator', N'Flat', N'Update'),
            (N'SocietyAdministrator', N'SocietyMembership', N'Read'),
            (N'SocietyAdministrator', N'SocietyMembership', N'Create'),
            (N'SocietyAdministrator', N'RolePermission', N'Read'),
            (N'SocietyAdministrator', N'RolePermission', N'Update'),
            (N'SocietyAdministrator', N'Resident', N'Read'),
            (N'SocietyAdministrator', N'Resident', N'Create'),
            (N'SocietyAdministrator', N'Resident', N'Update'),
            (N'SocietyAdministrator', N'FamilyMember', N'Read'),
            (N'SocietyAdministrator', N'FamilyMember', N'Create'),
            (N'SocietyAdministrator', N'Ownership', N'Read'),
            (N'SocietyAdministrator', N'Ownership', N'Create'),
            (N'SocietyAdministrator', N'Occupancy', N'Read'),
            (N'SocietyAdministrator', N'Occupancy', N'Create'),
            (N'SocietyAdministrator', N'DirectoryVisibility', N'Read'),
            (N'SocietyAdministrator', N'DirectoryVisibility', N'Update'),
            (N'SocietyAdministrator', N'Document', N'Read'),
            (N'SocietyAdministrator', N'Document', N'Create'),
            (N'SocietyAdministrator', N'ChargeRule', N'Read'),
            (N'SocietyAdministrator', N'ChargeRule', N'Create'),
            (N'SocietyAdministrator', N'BillingCycle', N'Read'),
            (N'SocietyAdministrator', N'BillingCycle', N'Create'),
            (N'SocietyAdministrator', N'Invoice', N'Read'),
            (N'SocietyAdministrator', N'Invoice', N'Create'),
            (N'SocietyAdministrator', N'Payment', N'Read'),
            (N'SocietyAdministrator', N'FlatBalance', N'Read'),
            (N'SocietyAdministrator', N'FinancialAdjustment', N'Read'),
            (N'SocietyAdministrator', N'Notification', N'Read'),
            (N'SocietyAdministrator', N'NotificationDeliveryFailure', N'Read'),
            (N'SocietyAdministrator', N'Dashboard', N'Read'),
            (N'SocietyAdministrator', N'Report', N'Read'),
            (N'Treasurer', N'Flat', N'Read'),
            (N'Treasurer', N'ChargeRule', N'Read'),
            (N'Treasurer', N'ChargeRule', N'Create'),
            (N'Treasurer', N'BillingCycle', N'Read'),
            (N'Treasurer', N'BillingCycle', N'Create'),
            (N'Treasurer', N'Invoice', N'Read'),
            (N'Treasurer', N'Invoice', N'Create'),
            (N'Treasurer', N'Payment', N'Read'),
            (N'Treasurer', N'Payment', N'Create'),
            (N'Treasurer', N'FlatBalance', N'Read'),
            (N'Treasurer', N'FinancialAdjustment', N'Read'),
            (N'Treasurer', N'FinancialAdjustment', N'Create'),
            (N'Treasurer', N'Notification', N'Read'),
            (N'Treasurer', N'Dashboard', N'Read'),
            (N'Treasurer', N'Report', N'Read'),
            (N'FlatOwner', N'Invoice', N'Read'),
            (N'FlatOwner', N'Payment', N'Read'),
            (N'FlatOwner', N'FlatBalance', N'Read'),
            (N'FlatOwner', N'MyFlat', N'Read'),
            (N'FlatOwner', N'Notification', N'Read'),
            (N'FlatOwner', N'Dashboard', N'Read'),
            (N'Tenant', N'Notification', N'Read'),
            (N'CommitteeMember', N'Notification', N'Read'),
            (N'MaintenanceStaff', N'Notification', N'Read');

        INSERT INTO [dbo].[RolePermissions]
            ([Id], [SocietyId], [Role], [Resource], [Action])
        SELECT NEWID(), @SocietyId, permission.[Role],
               permission.[Resource], permission.[Action]
        FROM @Permissions AS permission
        WHERE NOT EXISTS (
            SELECT 1
            FROM [dbo].[RolePermissions] AS existing
            WHERE existing.[SocietyId] = @SocietyId
              AND existing.[Role] = permission.[Role]
              AND existing.[Resource] = permission.[Resource]
              AND DATALENGTH(existing.[Resource]) = DATALENGTH(permission.[Resource])
              AND existing.[Action] = permission.[Action]
              AND DATALENGTH(existing.[Action]) = DATALENGTH(permission.[Action]));
    END;

    COMMIT TRANSACTION;
    PRINT N'HestiaHub master data is present.' +
        CASE WHEN @SocietyId IS NULL
             THEN N' No society was selected; global roles only were seeded.'
             ELSE N' Default permissions were seeded for the selected society.'
        END;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
