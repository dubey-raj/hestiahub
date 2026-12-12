using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSociety.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RuntimePenalty : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PenaltyPolicies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    MonthlyAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxRate = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveUntil = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: false)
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
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PenaltyPolicies_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PenaltySettlements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    SettlementDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Source = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReversedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PenaltySettlements", x => x.Id);
                    table.UniqueConstraint("AK_PenaltySettlements_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.CheckConstraint("CK_PenaltySettlement_Amounts", "\"Amount\" >= 0 AND \"TaxAmount\" >= 0 AND \"Amount\" + \"TaxAmount\" > 0");
                    table.ForeignKey(
                        name: "FK_PenaltySettlements_Invoices_InvoiceId_SocietyId",
                        columns: x => new { x.InvoiceId, x.SocietyId },
                        principalTable: "Invoices",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PenaltySettlements_Payments_PaymentId_SocietyId",
                        columns: x => new { x.PaymentId, x.SocietyId },
                        principalTable: "Payments",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PenaltySettlements_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PenaltyPolicies_CreatedBy",
                table: "PenaltyPolicies",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PenaltyPolicies_SocietyId_EffectiveFrom",
                table: "PenaltyPolicies",
                columns: new[] { "SocietyId", "EffectiveFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PenaltySettlements_InvoiceId_SocietyId",
                table: "PenaltySettlements",
                columns: new[] { "InvoiceId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_PenaltySettlements_PaymentId_SocietyId",
                table: "PenaltySettlements",
                columns: new[] { "PaymentId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_PenaltySettlements_SocietyId_InvoiceId_ReversedAt",
                table: "PenaltySettlements",
                columns: new[] { "SocietyId", "InvoiceId", "ReversedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PenaltySettlements_SocietyId_PaymentId_InvoiceId",
                table: "PenaltySettlements",
                columns: new[] { "SocietyId", "PaymentId", "InvoiceId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PenaltyPolicies");

            migrationBuilder.DropTable(
                name: "PenaltySettlements");
        }
    }
}
