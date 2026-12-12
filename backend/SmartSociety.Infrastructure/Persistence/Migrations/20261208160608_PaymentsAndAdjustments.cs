using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSociety.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PaymentsAndAdjustments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RelatedPaymentId",
                table: "Notifications",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LineCategory",
                table: "InvoiceLines",
                type: "text",
                nullable: false,
                defaultValue: "Original");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_InvoiceLines_Id_SocietyId_InvoiceId",
                table: "InvoiceLines",
                columns: new[] { "Id", "SocietyId", "InvoiceId" });

            migrationBuilder.CreateTable(
                name: "AdvanceBalances",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    FlatId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdvanceBalances", x => x.Id);
                    table.UniqueConstraint("AK_AdvanceBalances_SocietyId_FlatId", x => new { x.SocietyId, x.FlatId });
                    table.CheckConstraint("CK_AdvanceBalance_Amount", "\"Amount\" >= 0");
                    table.ForeignKey(
                        name: "FK_AdvanceBalances_Flats_FlatId_SocietyId",
                        columns: x => new { x.FlatId, x.SocietyId },
                        principalTable: "Flats",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Payments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    FlatId = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    Mode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    PayerReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ExternalReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Status = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false),
                    ReversedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payments", x => x.Id);
                    table.UniqueConstraint("AK_Payments_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.UniqueConstraint("AK_Payments_Id_SocietyId_FlatId", x => new { x.Id, x.SocietyId, x.FlatId });
                    table.CheckConstraint("CK_Payment_Amount", "\"Amount\" > 0");
                    table.CheckConstraint("CK_Payment_Currency", "\"Currency\" = 'INR'");
                    table.CheckConstraint("CK_Payment_Status", "\"Status\" IN ('Recorded', 'Reversed')");
                    table.ForeignKey(
                        name: "FK_Payments_AspNetUsers_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payments_Flats_FlatId_SocietyId",
                        columns: x => new { x.FlatId, x.SocietyId },
                        principalTable: "Flats",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payments_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FinancialAdjustments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    FlatId = table.Column<Guid>(type: "uuid", nullable: false),
                    OriginalPaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReplacementPaymentId = table.Column<Guid>(type: "uuid", nullable: true),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    OriginalSnapshot = table.Column<string>(type: "text", nullable: false),
                    CorrectionSnapshot = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialAdjustments", x => x.Id);
                    table.UniqueConstraint("AK_FinancialAdjustments_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.CheckConstraint("CK_FinancialAdjustment_Replacement", "\"ReplacementPaymentId\" IS NULL OR \"ReplacementPaymentId\" <> \"OriginalPaymentId\"");
                    table.ForeignKey(
                        name: "FK_FinancialAdjustments_AspNetUsers_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialAdjustments_Payments_OriginalPaymentId",
                        column: x => x.OriginalPaymentId,
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialAdjustments_Payments_ReplacementPaymentId",
                        column: x => x.ReplacementPaymentId,
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaymentAllocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    FlatId = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    LineAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Source = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentAllocations", x => x.Id);
                    table.UniqueConstraint("AK_PaymentAllocations_Id_SocietyId_PaymentId", x => new { x.Id, x.SocietyId, x.PaymentId });
                    table.CheckConstraint("CK_PaymentAllocation_Amounts", "\"Amount\" > 0 AND \"Amount\" = \"LineAmount\" + \"TaxAmount\"");
                    table.CheckConstraint("CK_PaymentAllocation_LineAmount", "\"LineAmount\" >= 0");
                    table.CheckConstraint("CK_PaymentAllocation_Source", "\"Source\" IN ('Payment', 'Advance')");
                    table.CheckConstraint("CK_PaymentAllocation_TaxAmount", "\"TaxAmount\" >= 0");
                    table.ForeignKey(
                        name: "FK_PaymentAllocations_InvoiceLines_InvoiceLineId_SocietyId_Inv~",
                        columns: x => new { x.InvoiceLineId, x.SocietyId, x.InvoiceId },
                        principalTable: "InvoiceLines",
                        principalColumns: new[] { "Id", "SocietyId", "InvoiceId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentAllocations_Invoices_InvoiceId_SocietyId",
                        columns: x => new { x.InvoiceId, x.SocietyId },
                        principalTable: "Invoices",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentAllocations_Payments_PaymentId_SocietyId_FlatId",
                        columns: x => new { x.PaymentId, x.SocietyId, x.FlatId },
                        principalTable: "Payments",
                        principalColumns: new[] { "Id", "SocietyId", "FlatId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AdvanceMovements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    FlatId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourcePaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uuid", nullable: true),
                    PaymentAllocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    RunningBalance = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdvanceMovements", x => x.Id);
                    table.CheckConstraint("CK_AdvanceMovement_Amount", "\"Amount\" <> 0");
                    table.CheckConstraint("CK_AdvanceMovement_Kind", "\"Kind\" IN ('Credit', 'Consumption', 'Reversal')");
                    table.CheckConstraint("CK_AdvanceMovement_RunningBalance", "\"RunningBalance\" >= 0");
                    table.ForeignKey(
                        name: "FK_AdvanceMovements_AspNetUsers_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdvanceMovements_PaymentAllocations_PaymentAllocationId_Soc~",
                        columns: x => new { x.PaymentAllocationId, x.SocietyId, x.SourcePaymentId },
                        principalTable: "PaymentAllocations",
                        principalColumns: new[] { "Id", "SocietyId", "PaymentId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdvanceMovements_Payments_SourcePaymentId_SocietyId_FlatId",
                        columns: x => new { x.SourcePaymentId, x.SocietyId, x.FlatId },
                        principalTable: "Payments",
                        principalColumns: new[] { "Id", "SocietyId", "FlatId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FinancialAdjustmentAllocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    FinancialAdjustmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    OriginalAllocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    LineAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialAdjustmentAllocations", x => x.Id);
                    table.CheckConstraint("CK_FinancialAdjustmentAllocation_Amounts", "\"Amount\" < 0 AND \"Amount\" = \"LineAmount\" + \"TaxAmount\" AND \"LineAmount\" <= 0 AND \"TaxAmount\" <= 0");
                    table.CheckConstraint("CK_FinancialAdjustmentAllocation_Reversal", "\"LineAmount\" < 0 OR \"TaxAmount\" < 0");
                    table.ForeignKey(
                        name: "FK_FinancialAdjustmentAllocations_FinancialAdjustments_Financi~",
                        columns: x => new { x.FinancialAdjustmentId, x.SocietyId },
                        principalTable: "FinancialAdjustments",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FinancialAdjustmentAllocations_InvoiceLines_InvoiceLineId_S~",
                        columns: x => new { x.InvoiceLineId, x.SocietyId, x.InvoiceId },
                        principalTable: "InvoiceLines",
                        principalColumns: new[] { "Id", "SocietyId", "InvoiceId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialAdjustmentAllocations_Invoices_InvoiceId_SocietyId",
                        columns: x => new { x.InvoiceId, x.SocietyId },
                        principalTable: "Invoices",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialAdjustmentAllocations_PaymentAllocations_OriginalA~",
                        column: x => x.OriginalAllocationId,
                        principalTable: "PaymentAllocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RecipientUserId_EventType_RelatedPaymentId",
                table: "Notifications",
                columns: new[] { "RecipientUserId", "EventType", "RelatedPaymentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RelatedPaymentId_SocietyId",
                table: "Notifications",
                columns: new[] { "RelatedPaymentId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceBalances_FlatId_SocietyId",
                table: "AdvanceBalances",
                columns: new[] { "FlatId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceMovements_CreatedBy",
                table: "AdvanceMovements",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceMovements_PaymentAllocationId_SocietyId_SourcePaymen~",
                table: "AdvanceMovements",
                columns: new[] { "PaymentAllocationId", "SocietyId", "SourcePaymentId" });

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceMovements_SocietyId_FlatId_SourcePaymentId_CreatedAt",
                table: "AdvanceMovements",
                columns: new[] { "SocietyId", "FlatId", "SourcePaymentId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceMovements_SourcePaymentId_SocietyId_FlatId",
                table: "AdvanceMovements",
                columns: new[] { "SourcePaymentId", "SocietyId", "FlatId" });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustmentAllocations_FinancialAdjustmentId_Societ~",
                table: "FinancialAdjustmentAllocations",
                columns: new[] { "FinancialAdjustmentId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustmentAllocations_InvoiceId_SocietyId",
                table: "FinancialAdjustmentAllocations",
                columns: new[] { "InvoiceId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustmentAllocations_InvoiceLineId_SocietyId_Invo~",
                table: "FinancialAdjustmentAllocations",
                columns: new[] { "InvoiceLineId", "SocietyId", "InvoiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustmentAllocations_OriginalAllocationId",
                table: "FinancialAdjustmentAllocations",
                column: "OriginalAllocationId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustmentAllocations_SocietyId_FinancialAdjustmen~",
                table: "FinancialAdjustmentAllocations",
                columns: new[] { "SocietyId", "FinancialAdjustmentId", "OriginalAllocationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustments_CreatedBy",
                table: "FinancialAdjustments",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustments_OriginalPaymentId",
                table: "FinancialAdjustments",
                column: "OriginalPaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustments_ReplacementPaymentId",
                table: "FinancialAdjustments",
                column: "ReplacementPaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustments_SocietyId_OriginalPaymentId",
                table: "FinancialAdjustments",
                columns: new[] { "SocietyId", "OriginalPaymentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinancialAdjustments_SocietyId_ReplacementPaymentId",
                table: "FinancialAdjustments",
                columns: new[] { "SocietyId", "ReplacementPaymentId" },
                unique: true,
                filter: "\"ReplacementPaymentId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocations_InvoiceId_SocietyId",
                table: "PaymentAllocations",
                columns: new[] { "InvoiceId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocations_InvoiceLineId_SocietyId_InvoiceId",
                table: "PaymentAllocations",
                columns: new[] { "InvoiceLineId", "SocietyId", "InvoiceId" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocations_PaymentId_SocietyId_FlatId",
                table: "PaymentAllocations",
                columns: new[] { "PaymentId", "SocietyId", "FlatId" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocations_SocietyId_InvoiceLineId_PaymentId",
                table: "PaymentAllocations",
                columns: new[] { "SocietyId", "InvoiceLineId", "PaymentId" });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_CreatedBy",
                table: "Payments",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_FlatId_SocietyId",
                table: "Payments",
                columns: new[] { "FlatId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_SocietyId_ExternalReference",
                table: "Payments",
                columns: new[] { "SocietyId", "ExternalReference" },
                unique: true,
                filter: "\"ExternalReference\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_SocietyId_FlatId_PaymentDate_Id",
                table: "Payments",
                columns: new[] { "SocietyId", "FlatId", "PaymentDate", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_Payments_RelatedPaymentId_SocietyId",
                table: "Notifications",
                columns: new[] { "RelatedPaymentId", "SocietyId" },
                principalTable: "Payments",
                principalColumns: new[] { "Id", "SocietyId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql(
                """
                INSERT INTO "RolePermissions" ("Id", "SocietyId", "Role", "Resource", "Action")
                SELECT gen_random_uuid(), societies."Id", grants."Role", grants."Resource", grants."Action"
                FROM "Societies" AS societies
                CROSS JOIN (VALUES
                    ('SocietyAdministrator', 'Payment', 'Read'),
                    ('SocietyAdministrator', 'FlatBalance', 'Read'),
                    ('SocietyAdministrator', 'FinancialAdjustment', 'Read'),
                    ('Treasurer', 'Payment', 'Read'),
                    ('Treasurer', 'Payment', 'Create'),
                    ('Treasurer', 'FlatBalance', 'Read'),
                    ('Treasurer', 'FinancialAdjustment', 'Read'),
                    ('Treasurer', 'FinancialAdjustment', 'Create'),
                    ('FlatOwner', 'Payment', 'Read'),
                    ('FlatOwner', 'FlatBalance', 'Read')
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
                    ('SocietyAdministrator', 'Payment', 'Read'),
                    ('SocietyAdministrator', 'FlatBalance', 'Read'),
                    ('SocietyAdministrator', 'FinancialAdjustment', 'Read'),
                    ('Treasurer', 'Payment', 'Read'),
                    ('Treasurer', 'Payment', 'Create'),
                    ('Treasurer', 'FlatBalance', 'Read'),
                    ('Treasurer', 'FinancialAdjustment', 'Read'),
                    ('Treasurer', 'FinancialAdjustment', 'Create'),
                    ('FlatOwner', 'Payment', 'Read'),
                    ('FlatOwner', 'FlatBalance', 'Read')
                );
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_Payments_RelatedPaymentId_SocietyId",
                table: "Notifications");

            migrationBuilder.DropTable(
                name: "AdvanceBalances");

            migrationBuilder.DropTable(
                name: "AdvanceMovements");

            migrationBuilder.DropTable(
                name: "FinancialAdjustmentAllocations");

            migrationBuilder.DropTable(
                name: "FinancialAdjustments");

            migrationBuilder.DropTable(
                name: "PaymentAllocations");

            migrationBuilder.DropTable(
                name: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_RecipientUserId_EventType_RelatedPaymentId",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_RelatedPaymentId_SocietyId",
                table: "Notifications");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_InvoiceLines_Id_SocietyId_InvoiceId",
                table: "InvoiceLines");

            migrationBuilder.DropColumn(
                name: "RelatedPaymentId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "LineCategory",
                table: "InvoiceLines");
        }
    }
}
