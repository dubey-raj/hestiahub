using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSociety.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ResidentsAndDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_Flats_Id_SocietyId",
                table: "Flats",
                columns: new[] { "Id", "SocietyId" });

            migrationBuilder.CreateTable(
                name: "DirectoryVisibilities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Subject = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PermittedField = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    AudienceRole = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DirectoryVisibilities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DirectoryVisibilities_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Documents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    FileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    MediaType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Size = table.Column<long>(type: "bigint", nullable: false),
                    StorageName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    UploadedBy = table.Column<string>(type: "text", nullable: false),
                    UploadedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Documents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Documents_AspNetUsers_UploadedBy",
                        column: x => x.UploadedBy,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Documents_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Residents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<string>(type: "text", nullable: true),
                    FullName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    EmergencyContact = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Residents", x => x.Id);
                    table.UniqueConstraint("AK_Residents_Id_SocietyId", x => new { x.Id, x.SocietyId });
                    table.ForeignKey(
                        name: "FK_Residents_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Residents_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FamilyMembers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ResidentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Relationship = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FamilyMembers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FamilyMembers_Residents_ResidentId_SocietyId",
                        columns: x => new { x.ResidentId, x.SocietyId },
                        principalTable: "Residents",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FamilyMembers_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Occupancies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    FlatId = table.Column<Guid>(type: "uuid", nullable: false),
                    ResidentId = table.Column<Guid>(type: "uuid", nullable: false),
                    OccupantType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    MoveInDate = table.Column<DateOnly>(type: "date", nullable: false),
                    MoveOutDate = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Occupancies", x => x.Id);
                    table.CheckConstraint("CK_Occupancy_MoveDates", "\"MoveOutDate\" IS NULL OR \"MoveOutDate\" >= \"MoveInDate\"");
                    table.ForeignKey(
                        name: "FK_Occupancies_Flats_FlatId_SocietyId",
                        columns: x => new { x.FlatId, x.SocietyId },
                        principalTable: "Flats",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Occupancies_Residents_ResidentId_SocietyId",
                        columns: x => new { x.ResidentId, x.SocietyId },
                        principalTable: "Residents",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Ownerships",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    FlatId = table.Column<Guid>(type: "uuid", nullable: false),
                    ResidentId = table.Column<Guid>(type: "uuid", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveUntil = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ownerships", x => x.Id);
                    table.CheckConstraint("CK_Ownership_EffectiveDates", "\"EffectiveUntil\" IS NULL OR \"EffectiveUntil\" >= \"EffectiveFrom\"");
                    table.ForeignKey(
                        name: "FK_Ownerships_Flats_FlatId_SocietyId",
                        columns: x => new { x.FlatId, x.SocietyId },
                        principalTable: "Flats",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Ownerships_Residents_ResidentId_SocietyId",
                        columns: x => new { x.ResidentId, x.SocietyId },
                        principalTable: "Residents",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DirectoryVisibilities_SocietyId_Subject_PermittedField_Audi~",
                table: "DirectoryVisibilities",
                columns: new[] { "SocietyId", "Subject", "PermittedField", "AudienceRole" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Documents_SocietyId",
                table: "Documents",
                column: "SocietyId");

            migrationBuilder.CreateIndex(
                name: "IX_Documents_StorageName",
                table: "Documents",
                column: "StorageName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Documents_UploadedBy",
                table: "Documents",
                column: "UploadedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FamilyMembers_ResidentId_Name_Relationship",
                table: "FamilyMembers",
                columns: new[] { "ResidentId", "Name", "Relationship" });

            migrationBuilder.CreateIndex(
                name: "IX_FamilyMembers_ResidentId_SocietyId",
                table: "FamilyMembers",
                columns: new[] { "ResidentId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_FamilyMembers_SocietyId",
                table: "FamilyMembers",
                column: "SocietyId");

            migrationBuilder.CreateIndex(
                name: "IX_Occupancies_FlatId_SocietyId",
                table: "Occupancies",
                columns: new[] { "FlatId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Occupancies_ResidentId_SocietyId",
                table: "Occupancies",
                columns: new[] { "ResidentId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Occupancies_SocietyId_FlatId_ResidentId_MoveInDate",
                table: "Occupancies",
                columns: new[] { "SocietyId", "FlatId", "ResidentId", "MoveInDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Ownerships_FlatId_SocietyId",
                table: "Ownerships",
                columns: new[] { "FlatId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Ownerships_ResidentId_SocietyId",
                table: "Ownerships",
                columns: new[] { "ResidentId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Ownerships_SocietyId_FlatId_ResidentId_EffectiveFrom",
                table: "Ownerships",
                columns: new[] { "SocietyId", "FlatId", "ResidentId", "EffectiveFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Residents_SocietyId_UserId",
                table: "Residents",
                columns: new[] { "SocietyId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_Residents_UserId",
                table: "Residents",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DirectoryVisibilities");

            migrationBuilder.DropTable(
                name: "Documents");

            migrationBuilder.DropTable(
                name: "FamilyMembers");

            migrationBuilder.DropTable(
                name: "Occupancies");

            migrationBuilder.DropTable(
                name: "Ownerships");

            migrationBuilder.DropTable(
                name: "Residents");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Flats_Id_SocietyId",
                table: "Flats");
        }
    }
}
