using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSociety.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ResidentEditingStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Residents",
                type: "text",
                nullable: false,
                defaultValue: "Active");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Resident_Status",
                table: "Residents",
                sql: "\"Status\" IN ('Active', 'Inactive')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Resident_Status",
                table: "Residents");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Residents");
        }
    }
}
