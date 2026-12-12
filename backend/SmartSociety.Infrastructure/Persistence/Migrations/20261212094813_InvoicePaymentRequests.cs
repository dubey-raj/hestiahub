using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSociety.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InvoicePaymentRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InvoicePaymentRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reference = table.Column<string>(type: "character varying(35)", maxLength: 35, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    RecipientVpa = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    IsCurrent = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SupersededAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoicePaymentRequests", x => x.Id);
                    table.UniqueConstraint("AK_InvoicePaymentRequests_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.CheckConstraint("CK_InvoicePaymentRequest_Amount", "\"Amount\" > 0");
                    table.CheckConstraint("CK_InvoicePaymentRequest_Currency", "\"Currency\" = 'INR'");
                    table.CheckConstraint("CK_InvoicePaymentRequest_Superseded", "\"IsCurrent\" = TRUE OR \"SupersededAt\" IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_InvoicePaymentRequests_Invoices_InvoiceId_SocietyId",
                        columns: x => new { x.InvoiceId, x.SocietyId },
                        principalTable: "Invoices",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InvoicePaymentRequests_InvoiceId_SocietyId",
                table: "InvoicePaymentRequests",
                columns: new[] { "InvoiceId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_InvoicePaymentRequests_SocietyId_InvoiceId",
                table: "InvoicePaymentRequests",
                columns: new[] { "SocietyId", "InvoiceId" },
                unique: true,
                filter: "\"IsCurrent\" = TRUE");

            migrationBuilder.CreateIndex(
                name: "IX_InvoicePaymentRequests_SocietyId_Reference",
                table: "InvoicePaymentRequests",
                columns: new[] { "SocietyId", "Reference" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InvoicePaymentRequests");
        }
    }
}
