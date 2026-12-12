using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSociety.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SharedParkingApplicability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "UsesSharedParking",
                table: "Flats",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql(
                """UPDATE "Flats" SET "UsesSharedParking" = TRUE WHERE "ParkingCount" > 0;""");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Flat_SharedParkingAllocation",
                table: "Flats",
                sql: "(\"UsesSharedParking\" = TRUE AND \"ParkingCount\" > 0) OR (\"UsesSharedParking\" = FALSE AND \"ParkingCount\" = 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Flat_SharedParkingAllocation",
                table: "Flats");

            migrationBuilder.DropColumn(
                name: "UsesSharedParking",
                table: "Flats");
        }
    }
}
