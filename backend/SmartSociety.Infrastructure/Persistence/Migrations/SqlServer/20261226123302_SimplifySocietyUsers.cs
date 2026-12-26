using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSociety.Infrastructure.Persistence.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class SimplifySocietyUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Flat_OccupancyStatus",
                schema: "dbo",
                table: "Flats");

            migrationBuilder.AddColumn<string>(
                name: "Prefix",
                schema: "dbo",
                table: "Wings",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "",
                collation: "Latin1_General_100_BIN2");

            migrationBuilder.AddColumn<string>(
                name: "Prefix",
                schema: "dbo",
                table: "Societies",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "",
                collation: "Latin1_General_100_BIN2");

            migrationBuilder.AddColumn<string>(
                name: "PrefixNormalized",
                schema: "dbo",
                table: "Societies",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "",
                collation: "Latin1_General_100_BIN2");

            migrationBuilder.AddColumn<Guid>(
                name: "RecipientAssignmentId",
                schema: "dbo",
                table: "Invoices",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecipientName",
                schema: "dbo",
                table: "Invoices",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "",
                collation: "Latin1_General_100_BIN2");

            migrationBuilder.AddColumn<Guid>(
                name: "RecipientPersonProfileId",
                schema: "dbo",
                table: "Invoices",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RecipientResolvedAt",
                schema: "dbo",
                table: "Invoices",
                type: "datetimeoffset",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "RecipientType",
                schema: "dbo",
                table: "Invoices",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "",
                collation: "Latin1_General_100_BIN2");

            migrationBuilder.AddColumn<DateOnly>(
                name: "EffectiveFrom",
                schema: "dbo",
                table: "FamilyMembers",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<DateOnly>(
                name: "EffectiveUntil",
                schema: "dbo",
                table: "FamilyMembers",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "HouseholdAssignmentId",
                schema: "dbo",
                table: "FamilyMembers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PersonProfileId",
                schema: "dbo",
                table: "FamilyMembers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Prefix",
                schema: "dbo",
                table: "Buildings",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "",
                collation: "Latin1_General_100_BIN2");

            migrationBuilder.CreateTable(
                name: "AccountCredentialStates",
                schema: "dbo",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MustChangePassword = table.Column<bool>(type: "bit", nullable: false),
                    InitialPasswordIssuedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PasswordChangedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastResetBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastResetAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountCredentialStates", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_AccountCredentialStates_AspNetUsers_LastResetBy",
                        column: x => x.LastResetBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountCredentialStates_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HouseholdAssignments",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FlatId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonProfileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveUntil = table.Column<DateOnly>(type: "date", nullable: true),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EndedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EndedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    EndReason = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HouseholdAssignments", x => x.Id);
                    table.UniqueConstraint("AK_HouseholdAssignments_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.CheckConstraint("CK_HouseholdAssignment_EffectiveDates", "\"EffectiveUntil\" IS NULL OR \"EffectiveUntil\" >= \"EffectiveFrom\"");
                    table.CheckConstraint("CK_HouseholdAssignment_Kind", "\"Kind\" IN ('Owner', 'Tenant')");
                    table.CheckConstraint("CK_HouseholdAssignment_Primary", "\"IsPrimary\" = 1");
                    table.ForeignKey(
                        name: "FK_HouseholdAssignments_AspNetUsers_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HouseholdAssignments_AspNetUsers_CreatedBy",
                        column: x => x.CreatedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HouseholdAssignments_AspNetUsers_EndedBy",
                        column: x => x.EndedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HouseholdAssignments_Flats_FlatId_SocietyId",
                        columns: x => new { x.FlatId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Flats",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HouseholdAssignments_Residents_PersonProfileId_SocietyId",
                        columns: x => new { x.PersonProfileId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Residents",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HouseholdAssignments_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LegacyAssignmentReconciliations",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FlatId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConflictType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    LegacyRecordIds = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false, collation: "Latin1_General_100_BIN2"),
                    DetectedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ResolvedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Resolution = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true, collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacyAssignmentReconciliations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LegacyAssignmentReconciliations_AspNetUsers_ResolvedBy",
                        column: x => x.ResolvedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LegacyAssignmentReconciliations_Flats_FlatId_SocietyId",
                        columns: x => new { x.FlatId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Flats",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LegacyAssignmentReconciliations_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenantApprovalRequests",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FlatId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonProfileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Username = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, collation: "Latin1_General_100_BIN2"),
                    ProposedEffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ProposedEffectiveUntil = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(450)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    SubmittedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecisionReason = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_BIN2"),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantApprovalRequests", x => x.Id);
                    table.CheckConstraint("CK_TenantApprovalRequest_Decision", "(\"Status\" = 'Pending' AND \"ReviewedBy\" IS NULL) OR (\"Status\" <> 'Pending' AND \"ReviewedBy\" IS NOT NULL)");
                    table.CheckConstraint("CK_TenantApprovalRequest_EffectiveDates", "\"ProposedEffectiveUntil\" IS NULL OR \"ProposedEffectiveUntil\" >= \"ProposedEffectiveFrom\"");
                    table.CheckConstraint("CK_TenantApprovalRequest_Status", "\"Status\" IN ('Pending', 'Approved', 'Rejected', 'Withdrawn')");
                    table.ForeignKey(
                        name: "FK_TenantApprovalRequests_AspNetUsers_ReviewedBy",
                        column: x => x.ReviewedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantApprovalRequests_AspNetUsers_SubmittedBy",
                        column: x => x.SubmittedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantApprovalRequests_Flats_FlatId_SocietyId",
                        columns: x => new { x.FlatId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Flats",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantApprovalRequests_HouseholdAssignments_AssignmentId",
                        column: x => x.AssignmentId,
                        principalSchema: "dbo",
                        principalTable: "HouseholdAssignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantApprovalRequests_Residents_PersonProfileId_SocietyId",
                        columns: x => new { x.PersonProfileId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Residents",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantApprovalRequests_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql(
                """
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
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Wings_BuildingId_Prefix",
                schema: "dbo",
                table: "Wings",
                columns: new[] { "BuildingId", "Prefix" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Societies_PrefixNormalized",
                schema: "dbo",
                table: "Societies",
                column: "PrefixNormalized",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_RecipientAssignmentId",
                schema: "dbo",
                table: "Invoices",
                column: "RecipientAssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_RecipientPersonProfileId_SocietyId",
                schema: "dbo",
                table: "Invoices",
                columns: new[] { "RecipientPersonProfileId", "SocietyId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Flat_OccupancyStatus",
                schema: "dbo",
                table: "Flats",
                sql: "\"OccupancyStatus\" IN ('Vacant', 'OccupiedOwner', 'OccupiedTenant', 'OwnerOccupied', 'TenantOccupied', 'Unsold', 'SocietyOwned') AND DATALENGTH(\"OccupancyStatus\") = DATALENGTH(RTRIM(\"OccupancyStatus\"))");

            migrationBuilder.CreateIndex(
                name: "IX_Buildings_SocietyId_Prefix",
                schema: "dbo",
                table: "Buildings",
                columns: new[] { "SocietyId", "Prefix" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountCredentialStates_LastResetBy",
                schema: "dbo",
                table: "AccountCredentialStates",
                column: "LastResetBy");

            migrationBuilder.CreateIndex(
                name: "IX_HouseholdAssignments_AccountId",
                schema: "dbo",
                table: "HouseholdAssignments",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_HouseholdAssignments_CreatedBy",
                schema: "dbo",
                table: "HouseholdAssignments",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_HouseholdAssignments_EndedBy",
                schema: "dbo",
                table: "HouseholdAssignments",
                column: "EndedBy");

            migrationBuilder.CreateIndex(
                name: "IX_HouseholdAssignments_FlatId_SocietyId",
                schema: "dbo",
                table: "HouseholdAssignments",
                columns: new[] { "FlatId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_HouseholdAssignments_PersonProfileId_SocietyId",
                schema: "dbo",
                table: "HouseholdAssignments",
                columns: new[] { "PersonProfileId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_HouseholdAssignments_SocietyId_AccountId_EffectiveFrom",
                schema: "dbo",
                table: "HouseholdAssignments",
                columns: new[] { "SocietyId", "AccountId", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_HouseholdAssignments_SocietyId_FlatId",
                schema: "dbo",
                table: "HouseholdAssignments",
                columns: new[] { "SocietyId", "FlatId" },
                unique: true,
                filter: "[EffectiveUntil] IS NULL AND [IsPrimary] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_HouseholdAssignments_SocietyId_FlatId_EffectiveFrom",
                schema: "dbo",
                table: "HouseholdAssignments",
                columns: new[] { "SocietyId", "FlatId", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_LegacyAssignmentReconciliations_FlatId_SocietyId",
                schema: "dbo",
                table: "LegacyAssignmentReconciliations",
                columns: new[] { "FlatId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_LegacyAssignmentReconciliations_ResolvedBy",
                schema: "dbo",
                table: "LegacyAssignmentReconciliations",
                column: "ResolvedBy");

            migrationBuilder.CreateIndex(
                name: "IX_LegacyAssignmentReconciliations_SocietyId_FlatId_ResolvedAt",
                schema: "dbo",
                table: "LegacyAssignmentReconciliations",
                columns: new[] { "SocietyId", "FlatId", "ResolvedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantApprovalRequests_AssignmentId",
                schema: "dbo",
                table: "TenantApprovalRequests",
                column: "AssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantApprovalRequests_FlatId_SocietyId",
                schema: "dbo",
                table: "TenantApprovalRequests",
                columns: new[] { "FlatId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantApprovalRequests_PersonProfileId_SocietyId",
                schema: "dbo",
                table: "TenantApprovalRequests",
                columns: new[] { "PersonProfileId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantApprovalRequests_ReviewedBy",
                schema: "dbo",
                table: "TenantApprovalRequests",
                column: "ReviewedBy");

            migrationBuilder.CreateIndex(
                name: "IX_TenantApprovalRequests_SocietyId_FlatId_Status",
                schema: "dbo",
                table: "TenantApprovalRequests",
                columns: new[] { "SocietyId", "FlatId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantApprovalRequests_SubmittedBy",
                schema: "dbo",
                table: "TenantApprovalRequests",
                column: "SubmittedBy");

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_HouseholdAssignments_RecipientAssignmentId",
                schema: "dbo",
                table: "Invoices",
                column: "RecipientAssignmentId",
                principalSchema: "dbo",
                principalTable: "HouseholdAssignments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_Residents_RecipientPersonProfileId_SocietyId",
                schema: "dbo",
                table: "Invoices",
                columns: new[] { "RecipientPersonProfileId", "SocietyId" },
                principalSchema: "dbo",
                principalTable: "Residents",
                principalColumns: new[] { "Id", "SocietyId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_HouseholdAssignments_RecipientAssignmentId",
                schema: "dbo",
                table: "Invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_Residents_RecipientPersonProfileId_SocietyId",
                schema: "dbo",
                table: "Invoices");

            migrationBuilder.DropTable(
                name: "AccountCredentialStates",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "LegacyAssignmentReconciliations",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TenantApprovalRequests",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "HouseholdAssignments",
                schema: "dbo");

            migrationBuilder.DropIndex(
                name: "IX_Wings_BuildingId_Prefix",
                schema: "dbo",
                table: "Wings");

            migrationBuilder.DropIndex(
                name: "IX_Societies_PrefixNormalized",
                schema: "dbo",
                table: "Societies");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_RecipientAssignmentId",
                schema: "dbo",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_RecipientPersonProfileId_SocietyId",
                schema: "dbo",
                table: "Invoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Flat_OccupancyStatus",
                schema: "dbo",
                table: "Flats");

            migrationBuilder.DropIndex(
                name: "IX_Buildings_SocietyId_Prefix",
                schema: "dbo",
                table: "Buildings");

            migrationBuilder.DropColumn(
                name: "Prefix",
                schema: "dbo",
                table: "Wings");

            migrationBuilder.DropColumn(
                name: "Prefix",
                schema: "dbo",
                table: "Societies");

            migrationBuilder.DropColumn(
                name: "PrefixNormalized",
                schema: "dbo",
                table: "Societies");

            migrationBuilder.DropColumn(
                name: "RecipientAssignmentId",
                schema: "dbo",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "RecipientName",
                schema: "dbo",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "RecipientPersonProfileId",
                schema: "dbo",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "RecipientResolvedAt",
                schema: "dbo",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "RecipientType",
                schema: "dbo",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "EffectiveFrom",
                schema: "dbo",
                table: "FamilyMembers");

            migrationBuilder.DropColumn(
                name: "EffectiveUntil",
                schema: "dbo",
                table: "FamilyMembers");

            migrationBuilder.DropColumn(
                name: "HouseholdAssignmentId",
                schema: "dbo",
                table: "FamilyMembers");

            migrationBuilder.DropColumn(
                name: "PersonProfileId",
                schema: "dbo",
                table: "FamilyMembers");

            migrationBuilder.DropColumn(
                name: "Prefix",
                schema: "dbo",
                table: "Buildings");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Flat_OccupancyStatus",
                schema: "dbo",
                table: "Flats",
                sql: "\"OccupancyStatus\" IN ('Vacant', 'OwnerOccupied', 'TenantOccupied') AND DATALENGTH(\"OccupancyStatus\") = DATALENGTH(RTRIM(\"OccupancyStatus\"))");
        }
    }
}
