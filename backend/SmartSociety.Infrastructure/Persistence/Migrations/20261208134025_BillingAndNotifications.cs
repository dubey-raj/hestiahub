using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSociety.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BillingAndNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BillingCycles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingCycles", x => x.Id);
                    table.UniqueConstraint("AK_BillingCycles_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.CheckConstraint("CK_BillingCycle_Dates", "\"EndDate\" >= \"StartDate\" AND \"DueDate\" >= \"EndDate\"");
                    table.ForeignKey(
                        name: "FK_BillingCycles_AspNetUsers_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BillingCycles_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChargeRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    FlatId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Basis = table.Column<string>(type: "text", nullable: false),
                    Rate = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    TaxRate = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveUntil = table.Column<DateOnly>(type: "date", nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false)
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
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChargeRules_Flats_FlatId_SocietyId",
                        columns: x => new { x.FlatId, x.SocietyId },
                        principalTable: "Flats",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChargeRules_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Invoices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    FlatId = table.Column<Guid>(type: "uuid", nullable: false),
                    CycleId = table.Column<Guid>(type: "uuid", nullable: false),
                    IssueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    Subtotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invoices", x => x.Id);
                    table.UniqueConstraint("AK_Invoices_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.CheckConstraint("CK_Invoice_Amounts", "\"Subtotal\" >= 0 AND \"TaxTotal\" >= 0 AND \"Total\" >= 0");
                    table.ForeignKey(
                        name: "FK_Invoices_AspNetUsers_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Invoices_BillingCycles_CycleId_SocietyId",
                        columns: x => new { x.CycleId, x.SocietyId },
                        principalTable: "BillingCycles",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Invoices_Flats_FlatId_SocietyId",
                        columns: x => new { x.FlatId, x.SocietyId },
                        principalTable: "Flats",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InvoiceLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    RuleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    RuleName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    RuleVersion = table.Column<int>(type: "integer", nullable: false),
                    Basis = table.Column<string>(type: "text", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitRate = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxRate = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceLines", x => x.Id);
                    table.CheckConstraint("CK_InvoiceLine_Amounts", "\"Amount\" >= 0 AND \"TaxAmount\" >= 0 AND \"Quantity\" >= 0");
                    table.ForeignKey(
                        name: "FK_InvoiceLines_ChargeRules_RuleId_SocietyId",
                        columns: x => new { x.RuleId, x.SocietyId },
                        principalTable: "ChargeRules",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InvoiceLines_Invoices_InvoiceId_SocietyId",
                        columns: x => new { x.InvoiceId, x.SocietyId },
                        principalTable: "Invoices",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Notifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientUserId = table.Column<string>(type: "text", nullable: false),
                    EventType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    RelatedInvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Channel = table.Column<string>(type: "text", nullable: false),
                    DeliveryState = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReadAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.Id);
                    table.UniqueConstraint("AK_Notifications_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.ForeignKey(
                        name: "FK_Notifications_AspNetUsers_RecipientUserId",
                        column: x => x.RecipientUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Notifications_Invoices_RelatedInvoiceId_SocietyId",
                        columns: x => new { x.RelatedInvoiceId, x.SocietyId },
                        principalTable: "Invoices",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Notifications_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BillingCycles_CreatedBy",
                table: "BillingCycles",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_BillingCycles_SocietyId_Name",
                table: "BillingCycles",
                columns: new[] { "SocietyId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingCycles_SocietyId_StartDate_EndDate",
                table: "BillingCycles",
                columns: new[] { "SocietyId", "StartDate", "EndDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChargeRules_CreatedBy",
                table: "ChargeRules",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ChargeRules_FlatId_SocietyId",
                table: "ChargeRules",
                columns: new[] { "FlatId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChargeRules_SocietyId_Category_FlatId_EffectiveFrom",
                table: "ChargeRules",
                columns: new[] { "SocietyId", "Category", "FlatId", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLines_InvoiceId_Category_RuleId",
                table: "InvoiceLines",
                columns: new[] { "InvoiceId", "Category", "RuleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLines_InvoiceId_SocietyId",
                table: "InvoiceLines",
                columns: new[] { "InvoiceId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLines_RuleId_SocietyId",
                table: "InvoiceLines",
                columns: new[] { "RuleId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_CreatedBy",
                table: "Invoices",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_CycleId_SocietyId",
                table: "Invoices",
                columns: new[] { "CycleId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_FlatId_SocietyId",
                table: "Invoices",
                columns: new[] { "FlatId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_SocietyId_FlatId_CycleId",
                table: "Invoices",
                columns: new[] { "SocietyId", "FlatId", "CycleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_SocietyId_IssueDate",
                table: "Invoices",
                columns: new[] { "SocietyId", "IssueDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RecipientUserId_EventType_RelatedInvoiceId",
                table: "Notifications",
                columns: new[] { "RecipientUserId", "EventType", "RelatedInvoiceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RelatedInvoiceId_SocietyId",
                table: "Notifications",
                columns: new[] { "RelatedInvoiceId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_SocietyId_RecipientUserId_CreatedAt",
                table: "Notifications",
                columns: new[] { "SocietyId", "RecipientUserId", "CreatedAt" });

            migrationBuilder.Sql(
                """
                INSERT INTO "RolePermissions" ("Id", "SocietyId", "Role", "Resource", "Action")
                SELECT gen_random_uuid(), societies."Id", grants."Role", grants."Resource", grants."Action"
                FROM "Societies" AS societies
                CROSS JOIN (VALUES
                    ('SocietyAdministrator', 'ChargeRule', 'Read'),
                    ('SocietyAdministrator', 'ChargeRule', 'Create'),
                    ('SocietyAdministrator', 'BillingCycle', 'Read'),
                    ('SocietyAdministrator', 'BillingCycle', 'Create'),
                    ('SocietyAdministrator', 'Invoice', 'Read'),
                    ('SocietyAdministrator', 'Invoice', 'Create'),
                    ('SocietyAdministrator', 'Notification', 'Read'),
                    ('Treasurer', 'ChargeRule', 'Read'),
                    ('Treasurer', 'ChargeRule', 'Create'),
                    ('Treasurer', 'BillingCycle', 'Read'),
                    ('Treasurer', 'BillingCycle', 'Create'),
                    ('Treasurer', 'Invoice', 'Read'),
                    ('Treasurer', 'Invoice', 'Create'),
                    ('Treasurer', 'Notification', 'Read'),
                    ('FlatOwner', 'Invoice', 'Read'),
                    ('FlatOwner', 'Notification', 'Read'),
                    ('Tenant', 'Notification', 'Read'),
                    ('CommitteeMember', 'Notification', 'Read'),
                    ('MaintenanceStaff', 'Notification', 'Read')
                ) AS grants("Role", "Resource", "Action")
                ON CONFLICT ("SocietyId", "Role", "Resource", "Action") DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DELETE FROM "RolePermissions"
                WHERE ("Role", "Resource", "Action") IN (
                    ('SocietyAdministrator', 'ChargeRule', 'Read'),
                    ('SocietyAdministrator', 'ChargeRule', 'Create'),
                    ('SocietyAdministrator', 'BillingCycle', 'Read'),
                    ('SocietyAdministrator', 'BillingCycle', 'Create'),
                    ('SocietyAdministrator', 'Invoice', 'Read'),
                    ('SocietyAdministrator', 'Invoice', 'Create'),
                    ('SocietyAdministrator', 'Notification', 'Read'),
                    ('Treasurer', 'ChargeRule', 'Read'),
                    ('Treasurer', 'ChargeRule', 'Create'),
                    ('Treasurer', 'BillingCycle', 'Read'),
                    ('Treasurer', 'BillingCycle', 'Create'),
                    ('Treasurer', 'Invoice', 'Read'),
                    ('Treasurer', 'Invoice', 'Create'),
                    ('Treasurer', 'Notification', 'Read'),
                    ('FlatOwner', 'Invoice', 'Read'),
                    ('FlatOwner', 'Notification', 'Read'),
                    ('Tenant', 'Notification', 'Read'),
                    ('CommitteeMember', 'Notification', 'Read'),
                    ('MaintenanceStaff', 'Notification', 'Read')
                );
                """);

            migrationBuilder.DropTable(
                name: "InvoiceLines");

            migrationBuilder.DropTable(
                name: "Notifications");

            migrationBuilder.DropTable(
                name: "ChargeRules");

            migrationBuilder.DropTable(
                name: "Invoices");

            migrationBuilder.DropTable(
                name: "BillingCycles");
        }
    }
}
