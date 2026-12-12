using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSociety.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SocietyPremises : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Buildings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Buildings", x => x.Id);
                    table.UniqueConstraint("AK_Buildings_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.ForeignKey(
                        name: "FK_Buildings_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Wings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    BuildingId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Wings", x => x.Id);
                    table.UniqueConstraint("AK_Wings_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.ForeignKey(
                        name: "FK_Wings_Buildings_BuildingId_SocietyId",
                        columns: x => new { x.BuildingId, x.SocietyId },
                        principalTable: "Buildings",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Wings_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Floors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    WingId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Floors", x => x.Id);
                    table.UniqueConstraint("AK_Floors_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.ForeignKey(
                        name: "FK_Floors_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Floors_Wings_WingId_SocietyId",
                        columns: x => new { x.WingId, x.SocietyId },
                        principalTable: "Wings",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Flats",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    FloorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Identifier = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Area = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    OccupancyStatus = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Flats", x => x.Id);
                    table.CheckConstraint("CK_Flat_Area", "\"Area\" > 0");
                    table.CheckConstraint("CK_Flat_OccupancyStatus", "\"OccupancyStatus\" IN ('Vacant', 'OwnerOccupied', 'TenantOccupied')");
                    table.ForeignKey(
                        name: "FK_Flats_Floors_FloorId_SocietyId",
                        columns: x => new { x.FloorId, x.SocietyId },
                        principalTable: "Floors",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Flats_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_SocietyRoleAssignment_Role",
                table: "SocietyRoleAssignments",
                sql: "\"Role\" IN ('SocietyAdministrator', 'Treasurer', 'CommitteeMember', 'FlatOwner', 'Tenant', 'MaintenanceStaff')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_RolePermission_Role",
                table: "RolePermissions",
                sql: "\"Role\" IN ('SocietyAdministrator', 'Treasurer', 'CommitteeMember', 'FlatOwner', 'Tenant', 'MaintenanceStaff')");

            migrationBuilder.CreateIndex(
                name: "IX_Buildings_SocietyId_Name",
                table: "Buildings",
                columns: new[] { "SocietyId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Flats_FloorId_Identifier",
                table: "Flats",
                columns: new[] { "FloorId", "Identifier" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Flats_FloorId_SocietyId",
                table: "Flats",
                columns: new[] { "FloorId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Flats_SocietyId",
                table: "Flats",
                column: "SocietyId");

            migrationBuilder.CreateIndex(
                name: "IX_Floors_SocietyId",
                table: "Floors",
                column: "SocietyId");

            migrationBuilder.CreateIndex(
                name: "IX_Floors_WingId_Name",
                table: "Floors",
                columns: new[] { "WingId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Floors_WingId_SocietyId",
                table: "Floors",
                columns: new[] { "WingId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Wings_BuildingId_Name",
                table: "Wings",
                columns: new[] { "BuildingId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Wings_BuildingId_SocietyId",
                table: "Wings",
                columns: new[] { "BuildingId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Wings_SocietyId",
                table: "Wings",
                column: "SocietyId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Flats");

            migrationBuilder.DropTable(
                name: "Floors");

            migrationBuilder.DropTable(
                name: "Wings");

            migrationBuilder.DropTable(
                name: "Buildings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SocietyRoleAssignment_Role",
                table: "SocietyRoleAssignments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_RolePermission_Role",
                table: "RolePermissions");
        }
    }
}
