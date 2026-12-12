using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSociety.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MembershipStatusRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_SocietyMembership_Status",
                table: "SocietyMemberships",
                sql: "\"Status\" IN ('Active', 'Suspended', 'Ended')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_SocietyMembership_Status",
                table: "SocietyMemberships");
        }
    }
}
