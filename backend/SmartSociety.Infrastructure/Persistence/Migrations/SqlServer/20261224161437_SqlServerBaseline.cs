using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSociety.Infrastructure.Persistence.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class SqlServerBaseline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "dbo");

            migrationBuilder.CreateTable(
                name: "AspNetRoles",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NormalizedNameByteLength = table.Column<int>(type: "int", nullable: true, computedColumnSql: "DATALENGTH([NormalizedName])", stored: true),
                    Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true, collation: "Latin1_General_100_BIN2"),
                    NormalizedName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true, collation: "Latin1_General_100_BIN2"),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUsers",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NormalizedUserNameByteLength = table.Column<int>(type: "int", nullable: true, computedColumnSql: "DATALENGTH([NormalizedUserName])", stored: true),
                    UserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true, collation: "Latin1_General_100_BIN2"),
                    NormalizedUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true, collation: "Latin1_General_100_BIN2"),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true, collation: "Latin1_General_100_BIN2"),
                    NormalizedEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true, collation: "Latin1_General_100_BIN2"),
                    EmailConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_BIN2"),
                    SecurityStamp = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_BIN2"),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_BIN2"),
                    PhoneNumber = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_BIN2"),
                    PhoneNumberConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    TwoFactorEnabled = table.Column<bool>(type: "bit", nullable: false),
                    LockoutEnd = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LockoutEnabled = table.Column<bool>(type: "bit", nullable: false),
                    AccessFailedCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUsers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AuditEvents",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActorId = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_BIN2"),
                    Action = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    ResourceType = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    ResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Outcome = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    TraceId = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditEvents", x => x.Id);
                    table.CheckConstraint("CK_AuditEvent_Outcome", "\"Outcome\" IN ('Allowed', 'Denied', 'Succeeded', 'Failed') AND DATALENGTH(\"Outcome\") = DATALENGTH(RTRIM(\"Outcome\"))");
                });

            migrationBuilder.CreateTable(
                name: "Societies",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    Address = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    FinancialYearDefinition = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Societies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AspNetRoleClaims",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_BIN2"),
                    ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "dbo",
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserClaims",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_BIN2"),
                    ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserLogins",
                schema: "dbo",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "nvarchar(129)", maxLength: 129, nullable: false, collation: "Latin1_General_100_BIN2"),
                    ProviderKey = table.Column<string>(type: "nvarchar(129)", maxLength: 129, nullable: false, collation: "Latin1_General_100_BIN2"),
                    ProviderDisplayName = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_BIN2"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                    table.CheckConstraint("CK_AspNetUserLogins_EncodedKeys", "RIGHT([LoginProvider], 1) = NCHAR(1) AND RIGHT([ProviderKey], 1) = NCHAR(1)");
                    table.ForeignKey(
                        name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserRoles",
                schema: "dbo",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "dbo",
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserTokens",
                schema: "dbo",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoginProvider = table.Column<string>(type: "nvarchar(129)", maxLength: 129, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Name = table.Column<string>(type: "nvarchar(129)", maxLength: 129, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Value = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.CheckConstraint("CK_AspNetUserTokens_EncodedKeys", "RIGHT([LoginProvider], 1) = NCHAR(1) AND RIGHT([Name], 1) = NCHAR(1)");
                    table.ForeignKey(
                        name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RefreshSessions",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false, collation: "Latin1_General_100_BIN2"),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RevokedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    TokenHashByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([TokenHash])", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RefreshSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RefreshSessions_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BillingCycles",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NameByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([Name])", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingCycles", x => x.Id);
                    table.UniqueConstraint("AK_BillingCycles_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.CheckConstraint("CK_BillingCycle_Dates", "\"EndDate\" >= \"StartDate\" AND \"DueDate\" >= \"EndDate\"");
                    table.ForeignKey(
                        name: "FK_BillingCycles_AspNetUsers_CreatedBy",
                        column: x => x.CreatedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingCycles_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Buildings",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, collation: "Latin1_General_100_BIN2"),
                    NameByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([Name])", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Buildings", x => x.Id);
                    table.UniqueConstraint("AK_Buildings_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.ForeignKey(
                        name: "FK_Buildings_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DirectoryVisibilities",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    PermittedField = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    AudienceRole = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    AudienceRoleByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([AudienceRole])", stored: true),
                    PermittedFieldByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([PermittedField])", stored: true),
                    SubjectByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([Subject])", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DirectoryVisibilities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DirectoryVisibilities_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Documents",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Latin1_General_100_BIN2"),
                    OwnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false, collation: "Latin1_General_100_BIN2"),
                    MediaType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Size = table.Column<long>(type: "bigint", nullable: false),
                    StorageName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false, collation: "Latin1_General_100_BIN2"),
                    UploadedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UploadedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    StorageNameByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([StorageName])", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Documents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Documents_AspNetUsers_UploadedBy",
                        column: x => x.UploadedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Documents_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FinancialSubmissions",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Operation = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    SubmissionIdentifier = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, collation: "Latin1_General_100_BIN2"),
                    RequestFingerprint = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false, collation: "Latin1_General_100_BIN2"),
                    OutcomeStatusCode = table.Column<int>(type: "int", nullable: true),
                    OutcomeBody = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_BIN2"),
                    OperationByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([Operation])", stored: true),
                    SubmissionIdentifierByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([SubmissionIdentifier])", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialSubmissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinancialSubmissions_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialSubmissions_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PenaltyPolicies",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MonthlyAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxRate = table.Column<decimal>(type: "decimal(7,4)", precision: 7, scale: 4, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveUntil = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PenaltyPolicies", x => x.Id);
                    table.UniqueConstraint("AK_PenaltyPolicies_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.CheckConstraint("CK_PenaltyPolicy_Dates", "\"EffectiveUntil\" IS NULL OR \"EffectiveUntil\" >= \"EffectiveFrom\"");
                    table.CheckConstraint("CK_PenaltyPolicy_MonthlyAmount", "\"MonthlyAmount\" >= 0");
                    table.CheckConstraint("CK_PenaltyPolicy_TaxRate", "\"TaxRate\" >= 0 AND \"TaxRate\" <= 100");
                    table.ForeignKey(
                        name: "FK_PenaltyPolicies_AspNetUsers_CreatedBy",
                        column: x => x.CreatedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PenaltyPolicies_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Residents",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true, collation: "Latin1_General_100_BIN2"),
                    Phone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true, collation: "Latin1_General_100_BIN2"),
                    EmergencyContact = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true, collation: "Latin1_General_100_BIN2"),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "Active", collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Residents", x => x.Id);
                    table.UniqueConstraint("AK_Residents_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.CheckConstraint("CK_Resident_Status", "\"Status\" IN ('Active', 'Inactive') AND DATALENGTH(\"Status\") = DATALENGTH(RTRIM(\"Status\"))");
                    table.ForeignKey(
                        name: "FK_Residents_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Residents_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RolePermissions",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Resource = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Action = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Latin1_General_100_BIN2"),
                    ActionByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([Action])", stored: true),
                    ResourceByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([Resource])", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissions", x => x.Id);
                    table.CheckConstraint("CK_RolePermission_Role", "\"Role\" IN ('SocietyAdministrator', 'Treasurer', 'CommitteeMember', 'FlatOwner', 'Tenant', 'MaintenanceStaff') AND DATALENGTH(\"Role\") = DATALENGTH(RTRIM(\"Role\"))");
                    table.ForeignKey(
                        name: "FK_RolePermissions_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SocietyMemberships",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SocietyMemberships", x => x.Id);
                    table.CheckConstraint("CK_SocietyMembership_Status", "\"Status\" IN ('Active', 'Suspended', 'Ended') AND DATALENGTH(\"Status\") = DATALENGTH(RTRIM(\"Status\"))");
                    table.ForeignKey(
                        name: "FK_SocietyMemberships_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SocietyMemberships_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Wings",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BuildingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, collation: "Latin1_General_100_BIN2"),
                    NameByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([Name])", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Wings", x => x.Id);
                    table.UniqueConstraint("AK_Wings_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.ForeignKey(
                        name: "FK_Wings_Buildings_BuildingId_SocietyId",
                        columns: x => new { x.BuildingId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Buildings",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Wings_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FamilyMembers",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResidentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Relationship = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FamilyMembers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FamilyMembers_Residents_ResidentId_SocietyId",
                        columns: x => new { x.ResidentId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Residents",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FamilyMembers_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SocietyRoleAssignments",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Latin1_General_100_BIN2"),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveUntil = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SocietyRoleAssignments", x => x.Id);
                    table.CheckConstraint("CK_SocietyRoleAssignment_EffectiveDates", "\"EffectiveUntil\" IS NULL OR \"EffectiveUntil\" >= \"EffectiveFrom\"");
                    table.CheckConstraint("CK_SocietyRoleAssignment_Role", "\"Role\" IN ('SocietyAdministrator', 'Treasurer', 'CommitteeMember', 'FlatOwner', 'Tenant', 'MaintenanceStaff') AND DATALENGTH(\"Role\") = DATALENGTH(RTRIM(\"Role\"))");
                    table.ForeignKey(
                        name: "FK_SocietyRoleAssignments_SocietyMemberships_MembershipId",
                        column: x => x.MembershipId,
                        principalSchema: "dbo",
                        principalTable: "SocietyMemberships",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Floors",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, collation: "Latin1_General_100_BIN2"),
                    NameByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([Name])", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Floors", x => x.Id);
                    table.UniqueConstraint("AK_Floors_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.ForeignKey(
                        name: "FK_Floors_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Floors_Wings_WingId_SocietyId",
                        columns: x => new { x.WingId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Wings",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Flats",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FloorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Identifier = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Type = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Area = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ParkingCount = table.Column<int>(type: "int", nullable: false),
                    UsesSharedParking = table.Column<bool>(type: "bit", nullable: false),
                    OccupancyStatus = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    IdentifierByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([Identifier])", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Flats", x => x.Id);
                    table.UniqueConstraint("AK_Flats_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.CheckConstraint("CK_Flat_Area", "\"Area\" > 0");
                    table.CheckConstraint("CK_Flat_OccupancyStatus", "\"OccupancyStatus\" IN ('Vacant', 'OwnerOccupied', 'TenantOccupied') AND DATALENGTH(\"OccupancyStatus\") = DATALENGTH(RTRIM(\"OccupancyStatus\"))");
                    table.CheckConstraint("CK_Flat_ParkingCount", "\"ParkingCount\" >= 0");
                    table.CheckConstraint("CK_Flat_SharedParkingAllocation", "(\"UsesSharedParking\" = 1 AND \"ParkingCount\" > 0) OR (\"UsesSharedParking\" = 0 AND \"ParkingCount\" = 0)");
                    table.ForeignKey(
                        name: "FK_Flats_Floors_FloorId_SocietyId",
                        columns: x => new { x.FloorId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Floors",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Flats_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AdvanceBalances",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FlatId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdvanceBalances", x => x.Id);
                    table.UniqueConstraint("AK_AdvanceBalances_SocietyId_FlatId", x => new { x.SocietyId, x.FlatId });
                    table.CheckConstraint("CK_AdvanceBalance_Amount", "\"Amount\" >= 0");
                    table.ForeignKey(
                        name: "FK_AdvanceBalances_Flats_FlatId_SocietyId",
                        columns: x => new { x.FlatId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Flats",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChargeRules",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FlatId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Basis = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    Rate = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    TaxRate = table.Column<decimal>(type: "decimal(7,4)", precision: 7, scale: 4, nullable: false),
                    InvoiceGroup = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Applicability = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    QuantitySource = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveUntil = table.Column<DateOnly>(type: "date", nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChargeRules", x => x.Id);
                    table.UniqueConstraint("AK_ChargeRules_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.CheckConstraint("CK_ChargeRule_EffectiveDates", "\"EffectiveUntil\" IS NULL OR \"EffectiveUntil\" >= \"EffectiveFrom\"");
                    table.CheckConstraint("CK_ChargeRule_Rate", "\"Rate\" >= 0");
                    table.CheckConstraint("CK_ChargeRule_TaxRate", "\"TaxRate\" >= 0 AND \"TaxRate\" <= 100");
                    table.CheckConstraint("CK_ChargeRule_Version", "\"Version\" > 0");
                    table.ForeignKey(
                        name: "FK_ChargeRules_AspNetUsers_CreatedBy",
                        column: x => x.CreatedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChargeRules_Flats_FlatId_SocietyId",
                        columns: x => new { x.FlatId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Flats",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChargeRules_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Invoices",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FlatId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CycleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceGroup = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    IssueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    Subtotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Total = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false, collation: "Latin1_General_100_BIN2"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceGroupByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([InvoiceGroup])", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invoices", x => x.Id);
                    table.UniqueConstraint("AK_Invoices_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.CheckConstraint("CK_Invoice_Amounts", "\"Subtotal\" >= 0 AND \"TaxTotal\" >= 0 AND \"Total\" >= 0");
                    table.ForeignKey(
                        name: "FK_Invoices_AspNetUsers_CreatedBy",
                        column: x => x.CreatedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Invoices_BillingCycles_CycleId_SocietyId",
                        columns: x => new { x.CycleId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "BillingCycles",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Invoices_Flats_FlatId_SocietyId",
                        columns: x => new { x.FlatId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Flats",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Occupancies",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FlatId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResidentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OccupantType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    MoveInDate = table.Column<DateOnly>(type: "date", nullable: false),
                    MoveOutDate = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Occupancies", x => x.Id);
                    table.CheckConstraint("CK_Occupancy_MoveDates", "\"MoveOutDate\" IS NULL OR \"MoveOutDate\" >= \"MoveInDate\"");
                    table.ForeignKey(
                        name: "FK_Occupancies_Flats_FlatId_SocietyId",
                        columns: x => new { x.FlatId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Flats",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Occupancies_Residents_ResidentId_SocietyId",
                        columns: x => new { x.ResidentId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Residents",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Ownerships",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FlatId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResidentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveUntil = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ownerships", x => x.Id);
                    table.CheckConstraint("CK_Ownership_EffectiveDates", "\"EffectiveUntil\" IS NULL OR \"EffectiveUntil\" >= \"EffectiveFrom\"");
                    table.ForeignKey(
                        name: "FK_Ownerships_Flats_FlatId_SocietyId",
                        columns: x => new { x.FlatId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Flats",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Ownerships_Residents_ResidentId_SocietyId",
                        columns: x => new { x.ResidentId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Residents",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Payments",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FlatId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Mode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Latin1_General_100_BIN2"),
                    PayerReference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, collation: "Latin1_General_100_BIN2"),
                    ExternalReference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true, collation: "Latin1_General_100_BIN2"),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReversedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ExternalReferenceByteLength = table.Column<int>(type: "int", nullable: true, computedColumnSql: "DATALENGTH([ExternalReference])", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payments", x => x.Id);
                    table.UniqueConstraint("AK_Payments_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.UniqueConstraint("AK_Payments_Id_SocietyId_FlatId", x => new { x.Id, x.SocietyId, x.FlatId });
                    table.CheckConstraint("CK_Payment_Amount", "\"Amount\" > 0");
                    table.CheckConstraint("CK_Payment_Currency", "\"Currency\" = 'INR'");
                    table.CheckConstraint("CK_Payment_Status", "\"Status\" IN ('Recorded', 'Reversed') AND DATALENGTH(\"Status\") = DATALENGTH(RTRIM(\"Status\"))");
                    table.ForeignKey(
                        name: "FK_Payments_AspNetUsers_CreatedBy",
                        column: x => x.CreatedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payments_Flats_FlatId_SocietyId",
                        columns: x => new { x.FlatId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Flats",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payments_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InvoiceLines",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    LineCategory = table.Column<string>(type: "nvarchar(max)", nullable: false, defaultValue: "Original", collation: "Latin1_General_100_BIN2"),
                    RuleName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    RuleVersion = table.Column<int>(type: "int", nullable: false),
                    Basis = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    Quantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitRate = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxRate = table.Column<decimal>(type: "decimal(7,4)", precision: 7, scale: 4, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CategoryByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([Category])", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceLines", x => x.Id);
                    table.UniqueConstraint("AK_InvoiceLines_Id_SocietyId_InvoiceId", x => new { x.Id, x.SocietyId, x.InvoiceId });
                    table.CheckConstraint("CK_InvoiceLine_Amounts", "\"Amount\" >= 0 AND \"TaxAmount\" >= 0 AND \"Quantity\" >= 0");
                    table.ForeignKey(
                        name: "FK_InvoiceLines_ChargeRules_RuleId_SocietyId",
                        columns: x => new { x.RuleId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "ChargeRules",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InvoiceLines_Invoices_InvoiceId_SocietyId",
                        columns: x => new { x.InvoiceId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Invoices",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InvoicePaymentRequests",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(35)", maxLength: 35, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false, collation: "Latin1_General_100_BIN2"),
                    RecipientVpa = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false, collation: "Latin1_General_100_BIN2"),
                    IsCurrent = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SupersededAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReferenceByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([Reference])", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoicePaymentRequests", x => x.Id);
                    table.UniqueConstraint("AK_InvoicePaymentRequests_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.CheckConstraint("CK_InvoicePaymentRequest_Amount", "\"Amount\" > 0");
                    table.CheckConstraint("CK_InvoicePaymentRequest_Currency", "\"Currency\" = 'INR'");
                    table.CheckConstraint("CK_InvoicePaymentRequest_Superseded", "\"IsCurrent\" = 1 OR \"SupersededAt\" IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_InvoicePaymentRequests_Invoices_InvoiceId_SocietyId",
                        columns: x => new { x.InvoiceId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Invoices",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FinancialAdjustments",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FlatId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OriginalPaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReplacementPaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false, collation: "Latin1_General_100_BIN2"),
                    OriginalSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    CorrectionSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialAdjustments", x => x.Id);
                    table.UniqueConstraint("AK_FinancialAdjustments_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.CheckConstraint("CK_FinancialAdjustment_Replacement", "\"ReplacementPaymentId\" IS NULL OR \"ReplacementPaymentId\" <> \"OriginalPaymentId\"");
                    table.ForeignKey(
                        name: "FK_FinancialAdjustments_AspNetUsers_CreatedBy",
                        column: x => x.CreatedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialAdjustments_Payments_OriginalPaymentId",
                        column: x => x.OriginalPaymentId,
                        principalSchema: "dbo",
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialAdjustments_Payments_ReplacementPaymentId",
                        column: x => x.ReplacementPaymentId,
                        principalSchema: "dbo",
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Notifications",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    RelatedInvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RelatedPaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Message = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Channel = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    DeliveryState = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReadAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    EventTypeByteLength = table.Column<int>(type: "int", nullable: false, computedColumnSql: "DATALENGTH([EventType])", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.Id);
                    table.UniqueConstraint("AK_Notifications_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.ForeignKey(
                        name: "FK_Notifications_AspNetUsers_RecipientUserId",
                        column: x => x.RecipientUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Notifications_Invoices_RelatedInvoiceId_SocietyId",
                        columns: x => new { x.RelatedInvoiceId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Invoices",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Notifications_Payments_RelatedPaymentId_SocietyId",
                        columns: x => new { x.RelatedPaymentId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Payments",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Notifications_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PenaltySettlements",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SettlementDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReversedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PenaltySettlements", x => x.Id);
                    table.UniqueConstraint("AK_PenaltySettlements_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.CheckConstraint("CK_PenaltySettlement_Amounts", "\"Amount\" >= 0 AND \"TaxAmount\" >= 0 AND \"Amount\" + \"TaxAmount\" > 0");
                    table.ForeignKey(
                        name: "FK_PenaltySettlements_Invoices_InvoiceId_SocietyId",
                        columns: x => new { x.InvoiceId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Invoices",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PenaltySettlements_Payments_PaymentId_SocietyId",
                        columns: x => new { x.PaymentId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Payments",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PenaltySettlements_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaymentAllocations",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FlatId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentAllocations", x => x.Id);
                    table.UniqueConstraint("AK_PaymentAllocations_Id_SocietyId_PaymentId", x => new { x.Id, x.SocietyId, x.PaymentId });
                    table.CheckConstraint("CK_PaymentAllocation_Amounts", "\"Amount\" > 0 AND \"Amount\" = \"LineAmount\" + \"TaxAmount\"");
                    table.CheckConstraint("CK_PaymentAllocation_LineAmount", "\"LineAmount\" >= 0");
                    table.CheckConstraint("CK_PaymentAllocation_Source", "\"Source\" IN ('Payment', 'Advance') AND DATALENGTH(\"Source\") = DATALENGTH(RTRIM(\"Source\"))");
                    table.CheckConstraint("CK_PaymentAllocation_TaxAmount", "\"TaxAmount\" >= 0");
                    table.ForeignKey(
                        name: "FK_PaymentAllocations_InvoiceLines_InvoiceLineId_SocietyId_InvoiceId",
                        columns: x => new { x.InvoiceLineId, x.SocietyId, x.InvoiceId },
                        principalSchema: "dbo",
                        principalTable: "InvoiceLines",
                        principalColumns: new[] { "Id", "SocietyId", "InvoiceId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentAllocations_Invoices_InvoiceId_SocietyId",
                        columns: x => new { x.InvoiceId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Invoices",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentAllocations_Payments_PaymentId_SocietyId_FlatId",
                        columns: x => new { x.PaymentId, x.SocietyId, x.FlatId },
                        principalSchema: "dbo",
                        principalTable: "Payments",
                        principalColumns: new[] { "Id", "SocietyId", "FlatId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NotificationDeliveryFailures",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NotificationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, collation: "Latin1_General_100_BIN2"),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationDeliveryFailures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NotificationDeliveryFailures_AspNetUsers_RecipientUserId",
                        column: x => x.RecipientUserId,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NotificationDeliveryFailures_Notifications_NotificationId_SocietyId",
                        columns: x => new { x.NotificationId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Notifications",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_NotificationDeliveryFailures_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "dbo",
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AdvanceMovements",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FlatId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourcePaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PaymentAllocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Kind = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RunningBalance = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdvanceMovements", x => x.Id);
                    table.CheckConstraint("CK_AdvanceMovement_Amount", "\"Amount\" <> 0");
                    table.CheckConstraint("CK_AdvanceMovement_Kind", "\"Kind\" IN ('Credit', 'Consumption', 'Reversal') AND DATALENGTH(\"Kind\") = DATALENGTH(RTRIM(\"Kind\"))");
                    table.CheckConstraint("CK_AdvanceMovement_RunningBalance", "\"RunningBalance\" >= 0");
                    table.ForeignKey(
                        name: "FK_AdvanceMovements_AspNetUsers_CreatedBy",
                        column: x => x.CreatedBy,
                        principalSchema: "dbo",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdvanceMovements_PaymentAllocations_PaymentAllocationId_SocietyId_SourcePaymentId",
                        columns: x => new { x.PaymentAllocationId, x.SocietyId, x.SourcePaymentId },
                        principalSchema: "dbo",
                        principalTable: "PaymentAllocations",
                        principalColumns: new[] { "Id", "SocietyId", "PaymentId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdvanceMovements_Payments_SourcePaymentId_SocietyId_FlatId",
                        columns: x => new { x.SourcePaymentId, x.SocietyId, x.FlatId },
                        principalSchema: "dbo",
                        principalTable: "Payments",
                        principalColumns: new[] { "Id", "SocietyId", "FlatId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FinancialAdjustmentAllocations",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FinancialAdjustmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OriginalAllocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceLineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialAdjustmentAllocations", x => x.Id);
                    table.CheckConstraint("CK_FinancialAdjustmentAllocation_Amounts", "\"Amount\" < 0 AND \"Amount\" = \"LineAmount\" + \"TaxAmount\" AND \"LineAmount\" <= 0 AND \"TaxAmount\" <= 0");
                    table.CheckConstraint("CK_FinancialAdjustmentAllocation_Reversal", "\"LineAmount\" < 0 OR \"TaxAmount\" < 0");
                    table.ForeignKey(
                        name: "FK_FinancialAdjustmentAllocations_FinancialAdjustments_FinancialAdjustmentId_SocietyId",
                        columns: x => new { x.FinancialAdjustmentId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "FinancialAdjustments",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FinancialAdjustmentAllocations_InvoiceLines_InvoiceLineId_SocietyId_InvoiceId",
                        columns: x => new { x.InvoiceLineId, x.SocietyId, x.InvoiceId },
                        principalSchema: "dbo",
                        principalTable: "InvoiceLines",
                        principalColumns: new[] { "Id", "SocietyId", "InvoiceId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialAdjustmentAllocations_Invoices_InvoiceId_SocietyId",
                        columns: x => new { x.InvoiceId, x.SocietyId },
                        principalSchema: "dbo",
                        principalTable: "Invoices",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialAdjustmentAllocations_PaymentAllocations_OriginalAllocationId",
                        column: x => x.OriginalAllocationId,
                        principalSchema: "dbo",
                        principalTable: "PaymentAllocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceBalances_FlatId_SocietyId",
                schema: "dbo",
                table: "AdvanceBalances",
                columns: new[] { "FlatId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceMovements_CreatedBy",
                schema: "dbo",
                table: "AdvanceMovements",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceMovements_PaymentAllocationId_SocietyId_SourcePaymentId",
                schema: "dbo",
                table: "AdvanceMovements",
                columns: new[] { "PaymentAllocationId", "SocietyId", "SourcePaymentId" });

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceMovements_SocietyId_FlatId_SourcePaymentId_CreatedAt",
                schema: "dbo",
                table: "AdvanceMovements",
                columns: new[] { "SocietyId", "FlatId", "SourcePaymentId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceMovements_SourcePaymentId_SocietyId_FlatId",
                schema: "dbo",
                table: "AdvanceMovements",
                columns: new[] { "SourcePaymentId", "SocietyId", "FlatId" });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoleClaims_RoleId",
                schema: "dbo",
                table: "AspNetRoleClaims",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                schema: "dbo",
                table: "AspNetRoles",
                columns: new[] { "NormalizedName", "NormalizedNameByteLength" },
                unique: true,
                filter: "[NormalizedName] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserClaims_UserId",
                schema: "dbo",
                table: "AspNetUserClaims",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserLogins_UserId",
                schema: "dbo",
                table: "AspNetUserLogins",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserRoles_RoleId",
                schema: "dbo",
                table: "AspNetUserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                schema: "dbo",
                table: "AspNetUsers",
                column: "NormalizedEmail");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                schema: "dbo",
                table: "AspNetUsers",
                columns: new[] { "NormalizedUserName", "NormalizedUserNameByteLength" },
                unique: true,
                filter: "[NormalizedUserName] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvents_SocietyId_OccurredAt",
                schema: "dbo",
                table: "AuditEvents",
                columns: new[] { "SocietyId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BillingCycles_CreatedBy",
                schema: "dbo",
                table: "BillingCycles",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_BillingCycles_SocietyId_Name_NameByteLength",
                schema: "dbo",
                table: "BillingCycles",
                columns: new[] { "SocietyId", "Name", "NameByteLength" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingCycles_SocietyId_StartDate_EndDate",
                schema: "dbo",
                table: "BillingCycles",
                columns: new[] { "SocietyId", "StartDate", "EndDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Buildings_SocietyId_Name_NameByteLength",
                schema: "dbo",
                table: "Buildings",
                columns: new[] { "SocietyId", "Name", "NameByteLength" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChargeRules_CreatedBy",
                schema: "dbo",
                table: "ChargeRules",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ChargeRules_FlatId_SocietyId",
                schema: "dbo",
                table: "ChargeRules",
                columns: new[] { "FlatId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChargeRules_SocietyId_Category_FlatId_EffectiveFrom",
                schema: "dbo",
                table: "ChargeRules",
                columns: new[] { "SocietyId", "Category", "FlatId", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_DirectoryVisibilities_SocietyId_Subject_PermittedField_AudienceRole_SubjectByteLength_PermittedFieldByteLength_AudienceRoleB~",
                schema: "dbo",
                table: "DirectoryVisibilities",
                columns: new[] { "SocietyId", "Subject", "PermittedField", "AudienceRole", "SubjectByteLength", "PermittedFieldByteLength", "AudienceRoleByteLength" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Documents_SocietyId",
                schema: "dbo",
                table: "Documents",
                column: "SocietyId");

            migrationBuilder.CreateIndex(
                name: "IX_Documents_StorageName_StorageNameByteLength",
                schema: "dbo",
                table: "Documents",
                columns: new[] { "StorageName", "StorageNameByteLength" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Documents_UploadedBy",
                schema: "dbo",
                table: "Documents",
                column: "UploadedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FamilyMembers_ResidentId_Name_Relationship",
                schema: "dbo",
                table: "FamilyMembers",
                columns: new[] { "ResidentId", "Name", "Relationship" });

            migrationBuilder.CreateIndex(
                name: "IX_FamilyMembers_ResidentId_SocietyId",
                schema: "dbo",
                table: "FamilyMembers",
                columns: new[] { "ResidentId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_FamilyMembers_SocietyId",
                schema: "dbo",
                table: "FamilyMembers",
                column: "SocietyId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustmentAllocations_FinancialAdjustmentId_SocietyId",
                schema: "dbo",
                table: "FinancialAdjustmentAllocations",
                columns: new[] { "FinancialAdjustmentId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustmentAllocations_InvoiceId_SocietyId",
                schema: "dbo",
                table: "FinancialAdjustmentAllocations",
                columns: new[] { "InvoiceId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustmentAllocations_InvoiceLineId_SocietyId_InvoiceId",
                schema: "dbo",
                table: "FinancialAdjustmentAllocations",
                columns: new[] { "InvoiceLineId", "SocietyId", "InvoiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustmentAllocations_OriginalAllocationId",
                schema: "dbo",
                table: "FinancialAdjustmentAllocations",
                column: "OriginalAllocationId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustmentAllocations_SocietyId_FinancialAdjustmentId_OriginalAllocationId",
                schema: "dbo",
                table: "FinancialAdjustmentAllocations",
                columns: new[] { "SocietyId", "FinancialAdjustmentId", "OriginalAllocationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustments_CreatedBy",
                schema: "dbo",
                table: "FinancialAdjustments",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustments_OriginalPaymentId",
                schema: "dbo",
                table: "FinancialAdjustments",
                column: "OriginalPaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustments_ReplacementPaymentId",
                schema: "dbo",
                table: "FinancialAdjustments",
                column: "ReplacementPaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustments_SocietyId_OriginalPaymentId",
                schema: "dbo",
                table: "FinancialAdjustments",
                columns: new[] { "SocietyId", "OriginalPaymentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustments_SocietyId_ReplacementPaymentId",
                schema: "dbo",
                table: "FinancialAdjustments",
                columns: new[] { "SocietyId", "ReplacementPaymentId" },
                unique: true,
                filter: "\"ReplacementPaymentId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialSubmissions_ActorId",
                schema: "dbo",
                table: "FinancialSubmissions",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialSubmissions_SocietyId_ActorId_Operation_SubmissionIdentifier_OperationByteLength_SubmissionIdentifierByteLength",
                schema: "dbo",
                table: "FinancialSubmissions",
                columns: new[] { "SocietyId", "ActorId", "Operation", "SubmissionIdentifier", "OperationByteLength", "SubmissionIdentifierByteLength" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Flats_FloorId_Identifier_IdentifierByteLength",
                schema: "dbo",
                table: "Flats",
                columns: new[] { "FloorId", "Identifier", "IdentifierByteLength" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Flats_FloorId_SocietyId",
                schema: "dbo",
                table: "Flats",
                columns: new[] { "FloorId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Flats_SocietyId",
                schema: "dbo",
                table: "Flats",
                column: "SocietyId");

            migrationBuilder.CreateIndex(
                name: "IX_Floors_SocietyId",
                schema: "dbo",
                table: "Floors",
                column: "SocietyId");

            migrationBuilder.CreateIndex(
                name: "IX_Floors_WingId_Name_NameByteLength",
                schema: "dbo",
                table: "Floors",
                columns: new[] { "WingId", "Name", "NameByteLength" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Floors_WingId_SocietyId",
                schema: "dbo",
                table: "Floors",
                columns: new[] { "WingId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLines_InvoiceId_Category_RuleId_CategoryByteLength",
                schema: "dbo",
                table: "InvoiceLines",
                columns: new[] { "InvoiceId", "Category", "RuleId", "CategoryByteLength" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLines_InvoiceId_SocietyId",
                schema: "dbo",
                table: "InvoiceLines",
                columns: new[] { "InvoiceId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLines_RuleId_SocietyId",
                schema: "dbo",
                table: "InvoiceLines",
                columns: new[] { "RuleId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_InvoicePaymentRequests_InvoiceId_SocietyId",
                schema: "dbo",
                table: "InvoicePaymentRequests",
                columns: new[] { "InvoiceId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_InvoicePaymentRequests_SocietyId_InvoiceId",
                schema: "dbo",
                table: "InvoicePaymentRequests",
                columns: new[] { "SocietyId", "InvoiceId" },
                unique: true,
                filter: "\"IsCurrent\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_InvoicePaymentRequests_SocietyId_Reference_ReferenceByteLength",
                schema: "dbo",
                table: "InvoicePaymentRequests",
                columns: new[] { "SocietyId", "Reference", "ReferenceByteLength" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_CreatedBy",
                schema: "dbo",
                table: "Invoices",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_CycleId_SocietyId",
                schema: "dbo",
                table: "Invoices",
                columns: new[] { "CycleId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_FlatId_SocietyId",
                schema: "dbo",
                table: "Invoices",
                columns: new[] { "FlatId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_SocietyId_FlatId_CycleId_InvoiceGroup_InvoiceGroupByteLength",
                schema: "dbo",
                table: "Invoices",
                columns: new[] { "SocietyId", "FlatId", "CycleId", "InvoiceGroup", "InvoiceGroupByteLength" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_SocietyId_IssueDate",
                schema: "dbo",
                table: "Invoices",
                columns: new[] { "SocietyId", "IssueDate" });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationDeliveryFailures_NotificationId_SocietyId",
                schema: "dbo",
                table: "NotificationDeliveryFailures",
                columns: new[] { "NotificationId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationDeliveryFailures_RecipientUserId",
                schema: "dbo",
                table: "NotificationDeliveryFailures",
                column: "RecipientUserId");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationDeliveryFailures_SocietyId_OccurredAt_Id",
                schema: "dbo",
                table: "NotificationDeliveryFailures",
                columns: new[] { "SocietyId", "OccurredAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RecipientUserId_EventType_RelatedInvoiceId_EventTypeByteLength",
                schema: "dbo",
                table: "Notifications",
                columns: new[] { "RecipientUserId", "EventType", "RelatedInvoiceId", "EventTypeByteLength" },
                unique: true,
                filter: "[RelatedInvoiceId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RecipientUserId_EventType_RelatedPaymentId_EventTypeByteLength",
                schema: "dbo",
                table: "Notifications",
                columns: new[] { "RecipientUserId", "EventType", "RelatedPaymentId", "EventTypeByteLength" },
                unique: true,
                filter: "[RelatedPaymentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RelatedInvoiceId_SocietyId",
                schema: "dbo",
                table: "Notifications",
                columns: new[] { "RelatedInvoiceId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RelatedPaymentId_SocietyId",
                schema: "dbo",
                table: "Notifications",
                columns: new[] { "RelatedPaymentId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_SocietyId_RecipientUserId_CreatedAt",
                schema: "dbo",
                table: "Notifications",
                columns: new[] { "SocietyId", "RecipientUserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Occupancies_FlatId_SocietyId",
                schema: "dbo",
                table: "Occupancies",
                columns: new[] { "FlatId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Occupancies_ResidentId_SocietyId",
                schema: "dbo",
                table: "Occupancies",
                columns: new[] { "ResidentId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Occupancies_SocietyId_FlatId_ResidentId_MoveInDate",
                schema: "dbo",
                table: "Occupancies",
                columns: new[] { "SocietyId", "FlatId", "ResidentId", "MoveInDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Ownerships_FlatId_SocietyId",
                schema: "dbo",
                table: "Ownerships",
                columns: new[] { "FlatId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Ownerships_ResidentId_SocietyId",
                schema: "dbo",
                table: "Ownerships",
                columns: new[] { "ResidentId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Ownerships_SocietyId_FlatId_ResidentId_EffectiveFrom",
                schema: "dbo",
                table: "Ownerships",
                columns: new[] { "SocietyId", "FlatId", "ResidentId", "EffectiveFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocations_InvoiceId_SocietyId",
                schema: "dbo",
                table: "PaymentAllocations",
                columns: new[] { "InvoiceId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocations_InvoiceLineId_SocietyId_InvoiceId",
                schema: "dbo",
                table: "PaymentAllocations",
                columns: new[] { "InvoiceLineId", "SocietyId", "InvoiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocations_PaymentId_SocietyId_FlatId",
                schema: "dbo",
                table: "PaymentAllocations",
                columns: new[] { "PaymentId", "SocietyId", "FlatId" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocations_SocietyId_InvoiceLineId_PaymentId",
                schema: "dbo",
                table: "PaymentAllocations",
                columns: new[] { "SocietyId", "InvoiceLineId", "PaymentId" });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_CreatedBy",
                schema: "dbo",
                table: "Payments",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_FlatId_SocietyId",
                schema: "dbo",
                table: "Payments",
                columns: new[] { "FlatId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_SocietyId_ExternalReference_ExternalReferenceByteLength",
                schema: "dbo",
                table: "Payments",
                columns: new[] { "SocietyId", "ExternalReference", "ExternalReferenceByteLength" },
                unique: true,
                filter: "\"ExternalReference\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_SocietyId_FlatId_PaymentDate_Id",
                schema: "dbo",
                table: "Payments",
                columns: new[] { "SocietyId", "FlatId", "PaymentDate", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_PenaltyPolicies_CreatedBy",
                schema: "dbo",
                table: "PenaltyPolicies",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PenaltyPolicies_SocietyId_EffectiveFrom",
                schema: "dbo",
                table: "PenaltyPolicies",
                columns: new[] { "SocietyId", "EffectiveFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PenaltySettlements_InvoiceId_SocietyId",
                schema: "dbo",
                table: "PenaltySettlements",
                columns: new[] { "InvoiceId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_PenaltySettlements_PaymentId_SocietyId",
                schema: "dbo",
                table: "PenaltySettlements",
                columns: new[] { "PaymentId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_PenaltySettlements_SocietyId_InvoiceId_ReversedAt",
                schema: "dbo",
                table: "PenaltySettlements",
                columns: new[] { "SocietyId", "InvoiceId", "ReversedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PenaltySettlements_SocietyId_PaymentId_InvoiceId",
                schema: "dbo",
                table: "PenaltySettlements",
                columns: new[] { "SocietyId", "PaymentId", "InvoiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_RefreshSessions_TokenHash_TokenHashByteLength",
                schema: "dbo",
                table: "RefreshSessions",
                columns: new[] { "TokenHash", "TokenHashByteLength" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefreshSessions_UserId",
                schema: "dbo",
                table: "RefreshSessions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Residents_SocietyId_UserId",
                schema: "dbo",
                table: "Residents",
                columns: new[] { "SocietyId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_Residents_UserId",
                schema: "dbo",
                table: "Residents",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_SocietyId_Role_Resource_Action_ResourceByteLength_ActionByteLength",
                schema: "dbo",
                table: "RolePermissions",
                columns: new[] { "SocietyId", "Role", "Resource", "Action", "ResourceByteLength", "ActionByteLength" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SocietyMemberships_SocietyId_UserId",
                schema: "dbo",
                table: "SocietyMemberships",
                columns: new[] { "SocietyId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SocietyMemberships_UserId",
                schema: "dbo",
                table: "SocietyMemberships",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SocietyRoleAssignments_MembershipId_Role_EffectiveFrom",
                schema: "dbo",
                table: "SocietyRoleAssignments",
                columns: new[] { "MembershipId", "Role", "EffectiveFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Wings_BuildingId_Name_NameByteLength",
                schema: "dbo",
                table: "Wings",
                columns: new[] { "BuildingId", "Name", "NameByteLength" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Wings_BuildingId_SocietyId",
                schema: "dbo",
                table: "Wings",
                columns: new[] { "BuildingId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Wings_SocietyId",
                schema: "dbo",
                table: "Wings",
                column: "SocietyId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdvanceBalances",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AdvanceMovements",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AspNetRoleClaims",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AspNetUserClaims",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AspNetUserLogins",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AspNetUserRoles",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AspNetUserTokens",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AuditEvents",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "DirectoryVisibilities",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Documents",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "FamilyMembers",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "FinancialAdjustmentAllocations",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "FinancialSubmissions",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "InvoicePaymentRequests",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "NotificationDeliveryFailures",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Occupancies",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Ownerships",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "PenaltyPolicies",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "PenaltySettlements",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "RefreshSessions",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "RolePermissions",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "SocietyRoleAssignments",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AspNetRoles",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "FinancialAdjustments",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "PaymentAllocations",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Notifications",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Residents",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "SocietyMemberships",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "InvoiceLines",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Payments",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "ChargeRules",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Invoices",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "BillingCycles",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Flats",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "AspNetUsers",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Floors",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Wings",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Buildings",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Societies",
                schema: "dbo");
        }
    }
}
