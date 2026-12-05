using Microsoft.EntityFrameworkCore.Migrations;

namespace WebApi.Infrastructure.Persistence.Migrations;

public partial class OneRolePerAccount : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Conserva las asignaciones anteriores y mantiene el rol de menor privilegio en cuentas con varios roles.
        migrationBuilder.Sql("""
            CREATE TABLE "LegacyMultipleUserRoles" ("UserId" TEXT NOT NULL, "Role" INTEGER NOT NULL);
            INSERT INTO "LegacyMultipleUserRoles" ("UserId", "Role")
            SELECT "UserId", "Role" FROM "UserRoles"
            WHERE "UserId" IN (SELECT "UserId" FROM "UserRoles" GROUP BY "UserId" HAVING COUNT(*) > 1);
            DELETE FROM "UserRoles" AS current
            WHERE current."Role" < (SELECT MAX(other."Role") FROM "LegacyMultipleUserRoles" AS other
                                     WHERE other."UserId" = current."UserId");
            """);
        migrationBuilder.CreateIndex(name: "IX_UserRoles_UserId", table: "UserRoles", column: "UserId", unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_UserRoles_UserId", table: "UserRoles");
        migrationBuilder.Sql("""
            INSERT OR IGNORE INTO "UserRoles" ("UserId", "Role")
            SELECT archived."UserId", archived."Role" FROM "LegacyMultipleUserRoles" AS archived
            JOIN "Users" AS users ON users."Id" = archived."UserId";
            DROP TABLE "LegacyMultipleUserRoles";
            """);
    }
}
