using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSociety.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TreasurerFlatReadBackfill : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO "RolePermissions" ("Id", "SocietyId", "Role", "Resource", "Action")
                SELECT md5(society."Id"::text || 'Treasurer' || 'Flat' || 'Read')::uuid,
                       society."Id", 'Treasurer', 'Flat', 'Read'
                FROM "Societies" AS society
                ON CONFLICT ("SocietyId", "Role", "Resource", "Action") DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "RolePermissions"
                WHERE "Role" = 'Treasurer'
                  AND "Resource" = 'Flat'
                  AND "Action" = 'Read'
                  AND "Id" = md5("SocietyId"::text || 'Treasurer' || 'Flat' || 'Read')::uuid;
                """);
        }
    }
}
