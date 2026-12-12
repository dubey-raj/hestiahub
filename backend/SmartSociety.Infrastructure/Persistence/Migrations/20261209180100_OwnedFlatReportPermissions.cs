using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSociety.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(SocietyDbContext))]
    [Migration("20261209180100_OwnedFlatReportPermissions")]
    public sealed class OwnedFlatReportPermissions : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "RolePermissions"
                WHERE "Role" = 'FlatOwner'
                  AND "Resource" = 'Report'
                  AND "Action" = 'Read';

                INSERT INTO "RolePermissions" ("Id", "SocietyId", "Role", "Resource", "Action")
                SELECT md5(society."Id"::text || 'FlatOwner' || 'MyFlat' || 'Read')::uuid,
                       society."Id", 'FlatOwner', 'MyFlat', 'Read'
                FROM "Societies" AS society
                ON CONFLICT ("SocietyId", "Role", "Resource", "Action") DO NOTHING;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "RolePermissions"
                WHERE "Role" = 'FlatOwner'
                  AND "Resource" = 'MyFlat'
                  AND "Action" = 'Read'
                  AND "Id" = md5("SocietyId"::text || 'FlatOwner' || 'MyFlat' || 'Read')::uuid;

                INSERT INTO "RolePermissions" ("Id", "SocietyId", "Role", "Resource", "Action")
                SELECT md5(society."Id"::text || 'FlatOwner' || 'Report' || 'Read')::uuid,
                       society."Id", 'FlatOwner', 'Report', 'Read'
                FROM "Societies" AS society
                ON CONFLICT ("SocietyId", "Role", "Resource", "Action") DO NOTHING;
                """);
        }
    }
}
