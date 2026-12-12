using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSociety.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BillingGroupsAndChargeApplicability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Invoices_SocietyId_FlatId_CycleId",
                table: "Invoices");

            migrationBuilder.AddColumn<string>(
                name: "InvoiceGroup",
                table: "Invoices",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "Maintenance");

            migrationBuilder.AddColumn<int>(
                name: "ParkingCount",
                table: "Flats",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Applicability",
                table: "ChargeRules",
                type: "text",
                nullable: false,
                defaultValue: "All");

            migrationBuilder.AddColumn<string>(
                name: "InvoiceGroup",
                table: "ChargeRules",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "Maintenance");

            migrationBuilder.AddColumn<string>(
                name: "QuantitySource",
                table: "ChargeRules",
                type: "text",
                nullable: false,
                defaultValue: "Fixed");

            migrationBuilder.Sql(
                """UPDATE "ChargeRules" SET "QuantitySource" = 'FlatArea' WHERE "Basis" = 'Area';""");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_SocietyId_FlatId_CycleId_InvoiceGroup",
                table: "Invoices",
                columns: new[] { "SocietyId", "FlatId", "CycleId", "InvoiceGroup" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Flat_ParkingCount",
                table: "Flats",
                sql: "\"ParkingCount\" >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Invoices_SocietyId_FlatId_CycleId_InvoiceGroup",
                table: "Invoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Flat_ParkingCount",
                table: "Flats");

            migrationBuilder.DropColumn(
                name: "InvoiceGroup",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "ParkingCount",
                table: "Flats");

            migrationBuilder.DropColumn(
                name: "Applicability",
                table: "ChargeRules");

            migrationBuilder.DropColumn(
                name: "InvoiceGroup",
                table: "ChargeRules");

            migrationBuilder.DropColumn(
                name: "QuantitySource",
                table: "ChargeRules");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_SocietyId_FlatId_CycleId",
                table: "Invoices",
                columns: new[] { "SocietyId", "FlatId", "CycleId" },
                unique: true);
        }
    }
}
