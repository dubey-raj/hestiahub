using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSociety.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase9ReportsAndEmailFailures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NotificationDeliveryFailures",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    NotificationId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientUserId = table.Column<string>(type: "text", nullable: false),
                    EventType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationDeliveryFailures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NotificationDeliveryFailures_AspNetUsers_RecipientUserId",
                        column: x => x.RecipientUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NotificationDeliveryFailures_Notifications_NotificationId_S~",
                        columns: x => new { x.NotificationId, x.SocietyId },
                        principalTable: "Notifications",
                        principalColumns: new[] { "Id", "SocietyId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_NotificationDeliveryFailures_Societies_SocietyId",
                        column: x => x.SocietyId,
                        principalTable: "Societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationDeliveryFailures_NotificationId_SocietyId",
                table: "NotificationDeliveryFailures",
                columns: new[] { "NotificationId", "SocietyId" });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationDeliveryFailures_RecipientUserId",
                table: "NotificationDeliveryFailures",
                column: "RecipientUserId");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationDeliveryFailures_SocietyId_OccurredAt_Id",
                table: "NotificationDeliveryFailures",
                columns: new[] { "SocietyId", "OccurredAt", "Id" });

            migrationBuilder.Sql("""
                INSERT INTO "RolePermissions" ("Id", "SocietyId", "Role", "Resource", "Action")
                SELECT md5(society."Id"::text || grants."Role" || grants."Resource" || grants."Action")::uuid,
                       society."Id", grants."Role", grants."Resource", grants."Action"
                FROM "Societies" AS society
                CROSS JOIN (VALUES
                    ('SocietyAdministrator', 'NotificationDeliveryFailure', 'Read'),
                    ('SocietyAdministrator', 'Dashboard', 'Read'),
                    ('SocietyAdministrator', 'Report', 'Read'),
                    ('Treasurer', 'Dashboard', 'Read'),
                    ('Treasurer', 'Report', 'Read'),
                    ('FlatOwner', 'Dashboard', 'Read'),
                    ('FlatOwner', 'Report', 'Read')
                ) AS grants("Role", "Resource", "Action")
                ON CONFLICT ("SocietyId", "Role", "Resource", "Action") DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "RolePermissions"
                WHERE ("Role", "Resource", "Action") IN (
                    ('SocietyAdministrator', 'NotificationDeliveryFailure', 'Read'),
                    ('SocietyAdministrator', 'Dashboard', 'Read'),
                    ('SocietyAdministrator', 'Report', 'Read'),
                    ('Treasurer', 'Dashboard', 'Read'),
                    ('Treasurer', 'Report', 'Read'),
                    ('FlatOwner', 'Dashboard', 'Read'),
                    ('FlatOwner', 'Report', 'Read')
                )
                AND "Id" = md5("SocietyId"::text || "Role" || "Resource" || "Action")::uuid;
                """);

            migrationBuilder.DropTable(
                name: "NotificationDeliveryFailures");
        }
    }
}
