using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSociety.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SocietyAccessFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Societies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Address = table.Column<string>(type: "text", nullable: false),
                    FinancialYearDefinition = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Societies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RolePermissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Role = table.Column<string>(type: "text", nullable: false),
                    Resource = table.Column<string>(type: "text", nullable: false),
                    Action = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RolePermissions_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SocietyMemberships",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SocietyMemberships", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SocietyMemberships_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SocietyMemberships_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SocietyRoleAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uuid", nullable: false),
                    Role = table.Column<string>(type: "text", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveUntil = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SocietyRoleAssignments", x => x.Id);
                    table.CheckConstraint("CK_SocietyRoleAssignment_EffectiveDates", "\"EffectiveUntil\" IS NULL OR \"EffectiveUntil\" >= \"EffectiveFrom\"");
                    table.ForeignKey(
                        name: "FK_SocietyRoleAssignments_SocietyMemberships_MembershipId",
                        column: x => x.MembershipId,
                        principalTable: "SocietyMemberships",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_SocietyId_Role_Resource_Action",
                table: "RolePermissions",
                columns: new[] { "SocietyId", "Role", "Resource", "Action" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SocietyMemberships_SocietyId_UserId",
                table: "SocietyMemberships",
                columns: new[] { "SocietyId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SocietyMemberships_UserId",
                table: "SocietyMemberships",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SocietyRoleAssignments_MembershipId_Role_EffectiveFrom",
                table: "SocietyRoleAssignments",
                columns: new[] { "MembershipId", "Role", "EffectiveFrom" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RolePermissions");

            migrationBuilder.DropTable(
                name: "SocietyRoleAssignments");

            migrationBuilder.DropTable(
                name: "SocietyMemberships");

            migrationBuilder.DropTable(
                name: "Societies");
        }
    }
}
