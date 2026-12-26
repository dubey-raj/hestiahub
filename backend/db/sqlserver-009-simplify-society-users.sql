SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    ALTER TABLE [dbo].[Flats] DROP CONSTRAINT [CK_Flat_OccupancyStatus];
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    ALTER TABLE [dbo].[Wings] ADD [Prefix] nvarchar(32) COLLATE Latin1_General_100_BIN2 NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    ALTER TABLE [dbo].[Societies] ADD [Prefix] nvarchar(32) COLLATE Latin1_General_100_BIN2 NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    ALTER TABLE [dbo].[Societies] ADD [PrefixNormalized] nvarchar(32) COLLATE Latin1_General_100_BIN2 NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    ALTER TABLE [dbo].[Invoices] ADD [RecipientAssignmentId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    ALTER TABLE [dbo].[Invoices] ADD [RecipientName] nvarchar(200) COLLATE Latin1_General_100_BIN2 NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    ALTER TABLE [dbo].[Invoices] ADD [RecipientPersonProfileId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    ALTER TABLE [dbo].[Invoices] ADD [RecipientResolvedAt] datetimeoffset NOT NULL DEFAULT '0001-01-01T00:00:00.0000000+00:00';
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    ALTER TABLE [dbo].[Invoices] ADD [RecipientType] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    ALTER TABLE [dbo].[FamilyMembers] ADD [EffectiveFrom] date NOT NULL DEFAULT '0001-01-01';
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    ALTER TABLE [dbo].[FamilyMembers] ADD [EffectiveUntil] date NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    ALTER TABLE [dbo].[FamilyMembers] ADD [HouseholdAssignmentId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    ALTER TABLE [dbo].[FamilyMembers] ADD [PersonProfileId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    ALTER TABLE [dbo].[Buildings] ADD [Prefix] nvarchar(32) COLLATE Latin1_General_100_BIN2 NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE TABLE [dbo].[AccountCredentialStates] (
        [UserId] uniqueidentifier NOT NULL,
        [MustChangePassword] bit NOT NULL,
        [InitialPasswordIssuedAt] datetimeoffset NOT NULL,
        [PasswordChangedAt] datetimeoffset NULL,
        [LastResetBy] uniqueidentifier NULL,
        [LastResetAt] datetimeoffset NULL,
        CONSTRAINT [PK_AccountCredentialStates] PRIMARY KEY ([UserId]),
        CONSTRAINT [FK_AccountCredentialStates_AspNetUsers_LastResetBy] FOREIGN KEY ([LastResetBy]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AccountCredentialStates_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE TABLE [dbo].[HouseholdAssignments] (
        [Id] uniqueidentifier NOT NULL,
        [SocietyId] uniqueidentifier NOT NULL,
        [FlatId] uniqueidentifier NOT NULL,
        [PersonProfileId] uniqueidentifier NOT NULL,
        [AccountId] uniqueidentifier NOT NULL,
        [Kind] nvarchar(max) COLLATE Latin1_General_100_BIN2 NOT NULL,
        [EffectiveFrom] date NOT NULL,
        [EffectiveUntil] date NULL,
        [IsPrimary] bit NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [CreatedBy] uniqueidentifier NOT NULL,
        [EndedBy] uniqueidentifier NULL,
        [EndedAt] datetimeoffset NULL,
        [EndReason] nvarchar(max) COLLATE Latin1_General_100_BIN2 NULL,
        CONSTRAINT [PK_HouseholdAssignments] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_HouseholdAssignments_Id_SocietyId] UNIQUE ([Id], [SocietyId]),
        CONSTRAINT [CK_HouseholdAssignment_EffectiveDates] CHECK ("EffectiveUntil" IS NULL OR "EffectiveUntil" >= "EffectiveFrom"),
        CONSTRAINT [CK_HouseholdAssignment_Kind] CHECK ("Kind" IN ('Owner', 'Tenant')),
        CONSTRAINT [CK_HouseholdAssignment_Primary] CHECK ("IsPrimary" = 1),
        CONSTRAINT [FK_HouseholdAssignments_AspNetUsers_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_HouseholdAssignments_AspNetUsers_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_HouseholdAssignments_AspNetUsers_EndedBy] FOREIGN KEY ([EndedBy]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_HouseholdAssignments_Flats_FlatId_SocietyId] FOREIGN KEY ([FlatId], [SocietyId]) REFERENCES [dbo].[Flats] ([Id], [SocietyId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_HouseholdAssignments_Residents_PersonProfileId_SocietyId] FOREIGN KEY ([PersonProfileId], [SocietyId]) REFERENCES [dbo].[Residents] ([Id], [SocietyId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_HouseholdAssignments_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE TABLE [dbo].[LegacyAssignmentReconciliations] (
        [Id] uniqueidentifier NOT NULL,
        [SocietyId] uniqueidentifier NOT NULL,
        [FlatId] uniqueidentifier NOT NULL,
        [ConflictType] nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
        [LegacyRecordIds] nvarchar(2000) COLLATE Latin1_General_100_BIN2 NOT NULL,
        [DetectedAt] datetimeoffset NOT NULL,
        [ResolvedBy] uniqueidentifier NULL,
        [ResolvedAt] datetimeoffset NULL,
        [Resolution] nvarchar(1000) COLLATE Latin1_General_100_BIN2 NULL,
        CONSTRAINT [PK_LegacyAssignmentReconciliations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_LegacyAssignmentReconciliations_AspNetUsers_ResolvedBy] FOREIGN KEY ([ResolvedBy]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LegacyAssignmentReconciliations_Flats_FlatId_SocietyId] FOREIGN KEY ([FlatId], [SocietyId]) REFERENCES [dbo].[Flats] ([Id], [SocietyId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LegacyAssignmentReconciliations_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE TABLE [dbo].[TenantApprovalRequests] (
        [Id] uniqueidentifier NOT NULL,
        [SocietyId] uniqueidentifier NOT NULL,
        [FlatId] uniqueidentifier NOT NULL,
        [PersonProfileId] uniqueidentifier NOT NULL,
        [Username] nvarchar(128) COLLATE Latin1_General_100_BIN2 NOT NULL,
        [ProposedEffectiveFrom] date NOT NULL,
        [ProposedEffectiveUntil] date NULL,
        [Status] nvarchar(450) COLLATE Latin1_General_100_BIN2 NOT NULL,
        [SubmittedBy] uniqueidentifier NOT NULL,
        [SubmittedAt] datetimeoffset NOT NULL,
        [ReviewedBy] uniqueidentifier NULL,
        [ReviewedAt] datetimeoffset NULL,
        [DecisionReason] nvarchar(max) COLLATE Latin1_General_100_BIN2 NULL,
        [BatchId] uniqueidentifier NULL,
        [AssignmentId] uniqueidentifier NULL,
        CONSTRAINT [PK_TenantApprovalRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_TenantApprovalRequest_Decision] CHECK (("Status" = 'Pending' AND "ReviewedBy" IS NULL) OR ("Status" <> 'Pending' AND "ReviewedBy" IS NOT NULL)),
        CONSTRAINT [CK_TenantApprovalRequest_EffectiveDates] CHECK ("ProposedEffectiveUntil" IS NULL OR "ProposedEffectiveUntil" >= "ProposedEffectiveFrom"),
        CONSTRAINT [CK_TenantApprovalRequest_Status] CHECK ("Status" IN ('Pending', 'Approved', 'Rejected', 'Withdrawn')),
        CONSTRAINT [FK_TenantApprovalRequests_AspNetUsers_ReviewedBy] FOREIGN KEY ([ReviewedBy]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TenantApprovalRequests_AspNetUsers_SubmittedBy] FOREIGN KEY ([SubmittedBy]) REFERENCES [dbo].[AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TenantApprovalRequests_Flats_FlatId_SocietyId] FOREIGN KEY ([FlatId], [SocietyId]) REFERENCES [dbo].[Flats] ([Id], [SocietyId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TenantApprovalRequests_HouseholdAssignments_AssignmentId] FOREIGN KEY ([AssignmentId]) REFERENCES [dbo].[HouseholdAssignments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TenantApprovalRequests_Residents_PersonProfileId_SocietyId] FOREIGN KEY ([PersonProfileId], [SocietyId]) REFERENCES [dbo].[Residents] ([Id], [SocietyId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TenantApprovalRequests_Societies_SocietyId] FOREIGN KEY ([SocietyId]) REFERENCES [dbo].[Societies] ([Id]) ON DELETE NO ACTION
    );
END;

-- All table and column DDL is now complete; start a new compilation batch for DML.
GO

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    UPDATE [dbo].[Societies]
    SET [Prefix] = CONCAT('legacy_', LEFT(REPLACE(CONVERT(varchar(36), [Id]), '-', ''), 24)),
            [PrefixNormalized] = UPPER(CONCAT('legacy_', LEFT(REPLACE(CONVERT(varchar(36), [Id]), '-', ''), 24)));

    INSERT INTO [dbo].[RolePermissions]
            ([Id], [SocietyId], [Role], [Resource], [Action])
    SELECT NEWID(), [s].[Id], 'SocietyAdministrator',
           'SocietyMembership', 'Update'
    FROM [dbo].[Societies] AS [s]
    WHERE NOT EXISTS (
            SELECT 1
            FROM [dbo].[RolePermissions] AS [p]
            WHERE [p].[SocietyId] = [s].[Id]
              AND [p].[Role] = 'SocietyAdministrator'
              AND [p].[Resource] = 'SocietyMembership'
              AND [p].[Action] = 'Update');

    UPDATE [dbo].[Buildings]
    SET [Prefix] = CONCAT('building_', LEFT(REPLACE(CONVERT(varchar(36), [Id]), '-', ''), 20));

    UPDATE [dbo].[Wings]
    SET [Prefix] = CONCAT('wing_', LEFT(REPLACE(CONVERT(varchar(36), [Id]), '-', ''), 20));

    INSERT INTO [dbo].[AccountCredentialStates]
            ([UserId], [MustChangePassword], [InitialPasswordIssuedAt],
             [PasswordChangedAt], [LastResetBy], [LastResetAt])
    SELECT [Id], 0, SYSDATETIMEOFFSET(), NULL, NULL, NULL
    FROM [dbo].[AspNetUsers] AS [u]
    WHERE NOT EXISTS (
            SELECT 1 FROM [dbo].[AccountCredentialStates] AS [s]
            WHERE [s].[UserId] = [u].[Id]);

    UPDATE [dbo].[FamilyMembers]
    SET [EffectiveFrom] = CONVERT(date, '1900-01-01'),
            [PersonProfileId] = [ResidentId]
    WHERE [EffectiveFrom] = CONVERT(date, '0001-01-01');

    UPDATE [i]
    SET [RecipientType] = 'Society',
            [RecipientName] = [s].[Name],
            [RecipientResolvedAt] = [i].[CreatedAt]
    FROM [dbo].[Invoices] AS [i]
    JOIN [dbo].[Societies] AS [s] ON [s].[Id] = [i].[SocietyId];

    UPDATE [f]
    SET [OccupancyStatus] = CASE [OccupancyStatus]
            WHEN 'OwnerOccupied' THEN 'OccupiedOwner'
            WHEN 'TenantOccupied' THEN 'OccupiedTenant'
            ELSE [OccupancyStatus]
    END
    FROM [dbo].[Flats] AS [f];

    ;WITH [Candidates] AS
    (
            SELECT [o].[SocietyId], [o].[FlatId], [o].[ResidentId],
                   [o].[EffectiveFrom], [o].[EffectiveUntil],
                   [o].[Id] AS [LegacyRecordId], 'Owner' AS [Kind]
            FROM [dbo].[Ownerships] AS [o]
            WHERE [o].[EffectiveFrom] <= CONVERT(date, SYSDATETIMEOFFSET())
              AND ([o].[EffectiveUntil] IS NULL OR
                   [o].[EffectiveUntil] >= CONVERT(date, SYSDATETIMEOFFSET()))
            UNION ALL
            SELECT [x].[SocietyId], [x].[FlatId], [x].[ResidentId],
                   [x].[MoveInDate], [x].[MoveOutDate],
                   [x].[Id] AS [LegacyRecordId],
                   CASE WHEN [x].[OccupantType] = 'Tenant' THEN 'Tenant' ELSE 'Owner' END
            FROM [dbo].[Occupancies] AS [x]
            WHERE [x].[MoveInDate] <= CONVERT(date, SYSDATETIMEOFFSET())
              AND ([x].[MoveOutDate] IS NULL OR
                   [x].[MoveOutDate] >= CONVERT(date, SYSDATETIMEOFFSET()))
    ),
    [Unambiguous] AS
    (
            SELECT [SocietyId], [FlatId], [ResidentId],
                   MIN([EffectiveFrom]) AS [EffectiveFrom],
                   MIN([Kind]) AS [Kind]
            FROM [Candidates]
            GROUP BY [SocietyId], [FlatId], [ResidentId]
    ),
    [Eligible] AS
    (
            SELECT [u].*
            FROM [Unambiguous] AS [u]
            JOIN [dbo].[Residents] AS [r]
              ON [r].[Id] = [u].[ResidentId] AND [r].[SocietyId] = [u].[SocietyId]
            WHERE [r].[UserId] IS NOT NULL
              AND NOT EXISTS (
                  SELECT 1 FROM [Unambiguous] AS [other]
                  WHERE [other].[SocietyId] = [u].[SocietyId]
                    AND [other].[FlatId] = [u].[FlatId]
                    AND [other].[ResidentId] <> [u].[ResidentId])
    )
    INSERT INTO [dbo].[HouseholdAssignments]
            ([Id], [SocietyId], [FlatId], [PersonProfileId], [AccountId], [Kind],
             [EffectiveFrom], [EffectiveUntil], [IsPrimary], [CreatedAt], [CreatedBy],
             [EndedBy], [EndedAt], [EndReason])
    SELECT NEWID(), [e].[SocietyId], [e].[FlatId], [e].[ResidentId],
               [r].[UserId], [e].[Kind], [e].[EffectiveFrom], NULL, 1,
               SYSDATETIMEOFFSET(), [r].[UserId], NULL, NULL, NULL
    FROM [Eligible] AS [e]
    JOIN [dbo].[Residents] AS [r]
      ON [r].[Id] = [e].[ResidentId] AND [r].[SocietyId] = [e].[SocietyId];

    ;WITH [Candidates] AS
    (
            SELECT [o].[SocietyId], [o].[FlatId], [o].[ResidentId],
                   [o].[Id] AS [LegacyRecordId]
            FROM [dbo].[Ownerships] AS [o]
            WHERE [o].[EffectiveFrom] <= CONVERT(date, SYSDATETIMEOFFSET())
              AND ([o].[EffectiveUntil] IS NULL OR
                   [o].[EffectiveUntil] >= CONVERT(date, SYSDATETIMEOFFSET()))
            UNION ALL
            SELECT [x].[SocietyId], [x].[FlatId], [x].[ResidentId], [x].[Id]
            FROM [dbo].[Occupancies] AS [x]
            WHERE [x].[MoveInDate] <= CONVERT(date, SYSDATETIMEOFFSET())
              AND ([x].[MoveOutDate] IS NULL OR
                   [x].[MoveOutDate] >= CONVERT(date, SYSDATETIMEOFFSET()))
    )
    INSERT INTO [dbo].[LegacyAssignmentReconciliations]
            ([Id], [SocietyId], [FlatId], [ConflictType], [LegacyRecordIds],
             [DetectedAt], [ResolvedBy], [ResolvedAt], [Resolution])
    SELECT NEWID(), [c].[SocietyId], [c].[FlatId],
               CASE WHEN COUNT(DISTINCT [c].[ResidentId]) > 1
                    THEN 'MultipleActiveResidents' ELSE 'MissingAccount' END,
               STRING_AGG(CONVERT(nvarchar(36), [c].[LegacyRecordId]), ','),
               SYSDATETIMEOFFSET(), NULL, NULL, NULL
    FROM [Candidates] AS [c]
    LEFT JOIN [dbo].[Residents] AS [r]
      ON [r].[Id] = [c].[ResidentId] AND [r].[SocietyId] = [c].[SocietyId]
    WHERE NOT EXISTS (
            SELECT 1 FROM [dbo].[HouseholdAssignments] AS [h]
            WHERE [h].[SocietyId] = [c].[SocietyId] AND [h].[FlatId] = [c].[FlatId]
              AND [h].[EffectiveUntil] IS NULL)
    GROUP BY [c].[SocietyId], [c].[FlatId]
    HAVING COUNT(DISTINCT [c].[ResidentId]) > 1
            OR MAX(CASE WHEN [r].[UserId] IS NULL THEN 1 ELSE 0 END) = 1;

    UPDATE [i]
    SET [RecipientType] = 'Person',
            [RecipientName] = [r].[FullName],
            [RecipientPersonProfileId] = [h].[PersonProfileId],
            [RecipientAssignmentId] = [h].[Id]
    FROM [dbo].[Invoices] AS [i]
    JOIN [dbo].[HouseholdAssignments] AS [h]
      ON [h].[SocietyId] = [i].[SocietyId]
     AND [h].[FlatId] = [i].[FlatId]
     AND [h].[EffectiveFrom] <= [i].[IssueDate]
     AND ([h].[EffectiveUntil] IS NULL OR [h].[EffectiveUntil] >= [i].[IssueDate])
    JOIN [dbo].[Residents] AS [r]
      ON [r].[Id] = [h].[PersonProfileId] AND [r].[SocietyId] = [h].[SocietyId];
END;

GO

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Wings_BuildingId_Prefix] ON [dbo].[Wings] ([BuildingId], [Prefix]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Societies_PrefixNormalized] ON [dbo].[Societies] ([PrefixNormalized]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_Invoices_RecipientAssignmentId] ON [dbo].[Invoices] ([RecipientAssignmentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_Invoices_RecipientPersonProfileId_SocietyId] ON [dbo].[Invoices] ([RecipientPersonProfileId], [SocietyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    EXEC(N'ALTER TABLE [dbo].[Flats] ADD CONSTRAINT [CK_Flat_OccupancyStatus] CHECK ("OccupancyStatus" IN (''Vacant'', ''OccupiedOwner'', ''OccupiedTenant'', ''OwnerOccupied'', ''TenantOccupied'', ''Unsold'', ''SocietyOwned'') AND DATALENGTH("OccupancyStatus") = DATALENGTH(RTRIM("OccupancyStatus")))');
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Buildings_SocietyId_Prefix] ON [dbo].[Buildings] ([SocietyId], [Prefix]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_AccountCredentialStates_LastResetBy] ON [dbo].[AccountCredentialStates] ([LastResetBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_HouseholdAssignments_AccountId] ON [dbo].[HouseholdAssignments] ([AccountId]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_HouseholdAssignments_CreatedBy] ON [dbo].[HouseholdAssignments] ([CreatedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_HouseholdAssignments_EndedBy] ON [dbo].[HouseholdAssignments] ([EndedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_HouseholdAssignments_FlatId_SocietyId] ON [dbo].[HouseholdAssignments] ([FlatId], [SocietyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_HouseholdAssignments_PersonProfileId_SocietyId] ON [dbo].[HouseholdAssignments] ([PersonProfileId], [SocietyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_HouseholdAssignments_SocietyId_AccountId_EffectiveFrom] ON [dbo].[HouseholdAssignments] ([SocietyId], [AccountId], [EffectiveFrom]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_HouseholdAssignments_SocietyId_FlatId] ON [dbo].[HouseholdAssignments] ([SocietyId], [FlatId]) WHERE [EffectiveUntil] IS NULL AND [IsPrimary] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_HouseholdAssignments_SocietyId_FlatId_EffectiveFrom] ON [dbo].[HouseholdAssignments] ([SocietyId], [FlatId], [EffectiveFrom]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_LegacyAssignmentReconciliations_FlatId_SocietyId] ON [dbo].[LegacyAssignmentReconciliations] ([FlatId], [SocietyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_LegacyAssignmentReconciliations_ResolvedBy] ON [dbo].[LegacyAssignmentReconciliations] ([ResolvedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_LegacyAssignmentReconciliations_SocietyId_FlatId_ResolvedAt] ON [dbo].[LegacyAssignmentReconciliations] ([SocietyId], [FlatId], [ResolvedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_TenantApprovalRequests_AssignmentId] ON [dbo].[TenantApprovalRequests] ([AssignmentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_TenantApprovalRequests_FlatId_SocietyId] ON [dbo].[TenantApprovalRequests] ([FlatId], [SocietyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_TenantApprovalRequests_PersonProfileId_SocietyId] ON [dbo].[TenantApprovalRequests] ([PersonProfileId], [SocietyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_TenantApprovalRequests_ReviewedBy] ON [dbo].[TenantApprovalRequests] ([ReviewedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_TenantApprovalRequests_SocietyId_FlatId_Status] ON [dbo].[TenantApprovalRequests] ([SocietyId], [FlatId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    CREATE INDEX [IX_TenantApprovalRequests_SubmittedBy] ON [dbo].[TenantApprovalRequests] ([SubmittedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    ALTER TABLE [dbo].[Invoices] ADD CONSTRAINT [FK_Invoices_HouseholdAssignments_RecipientAssignmentId] FOREIGN KEY ([RecipientAssignmentId]) REFERENCES [dbo].[HouseholdAssignments] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    ALTER TABLE [dbo].[Invoices] ADD CONSTRAINT [FK_Invoices_Residents_RecipientPersonProfileId_SocietyId] FOREIGN KEY ([RecipientPersonProfileId], [SocietyId]) REFERENCES [dbo].[Residents] ([Id], [SocietyId]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__HestiaHubMigrationsHistory]
    WHERE [MigrationId] = N'20261226123302_SimplifySocietyUsers'
)
BEGIN
    INSERT INTO [dbo].[__HestiaHubMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261226123302_SimplifySocietyUsers', N'10.0.16');
END;

COMMIT;
GO

