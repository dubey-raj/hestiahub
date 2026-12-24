/*
HestiaHub fresh SQL Server setup

WARNING: This script deletes and recreates its application-owned tables and all
their data, including accounts, financial records and audit history. It does not
transfer PostgreSQL data or create an administrator.

Run the entire script in one SSMS query window connected to the intended database.
Set both variables below after verifying the connection and data-loss impact.
SQL Server 2022 or newer, database compatibility level 150 or newer, and CONTROL
permission on the database are required. Run during an exclusive maintenance
window: application traffic and other schema changes must be stopped.

Only objects carrying this script's ownership markers are eligible for removal.
Existing unmarked objects, external dependencies, explicit object permissions,
and active database DDL triggers cause setup to stop. If setup fails, inspect the
error and transaction state; close the query window if the connection is lost.
Do not remove unmarked objects. Resolve ownership or dependency conflicts with
the database owner before retrying.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;

DECLARE @ExpectedDatabase sysname = N'SET_DATABASE_NAME';
DECLARE @ConfirmDestructiveReset bit = 0;
DECLARE @OwnerProperty sysname = N'HestiaHub.SchemaOwner';
DECLARE @OwnerValue nvarchar(128) = N'HestiaHub.SqlServer.Baseline.v1';
DECLARE @LockResult int;

IF @@TRANCOUNT <> 0
    THROW 51000, 'Run setup without an existing transaction.', 1;
IF @ExpectedDatabase = N'SET_DATABASE_NAME' OR @ExpectedDatabase IS NULL
    THROW 51001, 'Set @ExpectedDatabase to the intended database name.', 1;
IF DB_NAME() COLLATE Latin1_General_100_BIN2 <> @ExpectedDatabase COLLATE Latin1_General_100_BIN2
   OR DATALENGTH(DB_NAME()) <> DATALENGTH(@ExpectedDatabase)
    THROW 51002, 'The selected database does not match @ExpectedDatabase.', 1;
IF @ConfirmDestructiveReset <> 1
    THROW 51003, 'Set @ConfirmDestructiveReset to 1 after confirming data loss.', 1;
IF DB_ID() <= 4 OR DB_NAME() IN (N'master', N'model', N'msdb', N'tempdb')
    THROW 51004, 'System databases cannot be used for setup.', 1;
IF TRY_CONVERT(int, SERVERPROPERTY('ProductMajorVersion')) < 16
   OR TRY_CONVERT(int, SERVERPROPERTY('ProductMajorVersion')) IS NULL
    THROW 51005, 'SQL Server 2022 or newer is required.', 1;
IF NOT EXISTS (SELECT 1 FROM sys.databases
               WHERE database_id = DB_ID() AND compatibility_level >= 150
                 AND state = 0 AND is_read_only = 0)
    THROW 51006, 'The database must be online, writable, and at compatibility level 150 or newer.', 1;
IF ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'CONTROL'), 0) <> 1
    THROW 51007, 'CONTROL permission on the target database is required.', 1;
IF EXISTS (SELECT 1 FROM sys.triggers WHERE parent_class = 0 AND is_disabled = 0)
    THROW 51008, 'Enabled database DDL triggers require review before setup.', 1;

DECLARE @Tables TABLE ([Name] sysname NOT NULL PRIMARY KEY);
INSERT INTO @Tables ([Name]) VALUES
    (N'__HestiaHubMigrationsHistory'),
    (N'AspNetRoles'),
    (N'AspNetUsers'),
    (N'AuditEvents'),
    (N'Societies'),
    (N'AspNetRoleClaims'),
    (N'AspNetUserClaims'),
    (N'AspNetUserLogins'),
    (N'AspNetUserRoles'),
    (N'AspNetUserTokens'),
    (N'RefreshSessions'),
    (N'BillingCycles'),
    (N'Buildings'),
    (N'DirectoryVisibilities'),
    (N'Documents'),
    (N'FinancialSubmissions'),
    (N'PenaltyPolicies'),
    (N'Residents'),
    (N'RolePermissions'),
    (N'SocietyMemberships'),
    (N'Wings'),
    (N'FamilyMembers'),
    (N'SocietyRoleAssignments'),
    (N'Floors'),
    (N'Flats'),
    (N'AdvanceBalances'),
    (N'ChargeRules'),
    (N'Invoices'),
    (N'Occupancies'),
    (N'Ownerships'),
    (N'Payments'),
    (N'InvoiceLines'),
    (N'InvoicePaymentRequests'),
    (N'FinancialAdjustments'),
    (N'Notifications'),
    (N'PenaltySettlements'),
    (N'PaymentAllocations'),
    (N'NotificationDeliveryFailures'),
    (N'AdvanceMovements'),
    (N'FinancialAdjustmentAllocations');

DECLARE @PlannedConstraints TABLE ([Name] sysname NOT NULL PRIMARY KEY);
INSERT INTO @PlannedConstraints ([Name]) VALUES
    (N'PK___HestiaHubMigrationsHistory'),
    (N'PK_AspNetRoles'),
    (N'PK_AspNetUsers'),
    (N'PK_AuditEvents'),
    (N'CK_AuditEvent_Outcome'),
    (N'PK_Societies'),
    (N'PK_AspNetRoleClaims'),
    (N'FK_AspNetRoleClaims_AspNetRoles_RoleId'),
    (N'PK_AspNetUserClaims'),
    (N'FK_AspNetUserClaims_AspNetUsers_UserId'),
    (N'PK_AspNetUserLogins'),
    (N'CK_AspNetUserLogins_EncodedKeys'),
    (N'FK_AspNetUserLogins_AspNetUsers_UserId'),
    (N'PK_AspNetUserRoles'),
    (N'FK_AspNetUserRoles_AspNetRoles_RoleId'),
    (N'FK_AspNetUserRoles_AspNetUsers_UserId'),
    (N'PK_AspNetUserTokens'),
    (N'CK_AspNetUserTokens_EncodedKeys'),
    (N'FK_AspNetUserTokens_AspNetUsers_UserId'),
    (N'PK_RefreshSessions'),
    (N'FK_RefreshSessions_AspNetUsers_UserId'),
    (N'PK_BillingCycles'),
    (N'AK_BillingCycles_Id_SocietyId'),
    (N'CK_BillingCycle_Dates'),
    (N'FK_BillingCycles_AspNetUsers_CreatedBy'),
    (N'FK_BillingCycles_Societies_SocietyId'),
    (N'PK_Buildings'),
    (N'AK_Buildings_Id_SocietyId'),
    (N'FK_Buildings_Societies_SocietyId'),
    (N'PK_DirectoryVisibilities'),
    (N'FK_DirectoryVisibilities_Societies_SocietyId'),
    (N'PK_Documents'),
    (N'FK_Documents_AspNetUsers_UploadedBy'),
    (N'FK_Documents_Societies_SocietyId'),
    (N'PK_FinancialSubmissions'),
    (N'FK_FinancialSubmissions_AspNetUsers_ActorId'),
    (N'FK_FinancialSubmissions_Societies_SocietyId'),
    (N'PK_PenaltyPolicies'),
    (N'AK_PenaltyPolicies_Id_SocietyId'),
    (N'CK_PenaltyPolicy_Dates'),
    (N'CK_PenaltyPolicy_MonthlyAmount'),
    (N'CK_PenaltyPolicy_TaxRate'),
    (N'FK_PenaltyPolicies_AspNetUsers_CreatedBy'),
    (N'FK_PenaltyPolicies_Societies_SocietyId'),
    (N'PK_Residents'),
    (N'AK_Residents_Id_SocietyId'),
    (N'CK_Resident_Status'),
    (N'FK_Residents_AspNetUsers_UserId'),
    (N'FK_Residents_Societies_SocietyId'),
    (N'PK_RolePermissions'),
    (N'CK_RolePermission_Role'),
    (N'FK_RolePermissions_Societies_SocietyId'),
    (N'PK_SocietyMemberships'),
    (N'CK_SocietyMembership_Status'),
    (N'FK_SocietyMemberships_AspNetUsers_UserId'),
    (N'FK_SocietyMemberships_Societies_SocietyId'),
    (N'PK_Wings'),
    (N'AK_Wings_Id_SocietyId'),
    (N'FK_Wings_Buildings_BuildingId_SocietyId'),
    (N'FK_Wings_Societies_SocietyId'),
    (N'PK_FamilyMembers'),
    (N'FK_FamilyMembers_Residents_ResidentId_SocietyId'),
    (N'FK_FamilyMembers_Societies_SocietyId'),
    (N'PK_SocietyRoleAssignments'),
    (N'CK_SocietyRoleAssignment_EffectiveDates'),
    (N'CK_SocietyRoleAssignment_Role'),
    (N'FK_SocietyRoleAssignments_SocietyMemberships_MembershipId'),
    (N'PK_Floors'),
    (N'AK_Floors_Id_SocietyId'),
    (N'FK_Floors_Societies_SocietyId'),
    (N'FK_Floors_Wings_WingId_SocietyId'),
    (N'PK_Flats'),
    (N'AK_Flats_Id_SocietyId'),
    (N'CK_Flat_Area'),
    (N'CK_Flat_OccupancyStatus'),
    (N'CK_Flat_ParkingCount'),
    (N'CK_Flat_SharedParkingAllocation'),
    (N'FK_Flats_Floors_FloorId_SocietyId'),
    (N'FK_Flats_Societies_SocietyId'),
    (N'PK_AdvanceBalances'),
    (N'AK_AdvanceBalances_SocietyId_FlatId'),
    (N'CK_AdvanceBalance_Amount'),
    (N'FK_AdvanceBalances_Flats_FlatId_SocietyId'),
    (N'PK_ChargeRules'),
    (N'AK_ChargeRules_Id_SocietyId'),
    (N'CK_ChargeRule_EffectiveDates'),
    (N'CK_ChargeRule_Rate'),
    (N'CK_ChargeRule_TaxRate'),
    (N'CK_ChargeRule_Version'),
    (N'FK_ChargeRules_AspNetUsers_CreatedBy'),
    (N'FK_ChargeRules_Flats_FlatId_SocietyId'),
    (N'FK_ChargeRules_Societies_SocietyId'),
    (N'PK_Invoices'),
    (N'AK_Invoices_Id_SocietyId'),
    (N'CK_Invoice_Amounts'),
    (N'FK_Invoices_AspNetUsers_CreatedBy'),
    (N'FK_Invoices_BillingCycles_CycleId_SocietyId'),
    (N'FK_Invoices_Flats_FlatId_SocietyId'),
    (N'PK_Occupancies'),
    (N'CK_Occupancy_MoveDates'),
    (N'FK_Occupancies_Flats_FlatId_SocietyId'),
    (N'FK_Occupancies_Residents_ResidentId_SocietyId'),
    (N'PK_Ownerships'),
    (N'CK_Ownership_EffectiveDates'),
    (N'FK_Ownerships_Flats_FlatId_SocietyId'),
    (N'FK_Ownerships_Residents_ResidentId_SocietyId'),
    (N'PK_Payments'),
    (N'AK_Payments_Id_SocietyId'),
    (N'AK_Payments_Id_SocietyId_FlatId'),
    (N'CK_Payment_Amount'),
    (N'CK_Payment_Currency'),
    (N'CK_Payment_Status'),
    (N'FK_Payments_AspNetUsers_CreatedBy'),
    (N'FK_Payments_Flats_FlatId_SocietyId'),
    (N'FK_Payments_Societies_SocietyId'),
    (N'PK_InvoiceLines'),
    (N'AK_InvoiceLines_Id_SocietyId_InvoiceId'),
    (N'CK_InvoiceLine_Amounts'),
    (N'FK_InvoiceLines_ChargeRules_RuleId_SocietyId'),
    (N'FK_InvoiceLines_Invoices_InvoiceId_SocietyId'),
    (N'PK_InvoicePaymentRequests'),
    (N'AK_InvoicePaymentRequests_Id_SocietyId'),
    (N'CK_InvoicePaymentRequest_Amount'),
    (N'CK_InvoicePaymentRequest_Currency'),
    (N'CK_InvoicePaymentRequest_Superseded'),
    (N'FK_InvoicePaymentRequests_Invoices_InvoiceId_SocietyId'),
    (N'PK_FinancialAdjustments'),
    (N'AK_FinancialAdjustments_Id_SocietyId'),
    (N'CK_FinancialAdjustment_Replacement'),
    (N'FK_FinancialAdjustments_AspNetUsers_CreatedBy'),
    (N'FK_FinancialAdjustments_Payments_OriginalPaymentId'),
    (N'FK_FinancialAdjustments_Payments_ReplacementPaymentId'),
    (N'PK_Notifications'),
    (N'AK_Notifications_Id_SocietyId'),
    (N'FK_Notifications_AspNetUsers_RecipientUserId'),
    (N'FK_Notifications_Invoices_RelatedInvoiceId_SocietyId'),
    (N'FK_Notifications_Payments_RelatedPaymentId_SocietyId'),
    (N'FK_Notifications_Societies_SocietyId'),
    (N'PK_PenaltySettlements'),
    (N'AK_PenaltySettlements_Id_SocietyId'),
    (N'CK_PenaltySettlement_Amounts'),
    (N'FK_PenaltySettlements_Invoices_InvoiceId_SocietyId'),
    (N'FK_PenaltySettlements_Payments_PaymentId_SocietyId'),
    (N'FK_PenaltySettlements_Societies_SocietyId'),
    (N'PK_PaymentAllocations'),
    (N'AK_PaymentAllocations_Id_SocietyId_PaymentId'),
    (N'CK_PaymentAllocation_Amounts'),
    (N'CK_PaymentAllocation_LineAmount'),
    (N'CK_PaymentAllocation_Source'),
    (N'CK_PaymentAllocation_TaxAmount'),
    (N'FK_PaymentAllocations_InvoiceLines_InvoiceLineId_SocietyId_InvoiceId'),
    (N'FK_PaymentAllocations_Invoices_InvoiceId_SocietyId'),
    (N'FK_PaymentAllocations_Payments_PaymentId_SocietyId_FlatId'),
    (N'PK_NotificationDeliveryFailures'),
    (N'FK_NotificationDeliveryFailures_AspNetUsers_RecipientUserId'),
    (N'FK_NotificationDeliveryFailures_Notifications_NotificationId_SocietyId'),
    (N'FK_NotificationDeliveryFailures_Societies_SocietyId'),
    (N'PK_AdvanceMovements'),
    (N'CK_AdvanceMovement_Amount'),
    (N'CK_AdvanceMovement_Kind'),
    (N'CK_AdvanceMovement_RunningBalance'),
    (N'FK_AdvanceMovements_AspNetUsers_CreatedBy'),
    (N'FK_AdvanceMovements_PaymentAllocations_PaymentAllocationId_SocietyId_SourcePaymentId'),
    (N'FK_AdvanceMovements_Payments_SourcePaymentId_SocietyId_FlatId'),
    (N'PK_FinancialAdjustmentAllocations'),
    (N'CK_FinancialAdjustmentAllocation_Amounts'),
    (N'CK_FinancialAdjustmentAllocation_Reversal'),
    (N'FK_FinancialAdjustmentAllocations_FinancialAdjustments_FinancialAdjustmentId_SocietyId'),
    (N'FK_FinancialAdjustmentAllocations_InvoiceLines_InvoiceLineId_SocietyId_InvoiceId'),
    (N'FK_FinancialAdjustmentAllocations_Invoices_InvoiceId_SocietyId'),
    (N'FK_FinancialAdjustmentAllocations_PaymentAllocations_OriginalAllocationId');

BEGIN TRY
    BEGIN TRANSACTION;
    EXEC @LockResult = sys.sp_getapplock
        @Resource = N'HestiaHub.Setup', @LockMode = N'Exclusive',
        @LockOwner = N'Transaction', @DbPrincipal = N'public', @LockTimeout = 0;
    IF @LockResult < 0
        THROW 51009, 'Another setup operation holds the setup lock.', 1;

    DECLARE @Owned TABLE (ObjectId int NOT NULL PRIMARY KEY, [Name] sysname NOT NULL);
    IF EXISTS (
        SELECT 1 FROM @Tables AS manifest
        JOIN sys.objects AS o ON o.schema_id = SCHEMA_ID(N'dbo') AND o.name = manifest.[Name]
        WHERE o.type <> 'U'
           OR o.name COLLATE Latin1_General_100_BIN2 <> manifest.[Name] COLLATE Latin1_General_100_BIN2
           OR DATALENGTH(o.name) <> DATALENGTH(manifest.[Name]))
        THROW 51010, 'A planned table name is occupied by a different object.', 1;

    INSERT INTO @Owned (ObjectId, [Name])
    SELECT o.object_id, manifest.[Name]
    FROM @Tables AS manifest
    JOIN sys.tables AS o ON o.schema_id = SCHEMA_ID(N'dbo') AND o.name = manifest.[Name];

    DECLARE @TableName sysname, @ObjectName sysname, @Sql nvarchar(max), @Rows bigint;
    DECLARE lock_tables CURSOR LOCAL FAST_FORWARD FOR SELECT [Name] FROM @Owned ORDER BY [Name];
    OPEN lock_tables;
    FETCH NEXT FROM lock_tables INTO @TableName;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SET @Sql = N'SELECT @rows = COUNT_BIG(*) FROM [dbo].' + QUOTENAME(@TableName) +
                   N' WITH (TABLOCKX, HOLDLOCK);';
        EXEC sys.sp_executesql @Sql, N'@rows bigint OUTPUT', @rows = @Rows OUTPUT;
        FETCH NEXT FROM lock_tables INTO @TableName;
    END;
    CLOSE lock_tables;
    DEALLOCATE lock_tables;

    IF EXISTS (
        SELECT 1 FROM @Owned AS owned
        WHERE NOT EXISTS (
            SELECT 1 FROM sys.extended_properties AS p
            WHERE p.class = 1 AND p.major_id = owned.ObjectId AND p.minor_id = 0
              AND p.name = @OwnerProperty AND CONVERT(nvarchar(128), p.value) = @OwnerValue))
        THROW 51011, 'An existing table has no trusted HestiaHub ownership marker.', 1;

    IF EXISTS (
        SELECT 1 FROM @Owned AS owned
        JOIN sys.columns AS c ON c.object_id = owned.ObjectId
        WHERE NOT EXISTS (
            SELECT 1 FROM sys.extended_properties AS p
            WHERE p.class = 1 AND p.major_id = owned.ObjectId AND p.minor_id = c.column_id
              AND p.name = @OwnerProperty AND CONVERT(nvarchar(128), p.value) = @OwnerValue))
        THROW 51012, 'An existing application table has an unowned column.', 1;

    IF EXISTS (
        SELECT 1 FROM @Owned AS owned
        JOIN sys.indexes AS i ON i.object_id = owned.ObjectId AND i.index_id > 0
        WHERE NOT EXISTS (
            SELECT 1 FROM sys.extended_properties AS p
            WHERE p.class = 7 AND p.major_id = owned.ObjectId AND p.minor_id = i.index_id
              AND p.name = @OwnerProperty AND CONVERT(nvarchar(128), p.value) = @OwnerValue))
        THROW 51013, 'An existing application table has an unowned index.', 1;

    IF EXISTS (
        SELECT 1 FROM @Owned AS owned
        JOIN sys.objects AS child ON child.parent_object_id = owned.ObjectId
        WHERE child.type NOT IN ('C', 'D', 'F', 'PK', 'UQ')
           OR NOT EXISTS (
               SELECT 1 FROM sys.extended_properties AS p
               WHERE p.class = 1 AND p.major_id = child.object_id AND p.minor_id = 0
                 AND p.name = @OwnerProperty AND CONVERT(nvarchar(128), p.value) = @OwnerValue))
        THROW 51014, 'An existing application table has an unowned dependent object.', 1;

    IF EXISTS (
        SELECT 1 FROM @Owned AS owned
        JOIN sys.stats AS s ON s.object_id = owned.ObjectId
        WHERE s.user_created = 1)
        THROW 51015, 'An application table has manually created statistics.', 1;
    IF EXISTS (
        SELECT 1 FROM @Owned AS owned
        JOIN sys.tables AS t ON t.object_id = owned.ObjectId
        WHERE t.temporal_type <> 0 OR t.is_tracked_by_cdc = 1 OR t.is_memory_optimized = 1
           OR t.is_replicated = 1 OR t.is_merge_published = 1
           OR EXISTS (SELECT 1 FROM sys.change_tracking_tables AS ct WHERE ct.object_id = t.object_id))
        THROW 51016, 'An application table has additional database features requiring review.', 1;
    IF EXISTS (
        SELECT 1 FROM sys.database_permissions AS p
        JOIN @Owned AS owned ON p.class = 1 AND p.major_id = owned.ObjectId)
        THROW 51017, 'Explicit permissions on application tables would be lost.', 1;
    IF EXISTS (
        SELECT 1 FROM sys.foreign_keys AS fk
        JOIN @Owned AS target ON target.ObjectId = fk.referenced_object_id
        WHERE NOT EXISTS (SELECT 1 FROM @Owned AS source WHERE source.ObjectId = fk.parent_object_id))
        THROW 51018, 'An unrelated foreign key references an application table.', 1;
    IF EXISTS (
        SELECT 1 FROM sys.sql_expression_dependencies AS d
        JOIN @Owned AS target ON target.ObjectId = d.referenced_id
        LEFT JOIN sys.objects AS source ON source.object_id = d.referencing_id
        WHERE NOT EXISTS (SELECT 1 FROM @Owned AS owned
                          WHERE owned.ObjectId = d.referencing_id OR owned.ObjectId = source.parent_object_id))
        THROW 51019, 'An unrelated object depends on an application table.', 1;
    IF EXISTS (
        SELECT 1 FROM sys.sql_expression_dependencies AS d
        JOIN @Tables AS target ON target.[Name] = d.referenced_entity_name
        LEFT JOIN sys.objects AS source ON source.object_id = d.referencing_id
        WHERE d.referenced_id IS NULL
          AND (d.referenced_database_name IS NULL OR d.referenced_database_name = DB_NAME())
          AND (d.referenced_schema_name IS NULL OR d.referenced_schema_name = N'dbo')
          AND NOT EXISTS (SELECT 1 FROM @Owned AS owned
                          WHERE owned.ObjectId = d.referencing_id OR owned.ObjectId = source.parent_object_id))
        THROW 51023, 'An unresolved object dependency may reference an application table.', 1;
    IF EXISTS (
        SELECT 1 FROM sys.synonyms AS synonym
        JOIN @Tables AS target ON PARSENAME(synonym.base_object_name, 1) = target.[Name]
        WHERE (PARSENAME(synonym.base_object_name, 2) IS NULL
               OR PARSENAME(synonym.base_object_name, 2) = N'dbo')
          AND (PARSENAME(synonym.base_object_name, 3) IS NULL
               OR PARSENAME(synonym.base_object_name, 3) = DB_NAME()))
        THROW 51020, 'A synonym may depend on an application table.', 1;
    IF EXISTS (
        SELECT 1 FROM @PlannedConstraints AS planned
        JOIN sys.objects AS o ON o.schema_id = SCHEMA_ID(N'dbo') AND o.name = planned.[Name]
        WHERE NOT EXISTS (SELECT 1 FROM @Owned AS owned WHERE owned.ObjectId = o.parent_object_id))
        THROW 51021, 'A planned constraint name belongs to an unrelated object.', 1;

    DECLARE drop_foreign_keys CURSOR LOCAL FAST_FORWARD FOR
        SELECT owned.[Name], fk.name FROM @Owned AS owned
        JOIN sys.foreign_keys AS fk ON fk.parent_object_id = owned.ObjectId;
    OPEN drop_foreign_keys;
    FETCH NEXT FROM drop_foreign_keys INTO @TableName, @ObjectName;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SET @Sql = N'ALTER TABLE [dbo].' + QUOTENAME(@TableName) +
                   N' DROP CONSTRAINT ' + QUOTENAME(@ObjectName) + N';';
        EXEC sys.sp_executesql @Sql;
        FETCH NEXT FROM drop_foreign_keys INTO @TableName, @ObjectName;
    END;
    CLOSE drop_foreign_keys;
    DEALLOCATE drop_foreign_keys;

    DECLARE drop_tables CURSOR LOCAL FAST_FORWARD FOR SELECT [Name] FROM @Owned;
    OPEN drop_tables;
    FETCH NEXT FROM drop_tables INTO @TableName;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        SET @Sql = N'DROP TABLE [dbo].' + QUOTENAME(@TableName) + N';';
        EXEC sys.sp_executesql @Sql;
        FETCH NEXT FROM drop_tables INTO @TableName;
    END;
    CLOSE drop_tables;
    DEALLOCATE drop_tables;

    EXEC sys.sp_executesql N'CREATE TABLE [dbo].[__HestiaHubMigrationsHistory] (
    [MigrationId] nvarchar(150) NOT NULL,
    [ProductVersion] nvarchar(32) NOT NULL,
    CONSTRAINT [PK___HestiaHubMigrationsHistory] PRIMARY KEY ([MigrationId])
);

CREATE TABLE [dbo].[AspNetRoles] (
    [Id] uniqueidentifier NOT NULL,
    [NormalizedNameByteLength] AS DATALENGTH([NormalizedName]) PERSISTED,
    [Name] nvarchar(256) COLLATE Latin1_General_100_BIN2 NULL,
    [NormalizedName] nvarchar(256) COLLATE Latin1_General_100_BIN2 NULL,
    [ConcurrencyStamp] nvarchar(max) COLLATE Latin1_General_100_BIN2 NULL,
    CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
);

CREATE TABLE [dbo].[AspNetUsers] (
    [Id] uniqueidentifier NOT NULL,
    [NormalizedUserNameByteLength] AS DATALENGTH([NormalizedUserName]) PERSISTED,
    [UserName] nvarchar(256) COLLATE Latin1_General_100_BIN2 NULL,
    [NormalizedUserName] nvarchar(256) COLLATE Latin1_General_100_BIN2 NULL,
    [Email] nvarchar(256) COLLATE Latin1_General_100_BIN2 NULL,
    [NormalizedEmail] nvarchar(256) COLLATE Latin1_General_100_BIN2 NULL,
    [EmailConfirmed] bit NOT NULL,
    [PasswordHash] nvarchar(max) COLLATE Latin1_General_100_BIN2 NULL,
    [SecurityStamp] nvarchar(max) COLLATE Latin1_General_100_BIN2 NULL,
    [ConcurrencyStamp] nvarchar(max) COLLATE Latin1_General_100_BIN2 NULL,
    [PhoneNumber] nvarchar(max) COLLATE Latin1_General_100_BIN2 NULL,
    [PhoneNumberConfirmed] bit NOT NULL,
    [TwoFactorEnabled] bit NOT NULL,
    [LockoutEnd] datetimeoffset NULL,
    [LockoutEnabled] bit NOT NULL,
    [AccessFailedCount] int NOT NULL,
    CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
);

CREATE TABLE [dbo].[AuditEvents] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NULL,
    [ActorId] nvarchar(max) COLLATE Latin1_General_100_BIN2 NULL,
    [Action] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [ResourceType] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [ResourceId] uniqueidentifier NULL,
    [OccurredAt] datetimeoffset NOT NULL,
    [Outcome] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [TraceId] nvarchar(max) COLLATE Latin1_General_100_BIN2 NULL,
    CONSTRAINT [PK_AuditEvents] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_AuditEvent_Outcome] CHECK ("Outcome" IN (''Allowed'', ''Denied'', ''Succeeded'', ''Failed'') AND DATALENGTH("Outcome") = DATALENGTH(RTRIM("Outcome")))
);

CREATE TABLE [dbo].[Societies] (
    [Id] uniqueidentifier NOT NULL,
    [Name] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Address] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [FinancialYearDefinition] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Status] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    CONSTRAINT [PK_Societies] PRIMARY KEY ([Id])
);

CREATE TABLE [dbo].[AspNetRoleClaims] (
    [Id] int NOT NULL IDENTITY,
    [RoleId] uniqueidentifier NOT NULL,
    [ClaimType] nvarchar(max) COLLATE Latin1_General_100_BIN2 NULL,
    [ClaimValue] nvarchar(max) COLLATE Latin1_General_100_BIN2 NULL,
    CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [dbo].[AspNetRoles] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [dbo].[AspNetUserClaims] (
    [Id] int NOT NULL IDENTITY,
    [UserId] uniqueidentifier NOT NULL,
    [ClaimType] nvarchar(max) COLLATE Latin1_General_100_BIN2 NULL,
    [ClaimValue] nvarchar(max) COLLATE Latin1_General_100_BIN2 NULL,
    CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [dbo].[AspNetUserLogins] (
    [LoginProvider] nvarchar(129) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [ProviderKey] nvarchar(129) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [ProviderDisplayName] nvarchar(max) COLLATE Latin1_General_100_BIN2 NULL,
    [UserId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
    CONSTRAINT [CK_AspNetUserLogins_EncodedKeys] CHECK (RIGHT([LoginProvider], 1) = NCHAR(1) AND RIGHT([ProviderKey], 1) = NCHAR(1)),
    CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [dbo].[AspNetUserRoles] (
    [UserId] uniqueidentifier NOT NULL,
    [RoleId] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
    CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [dbo].[AspNetRoles] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [dbo].[AspNetUserTokens] (
    [UserId] uniqueidentifier NOT NULL,
    [LoginProvider] nvarchar(129) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Name] nvarchar(129) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Value] nvarchar(max) COLLATE Latin1_General_100_BIN2 NULL,
    CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
    CONSTRAINT [CK_AspNetUserTokens_EncodedKeys] CHECK (RIGHT([LoginProvider], 1) = NCHAR(1) AND RIGHT([Name], 1) = NCHAR(1)),
    CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [dbo].[RefreshSessions] (
    [Id] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [TokenHash] nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [ExpiresAt] datetimeoffset NOT NULL,
    [RevokedAt] datetimeoffset NULL,
    [TokenHashByteLength] AS DATALENGTH([TokenHash]) PERSISTED,
    CONSTRAINT [PK_RefreshSessions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_RefreshSessions_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [dbo].[BillingCycles] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [Name] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [StartDate] date NOT NULL,
    [EndDate] date NOT NULL,
    [DueDate] date NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [CreatedBy] uniqueidentifier NOT NULL,
    [NameByteLength] AS DATALENGTH([Name]) PERSISTED,
    CONSTRAINT [PK_BillingCycles] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_BillingCycles_Id_SocietyId] UNIQUE ([Id], [SocietyId]),
    CONSTRAINT [CK_BillingCycle_Dates] CHECK ("EndDate" >= "StartDate" AND "DueDate" >= "EndDate"),
    CONSTRAINT [FK_BillingCycles_AspNetUsers_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_BillingCycles_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[Buildings] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [Name] nvarchar(200) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [NameByteLength] AS DATALENGTH([Name]) PERSISTED,
    CONSTRAINT [PK_Buildings] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_Buildings_Id_SocietyId] UNIQUE ([Id], [SocietyId]),
    CONSTRAINT [FK_Buildings_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[DirectoryVisibilities] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [Subject] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [PermittedField] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [AudienceRole] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [AudienceRoleByteLength] AS DATALENGTH([AudienceRole]) PERSISTED,
    [PermittedFieldByteLength] AS DATALENGTH([PermittedField]) PERSISTED,
    [SubjectByteLength] AS DATALENGTH([Subject]) PERSISTED,
    CONSTRAINT [PK_DirectoryVisibilities] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_DirectoryVisibilities_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[Documents] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [OwnerType] nvarchar(50) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [OwnerId] uniqueidentifier NOT NULL,
    [FileName] nvarchar(255) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [MediaType] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Size] bigint NOT NULL,
    [StorageName] nvarchar(255) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [UploadedBy] uniqueidentifier NOT NULL,
    [UploadedAt] datetimeoffset NOT NULL,
    [StorageNameByteLength] AS DATALENGTH([StorageName]) PERSISTED,
    CONSTRAINT [PK_Documents] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Documents_AspNetUsers_UploadedBy] FOREIGN KEY ([UploadedBy]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Documents_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[FinancialSubmissions] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [ActorId] uniqueidentifier NOT NULL,
    [Operation] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [SubmissionIdentifier] nvarchar(200) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [RequestFingerprint] nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [OutcomeStatusCode] int NULL,
    [OutcomeBody] nvarchar(max) COLLATE Latin1_General_100_BIN2 NULL,
    [OperationByteLength] AS DATALENGTH([Operation]) PERSISTED,
    [SubmissionIdentifierByteLength] AS DATALENGTH([SubmissionIdentifier]) PERSISTED,
    CONSTRAINT [PK_FinancialSubmissions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FinancialSubmissions_AspNetUsers_ActorId] FOREIGN KEY ([ActorId]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FinancialSubmissions_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[PenaltyPolicies] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [MonthlyAmount] decimal(18,2) NOT NULL,
    [TaxRate] decimal(7,4) NOT NULL,
    [EffectiveFrom] date NOT NULL,
    [EffectiveUntil] date NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [CreatedBy] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_PenaltyPolicies] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_PenaltyPolicies_Id_SocietyId] UNIQUE ([Id], [SocietyId]),
    CONSTRAINT [CK_PenaltyPolicy_Dates] CHECK ("EffectiveUntil" IS NULL OR "EffectiveUntil" >= "EffectiveFrom"),
    CONSTRAINT [CK_PenaltyPolicy_MonthlyAmount] CHECK ("MonthlyAmount" >= 0),
    CONSTRAINT [CK_PenaltyPolicy_TaxRate] CHECK ("TaxRate" >= 0 AND "TaxRate" <= 100),
    CONSTRAINT [FK_PenaltyPolicies_AspNetUsers_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PenaltyPolicies_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[Residents] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NULL,
    [FullName] nvarchar(200) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Email] nvarchar(256) COLLATE Latin1_General_100_BIN2 NULL,
    [Phone] nvarchar(30) COLLATE Latin1_General_100_BIN2 NULL,
    [EmergencyContact] nvarchar(300) COLLATE Latin1_General_100_BIN2 NULL,
    [Status] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL DEFAULT N''Active'',
    CONSTRAINT [PK_Residents] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_Residents_Id_SocietyId] UNIQUE ([Id], [SocietyId]),
    CONSTRAINT [CK_Resident_Status] CHECK ("Status" IN (''Active'', ''Inactive'') AND DATALENGTH("Status") = DATALENGTH(RTRIM("Status"))),
    CONSTRAINT [FK_Residents_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Residents_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[RolePermissions] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [Role] nvarchar(50) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Resource] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Action] nvarchar(50) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [ActionByteLength] AS DATALENGTH([Action]) PERSISTED,
    [ResourceByteLength] AS DATALENGTH([Resource]) PERSISTED,
    CONSTRAINT [PK_RolePermissions] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_RolePermission_Role] CHECK ("Role" IN (''SocietyAdministrator'', ''Treasurer'', ''CommitteeMember'', ''FlatOwner'', ''Tenant'', ''MaintenanceStaff'') AND DATALENGTH("Role") = DATALENGTH(RTRIM("Role"))),
    CONSTRAINT [FK_RolePermissions_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[SocietyMemberships] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [UserId] uniqueidentifier NOT NULL,
    [Status] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    CONSTRAINT [PK_SocietyMemberships] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_SocietyMembership_Status] CHECK ("Status" IN (''Active'', ''Suspended'', ''Ended'') AND DATALENGTH("Status") = DATALENGTH(RTRIM("Status"))),
    CONSTRAINT [FK_SocietyMemberships_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SocietyMemberships_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[Wings] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [BuildingId] uniqueidentifier NOT NULL,
    [Name] nvarchar(200) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [NameByteLength] AS DATALENGTH([Name]) PERSISTED,
    CONSTRAINT [PK_Wings] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_Wings_Id_SocietyId] UNIQUE ([Id], [SocietyId]),
    CONSTRAINT [FK_Wings_Buildings_BuildingId_SocietyId] FOREIGN KEY ([BuildingId], [SocietyId]) REFERENCES [dbo].[Buildings] ([Id], [SocietyId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Wings_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[FamilyMembers] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [ResidentId] uniqueidentifier NOT NULL,
    [Name] nvarchar(200) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Relationship] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    CONSTRAINT [PK_FamilyMembers] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_FamilyMembers_Residents_ResidentId_SocietyId] FOREIGN KEY ([ResidentId], [SocietyId]) REFERENCES [dbo].[Residents] ([Id], [SocietyId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FamilyMembers_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[SocietyRoleAssignments] (
    [Id] uniqueidentifier NOT NULL,
    [MembershipId] uniqueidentifier NOT NULL,
    [Role] nvarchar(50) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [EffectiveFrom] date NOT NULL,
    [EffectiveUntil] date NULL,
    CONSTRAINT [PK_SocietyRoleAssignments] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_SocietyRoleAssignment_EffectiveDates] CHECK ("EffectiveUntil" IS NULL OR "EffectiveUntil" >= "EffectiveFrom"),
    CONSTRAINT [CK_SocietyRoleAssignment_Role] CHECK ("Role" IN (''SocietyAdministrator'', ''Treasurer'', ''CommitteeMember'', ''FlatOwner'', ''Tenant'', ''MaintenanceStaff'') AND DATALENGTH("Role") = DATALENGTH(RTRIM("Role"))),
    CONSTRAINT [FK_SocietyRoleAssignments_SocietyMemberships_MembershipId] FOREIGN KEY ([MembershipId]) REFERENCES [dbo].[SocietyMemberships] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[Floors] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [WingId] uniqueidentifier NOT NULL,
    [Name] nvarchar(200) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [NameByteLength] AS DATALENGTH([Name]) PERSISTED,
    CONSTRAINT [PK_Floors] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_Floors_Id_SocietyId] UNIQUE ([Id], [SocietyId]),
    CONSTRAINT [FK_Floors_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Floors_Wings_WingId_SocietyId] FOREIGN KEY ([WingId], [SocietyId]) REFERENCES [dbo].[Wings] ([Id], [SocietyId]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[Flats] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [FloorId] uniqueidentifier NOT NULL,
    [Identifier] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Type] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Area] decimal(18,2) NOT NULL,
    [ParkingCount] int NOT NULL,
    [UsesSharedParking] bit NOT NULL,
    [OccupancyStatus] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [IdentifierByteLength] AS DATALENGTH([Identifier]) PERSISTED,
    CONSTRAINT [PK_Flats] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_Flats_Id_SocietyId] UNIQUE ([Id], [SocietyId]),
    CONSTRAINT [CK_Flat_Area] CHECK ("Area" > 0),
    CONSTRAINT [CK_Flat_OccupancyStatus] CHECK ("OccupancyStatus" IN (''Vacant'', ''OwnerOccupied'', ''TenantOccupied'') AND DATALENGTH("OccupancyStatus") = DATALENGTH(RTRIM("OccupancyStatus"))),
    CONSTRAINT [CK_Flat_ParkingCount] CHECK ("ParkingCount" >= 0),
    CONSTRAINT [CK_Flat_SharedParkingAllocation] CHECK (("UsesSharedParking" = 1 AND "ParkingCount" > 0) OR ("UsesSharedParking" = 0 AND "ParkingCount" = 0)),
    CONSTRAINT [FK_Flats_Floors_FloorId_SocietyId] FOREIGN KEY ([FloorId], [SocietyId]) REFERENCES [dbo].[Floors] ([Id], [SocietyId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Flats_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[AdvanceBalances] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [FlatId] uniqueidentifier NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [UpdatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_AdvanceBalances] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_AdvanceBalances_SocietyId_FlatId] UNIQUE ([SocietyId], [FlatId]),
    CONSTRAINT [CK_AdvanceBalance_Amount] CHECK ("Amount" >= 0),
    CONSTRAINT [FK_AdvanceBalances_Flats_FlatId_SocietyId] FOREIGN KEY ([FlatId], [SocietyId]) REFERENCES [dbo].[Flats] ([Id], [SocietyId]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[ChargeRules] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [FlatId] uniqueidentifier NULL,
    [Name] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Category] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Basis] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Rate] decimal(18,4) NOT NULL,
    [TaxRate] decimal(7,4) NOT NULL,
    [InvoiceGroup] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Applicability] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [QuantitySource] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [EffectiveFrom] date NOT NULL,
    [EffectiveUntil] date NULL,
    [Version] int NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [CreatedBy] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_ChargeRules] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_ChargeRules_Id_SocietyId] UNIQUE ([Id], [SocietyId]),
    CONSTRAINT [CK_ChargeRule_EffectiveDates] CHECK ("EffectiveUntil" IS NULL OR "EffectiveUntil" >= "EffectiveFrom"),
    CONSTRAINT [CK_ChargeRule_Rate] CHECK ("Rate" >= 0),
    CONSTRAINT [CK_ChargeRule_TaxRate] CHECK ("TaxRate" >= 0 AND "TaxRate" <= 100),
    CONSTRAINT [CK_ChargeRule_Version] CHECK ("Version" > 0),
    CONSTRAINT [FK_ChargeRules_AspNetUsers_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ChargeRules_Flats_FlatId_SocietyId] FOREIGN KEY ([FlatId], [SocietyId]) REFERENCES [dbo].[Flats] ([Id], [SocietyId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ChargeRules_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[Invoices] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [FlatId] uniqueidentifier NOT NULL,
    [CycleId] uniqueidentifier NOT NULL,
    [InvoiceGroup] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [IssueDate] date NOT NULL,
    [DueDate] date NOT NULL,
    [Status] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Subtotal] decimal(18,2) NOT NULL,
    [TaxTotal] decimal(18,2) NOT NULL,
    [Total] decimal(18,2) NOT NULL,
    [Currency] nvarchar(3) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [CreatedBy] uniqueidentifier NOT NULL,
    [InvoiceGroupByteLength] AS DATALENGTH([InvoiceGroup]) PERSISTED,
    CONSTRAINT [PK_Invoices] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_Invoices_Id_SocietyId] UNIQUE ([Id], [SocietyId]),
    CONSTRAINT [CK_Invoice_Amounts] CHECK ("Subtotal" >= 0 AND "TaxTotal" >= 0 AND "Total" >= 0),
    CONSTRAINT [FK_Invoices_AspNetUsers_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Invoices_BillingCycles_CycleId_SocietyId] FOREIGN KEY ([CycleId], [SocietyId]) REFERENCES [dbo].[BillingCycles] ([Id], [SocietyId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Invoices_Flats_FlatId_SocietyId] FOREIGN KEY ([FlatId], [SocietyId]) REFERENCES [dbo].[Flats] ([Id], [SocietyId]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[Occupancies] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [FlatId] uniqueidentifier NOT NULL,
    [ResidentId] uniqueidentifier NOT NULL,
    [OccupantType] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [MoveInDate] date NOT NULL,
    [MoveOutDate] date NULL,
    CONSTRAINT [PK_Occupancies] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Occupancy_MoveDates] CHECK ("MoveOutDate" IS NULL OR "MoveOutDate" >= "MoveInDate"),
    CONSTRAINT [FK_Occupancies_Flats_FlatId_SocietyId] FOREIGN KEY ([FlatId], [SocietyId]) REFERENCES [dbo].[Flats] ([Id], [SocietyId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Occupancies_Residents_ResidentId_SocietyId] FOREIGN KEY ([ResidentId], [SocietyId]) REFERENCES [dbo].[Residents] ([Id], [SocietyId]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[Ownerships] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [FlatId] uniqueidentifier NOT NULL,
    [ResidentId] uniqueidentifier NOT NULL,
    [EffectiveFrom] date NOT NULL,
    [EffectiveUntil] date NULL,
    CONSTRAINT [PK_Ownerships] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Ownership_EffectiveDates] CHECK ("EffectiveUntil" IS NULL OR "EffectiveUntil" >= "EffectiveFrom"),
    CONSTRAINT [FK_Ownerships_Flats_FlatId_SocietyId] FOREIGN KEY ([FlatId], [SocietyId]) REFERENCES [dbo].[Flats] ([Id], [SocietyId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Ownerships_Residents_ResidentId_SocietyId] FOREIGN KEY ([ResidentId], [SocietyId]) REFERENCES [dbo].[Residents] ([Id], [SocietyId]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[Payments] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [FlatId] uniqueidentifier NOT NULL,
    [PaymentDate] date NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [Currency] nvarchar(3) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Mode] nvarchar(50) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [PayerReference] nvarchar(200) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [ExternalReference] nvarchar(200) COLLATE Latin1_General_100_BIN2 NULL,
    [Status] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [CreatedBy] uniqueidentifier NOT NULL,
    [ReversedAt] datetimeoffset NULL,
    [ExternalReferenceByteLength] AS DATALENGTH([ExternalReference]) PERSISTED,
    CONSTRAINT [PK_Payments] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_Payments_Id_SocietyId] UNIQUE ([Id], [SocietyId]),
    CONSTRAINT [AK_Payments_Id_SocietyId_FlatId] UNIQUE ([Id], [SocietyId], [FlatId]),
    CONSTRAINT [CK_Payment_Amount] CHECK ("Amount" > 0),
    CONSTRAINT [CK_Payment_Currency] CHECK ("Currency" = ''INR''),
    CONSTRAINT [CK_Payment_Status] CHECK ("Status" IN (''Recorded'', ''Reversed'') AND DATALENGTH("Status") = DATALENGTH(RTRIM("Status"))),
    CONSTRAINT [FK_Payments_AspNetUsers_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Payments_Flats_FlatId_SocietyId] FOREIGN KEY ([FlatId], [SocietyId]) REFERENCES [dbo].[Flats] ([Id], [SocietyId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Payments_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[InvoiceLines] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [InvoiceId] uniqueidentifier NOT NULL,
    [RuleId] uniqueidentifier NOT NULL,
    [Category] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [LineCategory] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL DEFAULT N''Original'',
    [RuleName] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [RuleVersion] int NOT NULL,
    [Basis] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Quantity] decimal(18,4) NOT NULL,
    [UnitRate] decimal(18,4) NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [TaxRate] decimal(7,4) NOT NULL,
    [TaxAmount] decimal(18,2) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [CategoryByteLength] AS DATALENGTH([Category]) PERSISTED,
    CONSTRAINT [PK_InvoiceLines] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_InvoiceLines_Id_SocietyId_InvoiceId] UNIQUE ([Id], [SocietyId], [InvoiceId]),
    CONSTRAINT [CK_InvoiceLine_Amounts] CHECK ("Amount" >= 0 AND "TaxAmount" >= 0 AND "Quantity" >= 0),
    CONSTRAINT [FK_InvoiceLines_ChargeRules_RuleId_SocietyId] FOREIGN KEY ([RuleId], [SocietyId]) REFERENCES [dbo].[ChargeRules] ([Id], [SocietyId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_InvoiceLines_Invoices_InvoiceId_SocietyId] FOREIGN KEY ([InvoiceId], [SocietyId]) REFERENCES [dbo].[Invoices] ([Id], [SocietyId]) ON DELETE CASCADE
);

CREATE TABLE [dbo].[InvoicePaymentRequests] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [InvoiceId] uniqueidentifier NOT NULL,
    [Reference] nvarchar(35) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [Currency] nvarchar(3) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [RecipientVpa] nvarchar(255) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [IsCurrent] bit NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [SupersededAt] datetimeoffset NULL,
    [ReferenceByteLength] AS DATALENGTH([Reference]) PERSISTED,
    CONSTRAINT [PK_InvoicePaymentRequests] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_InvoicePaymentRequests_Id_SocietyId] UNIQUE ([Id], [SocietyId]),
    CONSTRAINT [CK_InvoicePaymentRequest_Amount] CHECK ("Amount" > 0),
    CONSTRAINT [CK_InvoicePaymentRequest_Currency] CHECK ("Currency" = ''INR''),
    CONSTRAINT [CK_InvoicePaymentRequest_Superseded] CHECK ("IsCurrent" = 1 OR "SupersededAt" IS NOT NULL),
    CONSTRAINT [FK_InvoicePaymentRequests_Invoices_InvoiceId_SocietyId] FOREIGN KEY ([InvoiceId], [SocietyId]) REFERENCES [dbo].[Invoices] ([Id], [SocietyId]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[FinancialAdjustments] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [FlatId] uniqueidentifier NOT NULL,
    [OriginalPaymentId] uniqueidentifier NOT NULL,
    [ReplacementPaymentId] uniqueidentifier NULL,
    [Reason] nvarchar(1000) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [OriginalSnapshot] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [CorrectionSnapshot] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [CreatedBy] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_FinancialAdjustments] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_FinancialAdjustments_Id_SocietyId] UNIQUE ([Id], [SocietyId]),
    CONSTRAINT [CK_FinancialAdjustment_Replacement] CHECK ("ReplacementPaymentId" IS NULL OR "ReplacementPaymentId" <> "OriginalPaymentId"),
    CONSTRAINT [FK_FinancialAdjustments_AspNetUsers_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FinancialAdjustments_Payments_OriginalPaymentId] FOREIGN KEY ([OriginalPaymentId]) REFERENCES [dbo].[Payments] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FinancialAdjustments_Payments_ReplacementPaymentId] FOREIGN KEY ([ReplacementPaymentId]) REFERENCES [dbo].[Payments] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[Notifications] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [RecipientUserId] uniqueidentifier NOT NULL,
    [EventType] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [RelatedInvoiceId] uniqueidentifier NULL,
    [RelatedPaymentId] uniqueidentifier NULL,
    [Title] nvarchar(200) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Message] nvarchar(1000) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Channel] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [DeliveryState] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [ReadAt] datetimeoffset NULL,
    [EventTypeByteLength] AS DATALENGTH([EventType]) PERSISTED,
    CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_Notifications_Id_SocietyId] UNIQUE ([Id], [SocietyId]),
    CONSTRAINT [FK_Notifications_AspNetUsers_RecipientUserId] FOREIGN KEY ([RecipientUserId]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Notifications_Invoices_RelatedInvoiceId_SocietyId] FOREIGN KEY ([RelatedInvoiceId], [SocietyId]) REFERENCES [dbo].[Invoices] ([Id], [SocietyId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Notifications_Payments_RelatedPaymentId_SocietyId] FOREIGN KEY ([RelatedPaymentId], [SocietyId]) REFERENCES [dbo].[Payments] ([Id], [SocietyId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Notifications_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[PenaltySettlements] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [InvoiceId] uniqueidentifier NOT NULL,
    [PaymentId] uniqueidentifier NOT NULL,
    [SettlementDate] date NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [TaxAmount] decimal(18,2) NOT NULL,
    [Source] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [ReversedAt] datetimeoffset NULL,
    CONSTRAINT [PK_PenaltySettlements] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_PenaltySettlements_Id_SocietyId] UNIQUE ([Id], [SocietyId]),
    CONSTRAINT [CK_PenaltySettlement_Amounts] CHECK ("Amount" >= 0 AND "TaxAmount" >= 0 AND "Amount" + "TaxAmount" > 0),
    CONSTRAINT [FK_PenaltySettlements_Invoices_InvoiceId_SocietyId] FOREIGN KEY ([InvoiceId], [SocietyId]) REFERENCES [dbo].[Invoices] ([Id], [SocietyId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PenaltySettlements_Payments_PaymentId_SocietyId] FOREIGN KEY ([PaymentId], [SocietyId]) REFERENCES [dbo].[Payments] ([Id], [SocietyId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PenaltySettlements_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[PaymentAllocations] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [FlatId] uniqueidentifier NOT NULL,
    [PaymentId] uniqueidentifier NOT NULL,
    [InvoiceId] uniqueidentifier NOT NULL,
    [InvoiceLineId] uniqueidentifier NOT NULL,
    [LineAmount] decimal(18,2) NOT NULL,
    [TaxAmount] decimal(18,2) NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [Source] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_PaymentAllocations] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_PaymentAllocations_Id_SocietyId_PaymentId] UNIQUE ([Id], [SocietyId], [PaymentId]),
    CONSTRAINT [CK_PaymentAllocation_Amounts] CHECK ("Amount" > 0 AND "Amount" = "LineAmount" + "TaxAmount"),
    CONSTRAINT [CK_PaymentAllocation_LineAmount] CHECK ("LineAmount" >= 0),
    CONSTRAINT [CK_PaymentAllocation_Source] CHECK ("Source" IN (''Payment'', ''Advance'') AND DATALENGTH("Source") = DATALENGTH(RTRIM("Source"))),
    CONSTRAINT [CK_PaymentAllocation_TaxAmount] CHECK ("TaxAmount" >= 0),
    CONSTRAINT [FK_PaymentAllocations_InvoiceLines_InvoiceLineId_SocietyId_InvoiceId] FOREIGN KEY ([InvoiceLineId], [SocietyId], [InvoiceId]) REFERENCES [dbo].[InvoiceLines] ([Id], [SocietyId], [InvoiceId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PaymentAllocations_Invoices_InvoiceId_SocietyId] FOREIGN KEY ([InvoiceId], [SocietyId]) REFERENCES [dbo].[Invoices] ([Id], [SocietyId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PaymentAllocations_Payments_PaymentId_SocietyId_FlatId] FOREIGN KEY ([PaymentId], [SocietyId], [FlatId]) REFERENCES [dbo].[Payments] ([Id], [SocietyId], [FlatId]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[NotificationDeliveryFailures] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [NotificationId] uniqueidentifier NOT NULL,
    [RecipientUserId] uniqueidentifier NOT NULL,
    [EventType] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Reason] nvarchar(500) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [OccurredAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_NotificationDeliveryFailures] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_NotificationDeliveryFailures_AspNetUsers_RecipientUserId] FOREIGN KEY ([RecipientUserId]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_NotificationDeliveryFailures_Notifications_NotificationId_SocietyId] FOREIGN KEY ([NotificationId], [SocietyId]) REFERENCES [dbo].[Notifications] ([Id], [SocietyId]) ON DELETE CASCADE,
    CONSTRAINT [FK_NotificationDeliveryFailures_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[AdvanceMovements] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [FlatId] uniqueidentifier NOT NULL,
    [SourcePaymentId] uniqueidentifier NOT NULL,
    [InvoiceId] uniqueidentifier NULL,
    [PaymentAllocationId] uniqueidentifier NULL,
    [Kind] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [RunningBalance] decimal(18,2) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    [CreatedBy] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_AdvanceMovements] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_AdvanceMovement_Amount] CHECK ("Amount" <> 0),
    CONSTRAINT [CK_AdvanceMovement_Kind] CHECK ("Kind" IN (''Credit'', ''Consumption'', ''Reversal'') AND DATALENGTH("Kind") = DATALENGTH(RTRIM("Kind"))),
    CONSTRAINT [CK_AdvanceMovement_RunningBalance] CHECK ("RunningBalance" >= 0),
    CONSTRAINT [FK_AdvanceMovements_AspNetUsers_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_AdvanceMovements_PaymentAllocations_PaymentAllocationId_SocietyId_SourcePaymentId] FOREIGN KEY ([PaymentAllocationId], [SocietyId], [SourcePaymentId]) REFERENCES [dbo].[PaymentAllocations] ([Id], [SocietyId], [PaymentId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_AdvanceMovements_Payments_SourcePaymentId_SocietyId_FlatId] FOREIGN KEY ([SourcePaymentId], [SocietyId], [FlatId]) REFERENCES [dbo].[Payments] ([Id], [SocietyId], [FlatId]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[FinancialAdjustmentAllocations] (
    [Id] uniqueidentifier NOT NULL,
    [SocietyId] uniqueidentifier NOT NULL,
    [FinancialAdjustmentId] uniqueidentifier NOT NULL,
    [OriginalAllocationId] uniqueidentifier NOT NULL,
    [InvoiceId] uniqueidentifier NOT NULL,
    [InvoiceLineId] uniqueidentifier NOT NULL,
    [LineAmount] decimal(18,2) NOT NULL,
    [TaxAmount] decimal(18,2) NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [CreatedAt] datetimeoffset NOT NULL,
    CONSTRAINT [PK_FinancialAdjustmentAllocations] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_FinancialAdjustmentAllocation_Amounts] CHECK ("Amount" < 0 AND "Amount" = "LineAmount" + "TaxAmount" AND "LineAmount" <= 0 AND "TaxAmount" <= 0),
    CONSTRAINT [CK_FinancialAdjustmentAllocation_Reversal] CHECK ("LineAmount" < 0 OR "TaxAmount" < 0),
    CONSTRAINT [FK_FinancialAdjustmentAllocations_FinancialAdjustments_FinancialAdjustmentId_SocietyId] FOREIGN KEY ([FinancialAdjustmentId], [SocietyId]) REFERENCES [dbo].[FinancialAdjustments] ([Id], [SocietyId]) ON DELETE CASCADE,
    CONSTRAINT [FK_FinancialAdjustmentAllocations_InvoiceLines_InvoiceLineId_SocietyId_InvoiceId] FOREIGN KEY ([InvoiceLineId], [SocietyId], [InvoiceId]) REFERENCES [dbo].[InvoiceLines] ([Id], [SocietyId], [InvoiceId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FinancialAdjustmentAllocations_Invoices_InvoiceId_SocietyId] FOREIGN KEY ([InvoiceId], [SocietyId]) REFERENCES [dbo].[Invoices] ([Id], [SocietyId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_FinancialAdjustmentAllocations_PaymentAllocations_OriginalAllocationId] FOREIGN KEY ([OriginalAllocationId]) REFERENCES [dbo].[PaymentAllocations] ([Id]) ON DELETE NO ACTION
);

CREATE INDEX [IX_AdvanceBalances_FlatId_SocietyId] ON [dbo].[AdvanceBalances] ([FlatId], [SocietyId]);

CREATE INDEX [IX_AdvanceMovements_CreatedBy] ON [dbo].[AdvanceMovements] ([CreatedBy]);

CREATE INDEX [IX_AdvanceMovements_PaymentAllocationId_SocietyId_SourcePaymentId] ON [dbo].[AdvanceMovements] ([PaymentAllocationId], [SocietyId], [SourcePaymentId]);

CREATE INDEX [IX_AdvanceMovements_SocietyId_FlatId_SourcePaymentId_CreatedAt] ON [dbo].[AdvanceMovements] ([SocietyId], [FlatId], [SourcePaymentId], [CreatedAt]);

CREATE INDEX [IX_AdvanceMovements_SourcePaymentId_SocietyId_FlatId] ON [dbo].[AdvanceMovements] ([SourcePaymentId], [SocietyId], [FlatId]);

CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [dbo].[AspNetRoleClaims] ([RoleId]);

CREATE UNIQUE INDEX [RoleNameIndex] ON [dbo].[AspNetRoles] ([NormalizedName], [NormalizedNameByteLength]) WHERE [NormalizedName] IS NOT NULL;

CREATE INDEX [IX_AspNetUserClaims_UserId] ON [dbo].[AspNetUserClaims] ([UserId]);

CREATE INDEX [IX_AspNetUserLogins_UserId] ON [dbo].[AspNetUserLogins] ([UserId]);

CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [dbo].[AspNetUserRoles] ([RoleId]);

CREATE INDEX [EmailIndex] ON [dbo].[AspNetUsers] ([NormalizedEmail]);

CREATE UNIQUE INDEX [UserNameIndex] ON [dbo].[AspNetUsers] ([NormalizedUserName], [NormalizedUserNameByteLength]) WHERE [NormalizedUserName] IS NOT NULL;

CREATE INDEX [IX_AuditEvents_SocietyId_OccurredAt] ON [dbo].[AuditEvents] ([SocietyId], [OccurredAt]);

CREATE INDEX [IX_BillingCycles_CreatedBy] ON [dbo].[BillingCycles] ([CreatedBy]);

CREATE UNIQUE INDEX [IX_BillingCycles_SocietyId_Name_NameByteLength] ON [dbo].[BillingCycles] ([SocietyId], [Name], [NameByteLength]);

CREATE UNIQUE INDEX [IX_BillingCycles_SocietyId_StartDate_EndDate] ON [dbo].[BillingCycles] ([SocietyId], [StartDate], [EndDate]);

CREATE UNIQUE INDEX [IX_Buildings_SocietyId_Name_NameByteLength] ON [dbo].[Buildings] ([SocietyId], [Name], [NameByteLength]);

CREATE INDEX [IX_ChargeRules_CreatedBy] ON [dbo].[ChargeRules] ([CreatedBy]);

CREATE INDEX [IX_ChargeRules_FlatId_SocietyId] ON [dbo].[ChargeRules] ([FlatId], [SocietyId]);

CREATE INDEX [IX_ChargeRules_SocietyId_Category_FlatId_EffectiveFrom] ON [dbo].[ChargeRules] ([SocietyId], [Category], [FlatId], [EffectiveFrom]);

CREATE UNIQUE INDEX [IX_DirectoryVisibilities_SocietyId_Subject_PermittedField_AudienceRole_SubjectByteLength_PermittedFieldByteLength_AudienceRoleB~] ON [dbo].[DirectoryVisibilities] ([SocietyId], [Subject], [PermittedField], [AudienceRole], [SubjectByteLength], [PermittedFieldByteLength], [AudienceRoleByteLength]);

CREATE INDEX [IX_Documents_SocietyId] ON [dbo].[Documents] ([SocietyId]);

CREATE UNIQUE INDEX [IX_Documents_StorageName_StorageNameByteLength] ON [dbo].[Documents] ([StorageName], [StorageNameByteLength]);

CREATE INDEX [IX_Documents_UploadedBy] ON [dbo].[Documents] ([UploadedBy]);

CREATE INDEX [IX_FamilyMembers_ResidentId_Name_Relationship] ON [dbo].[FamilyMembers] ([ResidentId], [Name], [Relationship]);

CREATE INDEX [IX_FamilyMembers_ResidentId_SocietyId] ON [dbo].[FamilyMembers] ([ResidentId], [SocietyId]);

CREATE INDEX [IX_FamilyMembers_SocietyId] ON [dbo].[FamilyMembers] ([SocietyId]);

CREATE INDEX [IX_FinancialAdjustmentAllocations_FinancialAdjustmentId_SocietyId] ON [dbo].[FinancialAdjustmentAllocations] ([FinancialAdjustmentId], [SocietyId]);

CREATE INDEX [IX_FinancialAdjustmentAllocations_InvoiceId_SocietyId] ON [dbo].[FinancialAdjustmentAllocations] ([InvoiceId], [SocietyId]);

CREATE INDEX [IX_FinancialAdjustmentAllocations_InvoiceLineId_SocietyId_InvoiceId] ON [dbo].[FinancialAdjustmentAllocations] ([InvoiceLineId], [SocietyId], [InvoiceId]);

CREATE INDEX [IX_FinancialAdjustmentAllocations_OriginalAllocationId] ON [dbo].[FinancialAdjustmentAllocations] ([OriginalAllocationId]);

CREATE UNIQUE INDEX [IX_FinancialAdjustmentAllocations_SocietyId_FinancialAdjustmentId_OriginalAllocationId] ON [dbo].[FinancialAdjustmentAllocations] ([SocietyId], [FinancialAdjustmentId], [OriginalAllocationId]);

CREATE INDEX [IX_FinancialAdjustments_CreatedBy] ON [dbo].[FinancialAdjustments] ([CreatedBy]);

CREATE INDEX [IX_FinancialAdjustments_OriginalPaymentId] ON [dbo].[FinancialAdjustments] ([OriginalPaymentId]);

CREATE INDEX [IX_FinancialAdjustments_ReplacementPaymentId] ON [dbo].[FinancialAdjustments] ([ReplacementPaymentId]);

CREATE UNIQUE INDEX [IX_FinancialAdjustments_SocietyId_OriginalPaymentId] ON [dbo].[FinancialAdjustments] ([SocietyId], [OriginalPaymentId]);

CREATE UNIQUE INDEX [IX_FinancialAdjustments_SocietyId_ReplacementPaymentId] ON [dbo].[FinancialAdjustments] ([SocietyId], [ReplacementPaymentId]) WHERE "ReplacementPaymentId" IS NOT NULL;

CREATE INDEX [IX_FinancialSubmissions_ActorId] ON [dbo].[FinancialSubmissions] ([ActorId]);

CREATE UNIQUE INDEX [IX_FinancialSubmissions_SocietyId_ActorId_Operation_SubmissionIdentifier_OperationByteLength_SubmissionIdentifierByteLength] ON [dbo].[FinancialSubmissions] ([SocietyId], [ActorId], [Operation], [SubmissionIdentifier], [OperationByteLength], [SubmissionIdentifierByteLength]);

CREATE UNIQUE INDEX [IX_Flats_FloorId_Identifier_IdentifierByteLength] ON [dbo].[Flats] ([FloorId], [Identifier], [IdentifierByteLength]);

CREATE INDEX [IX_Flats_FloorId_SocietyId] ON [dbo].[Flats] ([FloorId], [SocietyId]);

CREATE INDEX [IX_Flats_SocietyId] ON [dbo].[Flats] ([SocietyId]);

CREATE INDEX [IX_Floors_SocietyId] ON [dbo].[Floors] ([SocietyId]);

CREATE UNIQUE INDEX [IX_Floors_WingId_Name_NameByteLength] ON [dbo].[Floors] ([WingId], [Name], [NameByteLength]);

CREATE INDEX [IX_Floors_WingId_SocietyId] ON [dbo].[Floors] ([WingId], [SocietyId]);

CREATE UNIQUE INDEX [IX_InvoiceLines_InvoiceId_Category_RuleId_CategoryByteLength] ON [dbo].[InvoiceLines] ([InvoiceId], [Category], [RuleId], [CategoryByteLength]);

CREATE INDEX [IX_InvoiceLines_InvoiceId_SocietyId] ON [dbo].[InvoiceLines] ([InvoiceId], [SocietyId]);

CREATE INDEX [IX_InvoiceLines_RuleId_SocietyId] ON [dbo].[InvoiceLines] ([RuleId], [SocietyId]);

CREATE INDEX [IX_InvoicePaymentRequests_InvoiceId_SocietyId] ON [dbo].[InvoicePaymentRequests] ([InvoiceId], [SocietyId]);

CREATE UNIQUE INDEX [IX_InvoicePaymentRequests_SocietyId_InvoiceId] ON [dbo].[InvoicePaymentRequests] ([SocietyId], [InvoiceId]) WHERE "IsCurrent" = 1;

CREATE UNIQUE INDEX [IX_InvoicePaymentRequests_SocietyId_Reference_ReferenceByteLength] ON [dbo].[InvoicePaymentRequests] ([SocietyId], [Reference], [ReferenceByteLength]);

CREATE INDEX [IX_Invoices_CreatedBy] ON [dbo].[Invoices] ([CreatedBy]);

CREATE INDEX [IX_Invoices_CycleId_SocietyId] ON [dbo].[Invoices] ([CycleId], [SocietyId]);

CREATE INDEX [IX_Invoices_FlatId_SocietyId] ON [dbo].[Invoices] ([FlatId], [SocietyId]);

CREATE UNIQUE INDEX [IX_Invoices_SocietyId_FlatId_CycleId_InvoiceGroup_InvoiceGroupByteLength] ON [dbo].[Invoices] ([SocietyId], [FlatId], [CycleId], [InvoiceGroup], [InvoiceGroupByteLength]);

CREATE INDEX [IX_Invoices_SocietyId_IssueDate] ON [dbo].[Invoices] ([SocietyId], [IssueDate]);

CREATE INDEX [IX_NotificationDeliveryFailures_NotificationId_SocietyId] ON [dbo].[NotificationDeliveryFailures] ([NotificationId], [SocietyId]);

CREATE INDEX [IX_NotificationDeliveryFailures_RecipientUserId] ON [dbo].[NotificationDeliveryFailures] ([RecipientUserId]);

CREATE INDEX [IX_NotificationDeliveryFailures_SocietyId_OccurredAt_Id] ON [dbo].[NotificationDeliveryFailures] ([SocietyId], [OccurredAt], [Id]);

CREATE UNIQUE INDEX [IX_Notifications_RecipientUserId_EventType_RelatedInvoiceId_EventTypeByteLength] ON [dbo].[Notifications] ([RecipientUserId], [EventType], [RelatedInvoiceId], [EventTypeByteLength]) WHERE [RelatedInvoiceId] IS NOT NULL;

CREATE UNIQUE INDEX [IX_Notifications_RecipientUserId_EventType_RelatedPaymentId_EventTypeByteLength] ON [dbo].[Notifications] ([RecipientUserId], [EventType], [RelatedPaymentId], [EventTypeByteLength]) WHERE [RelatedPaymentId] IS NOT NULL;

CREATE INDEX [IX_Notifications_RelatedInvoiceId_SocietyId] ON [dbo].[Notifications] ([RelatedInvoiceId], [SocietyId]);

CREATE INDEX [IX_Notifications_RelatedPaymentId_SocietyId] ON [dbo].[Notifications] ([RelatedPaymentId], [SocietyId]);

CREATE INDEX [IX_Notifications_SocietyId_RecipientUserId_CreatedAt] ON [dbo].[Notifications] ([SocietyId], [RecipientUserId], [CreatedAt]);

CREATE INDEX [IX_Occupancies_FlatId_SocietyId] ON [dbo].[Occupancies] ([FlatId], [SocietyId]);

CREATE INDEX [IX_Occupancies_ResidentId_SocietyId] ON [dbo].[Occupancies] ([ResidentId], [SocietyId]);

CREATE UNIQUE INDEX [IX_Occupancies_SocietyId_FlatId_ResidentId_MoveInDate] ON [dbo].[Occupancies] ([SocietyId], [FlatId], [ResidentId], [MoveInDate]);

CREATE INDEX [IX_Ownerships_FlatId_SocietyId] ON [dbo].[Ownerships] ([FlatId], [SocietyId]);

CREATE INDEX [IX_Ownerships_ResidentId_SocietyId] ON [dbo].[Ownerships] ([ResidentId], [SocietyId]);

CREATE UNIQUE INDEX [IX_Ownerships_SocietyId_FlatId_ResidentId_EffectiveFrom] ON [dbo].[Ownerships] ([SocietyId], [FlatId], [ResidentId], [EffectiveFrom]);

CREATE INDEX [IX_PaymentAllocations_InvoiceId_SocietyId] ON [dbo].[PaymentAllocations] ([InvoiceId], [SocietyId]);

CREATE INDEX [IX_PaymentAllocations_InvoiceLineId_SocietyId_InvoiceId] ON [dbo].[PaymentAllocations] ([InvoiceLineId], [SocietyId], [InvoiceId]);

CREATE INDEX [IX_PaymentAllocations_PaymentId_SocietyId_FlatId] ON [dbo].[PaymentAllocations] ([PaymentId], [SocietyId], [FlatId]);

CREATE INDEX [IX_PaymentAllocations_SocietyId_InvoiceLineId_PaymentId] ON [dbo].[PaymentAllocations] ([SocietyId], [InvoiceLineId], [PaymentId]);

CREATE INDEX [IX_Payments_CreatedBy] ON [dbo].[Payments] ([CreatedBy]);

CREATE INDEX [IX_Payments_FlatId_SocietyId] ON [dbo].[Payments] ([FlatId], [SocietyId]);

CREATE UNIQUE INDEX [IX_Payments_SocietyId_ExternalReference_ExternalReferenceByteLength] ON [dbo].[Payments] ([SocietyId], [ExternalReference], [ExternalReferenceByteLength]) WHERE "ExternalReference" IS NOT NULL;

CREATE INDEX [IX_Payments_SocietyId_FlatId_PaymentDate_Id] ON [dbo].[Payments] ([SocietyId], [FlatId], [PaymentDate], [Id]);

CREATE INDEX [IX_PenaltyPolicies_CreatedBy] ON [dbo].[PenaltyPolicies] ([CreatedBy]);

CREATE UNIQUE INDEX [IX_PenaltyPolicies_SocietyId_EffectiveFrom] ON [dbo].[PenaltyPolicies] ([SocietyId], [EffectiveFrom]);

CREATE INDEX [IX_PenaltySettlements_InvoiceId_SocietyId] ON [dbo].[PenaltySettlements] ([InvoiceId], [SocietyId]);

CREATE INDEX [IX_PenaltySettlements_PaymentId_SocietyId] ON [dbo].[PenaltySettlements] ([PaymentId], [SocietyId]);

CREATE INDEX [IX_PenaltySettlements_SocietyId_InvoiceId_ReversedAt] ON [dbo].[PenaltySettlements] ([SocietyId], [InvoiceId], [ReversedAt]);

CREATE INDEX [IX_PenaltySettlements_SocietyId_PaymentId_InvoiceId] ON [dbo].[PenaltySettlements] ([SocietyId], [PaymentId], [InvoiceId]);

CREATE UNIQUE INDEX [IX_RefreshSessions_TokenHash_TokenHashByteLength] ON [dbo].[RefreshSessions] ([TokenHash], [TokenHashByteLength]);

CREATE INDEX [IX_RefreshSessions_UserId] ON [dbo].[RefreshSessions] ([UserId]);

CREATE INDEX [IX_Residents_SocietyId_UserId] ON [dbo].[Residents] ([SocietyId], [UserId]);

CREATE INDEX [IX_Residents_UserId] ON [dbo].[Residents] ([UserId]);

CREATE UNIQUE INDEX [IX_RolePermissions_SocietyId_Role_Resource_Action_ResourceByteLength_ActionByteLength] ON [dbo].[RolePermissions] ([SocietyId], [Role], [Resource], [Action], [ResourceByteLength], [ActionByteLength]);

CREATE UNIQUE INDEX [IX_SocietyMemberships_SocietyId_UserId] ON [dbo].[SocietyMemberships] ([SocietyId], [UserId]);

CREATE INDEX [IX_SocietyMemberships_UserId] ON [dbo].[SocietyMemberships] ([UserId]);

CREATE UNIQUE INDEX [IX_SocietyRoleAssignments_MembershipId_Role_EffectiveFrom] ON [dbo].[SocietyRoleAssignments] ([MembershipId], [Role], [EffectiveFrom]);

CREATE UNIQUE INDEX [IX_Wings_BuildingId_Name_NameByteLength] ON [dbo].[Wings] ([BuildingId], [Name], [NameByteLength]);

CREATE INDEX [IX_Wings_BuildingId_SocietyId] ON [dbo].[Wings] ([BuildingId], [SocietyId]);

CREATE INDEX [IX_Wings_SocietyId] ON [dbo].[Wings] ([SocietyId]);

INSERT INTO [dbo].[__HestiaHubMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N''20261224161437_SqlServerBaseline'', N''10.0.16'');';

    DECLARE mark_tables CURSOR LOCAL FAST_FORWARD FOR SELECT [Name] FROM @Tables;
    OPEN mark_tables;
    FETCH NEXT FROM mark_tables INTO @TableName;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        EXEC sys.sp_addextendedproperty @name = @OwnerProperty, @value = @OwnerValue,
            @level0type = N'SCHEMA', @level0name = N'dbo',
            @level1type = N'TABLE', @level1name = @TableName;
        FETCH NEXT FROM mark_tables INTO @TableName;
    END;
    CLOSE mark_tables;
    DEALLOCATE mark_tables;

    DECLARE mark_columns CURSOR LOCAL FAST_FORWARD FOR
        SELECT manifest.[Name], c.name FROM @Tables AS manifest
        JOIN sys.tables AS t ON t.schema_id = SCHEMA_ID(N'dbo') AND t.name = manifest.[Name]
        JOIN sys.columns AS c ON c.object_id = t.object_id;
    OPEN mark_columns;
    FETCH NEXT FROM mark_columns INTO @TableName, @ObjectName;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        EXEC sys.sp_addextendedproperty @name = @OwnerProperty, @value = @OwnerValue,
            @level0type = N'SCHEMA', @level0name = N'dbo',
            @level1type = N'TABLE', @level1name = @TableName,
            @level2type = N'COLUMN', @level2name = @ObjectName;
        FETCH NEXT FROM mark_columns INTO @TableName, @ObjectName;
    END;
    CLOSE mark_columns;
    DEALLOCATE mark_columns;

    DECLARE mark_indexes CURSOR LOCAL FAST_FORWARD FOR
        SELECT manifest.[Name], i.name FROM @Tables AS manifest
        JOIN sys.tables AS t ON t.schema_id = SCHEMA_ID(N'dbo') AND t.name = manifest.[Name]
        JOIN sys.indexes AS i ON i.object_id = t.object_id AND i.index_id > 0;
    OPEN mark_indexes;
    FETCH NEXT FROM mark_indexes INTO @TableName, @ObjectName;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        EXEC sys.sp_addextendedproperty @name = @OwnerProperty, @value = @OwnerValue,
            @level0type = N'SCHEMA', @level0name = N'dbo',
            @level1type = N'TABLE', @level1name = @TableName,
            @level2type = N'INDEX', @level2name = @ObjectName;
        FETCH NEXT FROM mark_indexes INTO @TableName, @ObjectName;
    END;
    CLOSE mark_indexes;
    DEALLOCATE mark_indexes;

    DECLARE mark_constraints CURSOR LOCAL FAST_FORWARD FOR
        SELECT manifest.[Name], child.name FROM @Tables AS manifest
        JOIN sys.tables AS t ON t.schema_id = SCHEMA_ID(N'dbo') AND t.name = manifest.[Name]
        JOIN sys.objects AS child ON child.parent_object_id = t.object_id
        WHERE child.type IN ('C', 'D', 'F', 'PK', 'UQ');
    OPEN mark_constraints;
    FETCH NEXT FROM mark_constraints INTO @TableName, @ObjectName;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        EXEC sys.sp_addextendedproperty @name = @OwnerProperty, @value = @OwnerValue,
            @level0type = N'SCHEMA', @level0name = N'dbo',
            @level1type = N'TABLE', @level1name = @TableName,
            @level2type = N'CONSTRAINT', @level2name = @ObjectName;
        FETCH NEXT FROM mark_constraints INTO @TableName, @ObjectName;
    END;
    CLOSE mark_constraints;
    DEALLOCATE mark_constraints;

    COMMIT TRANSACTION;
    PRINT N'HestiaHub SQL Server setup completed successfully.';
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
