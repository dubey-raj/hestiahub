using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSociety.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ResidentPermissionBackfill : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO "RolePermissions" ("Id", "SocietyId", "Role", "Resource", "Action")
                SELECT md5(s."Id"::text || 'SocietyAdministrator' || p.resource || p.action)::uuid,
                       s."Id", 'SocietyAdministrator', p.resource, p.action
                FROM "Societies" AS s
                CROSS JOIN (VALUES
                    ('Resident', 'Read'), ('Resident', 'Create'), ('Resident', 'Update'),
                    ('FamilyMember', 'Read'), ('FamilyMember', 'Create'),
                    ('Ownership', 'Read'), ('Ownership', 'Create'),
                    ('Occupancy', 'Read'), ('Occupancy', 'Create'),
                    ('DirectoryVisibility', 'Read'), ('DirectoryVisibility', 'Update'),
                    ('Document', 'Read'), ('Document', 'Create')) AS p(resource, action)
                WHERE NOT EXISTS (
                    SELECT 1
                    FROM "RolePermissions" AS existing
                    WHERE existing."SocietyId" = s."Id"
                      AND existing."Role" = 'SocietyAdministrator'
                      AND existing."Resource" = p.resource
                      AND existing."Action" = p.action);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "RolePermissions" AS permission
                USING "Societies" AS society,
                      (VALUES
                    ('Resident', 'Read'), ('Resident', 'Create'), ('Resident', 'Update'),
                    ('FamilyMember', 'Read'), ('FamilyMember', 'Create'),
                    ('Ownership', 'Read'), ('Ownership', 'Create'),
                    ('Occupancy', 'Read'), ('Occupancy', 'Create'),
                    ('DirectoryVisibility', 'Read'), ('DirectoryVisibility', 'Update'),
                    ('Document', 'Read'), ('Document', 'Create')) AS p(resource, action)
                WHERE permission."SocietyId" = society."Id"
                  AND permission."Role" = 'SocietyAdministrator'
                  AND permission."Resource" = p.resource
                  AND permission."Action" = p.action
                  AND permission."Id" =
                    md5(society."Id"::text || 'SocietyAdministrator' || p.resource || p.action)::uuid;
                """);
        }
    }
}
