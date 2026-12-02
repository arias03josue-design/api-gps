using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebApi.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LinkGpsHistoryToDrivers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(name: "Routes", newName: "LegacyRoutes");
            migrationBuilder.RenameTable(name: "Coordinates", newName: "LegacyCoordinates");

            migrationBuilder.CreateTable(
                name: "Routes",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RouteId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Routes", row => row.Id);
                    table.ForeignKey("FK_Routes_Users_UserId", row => row.UserId, "Users", "Id");
                });

            migrationBuilder.CreateTable(
                name: "Coordinates",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RouteId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Coordinate = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Coordinates", row => row.Id);
                    table.ForeignKey("FK_Coordinates_Users_UserId", row => row.UserId, "Users", "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Routes_UserId_RouteId",
                table: "Routes",
                columns: new[] { "UserId", "RouteId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Coordinates_UserId_RouteId_CreatedAt",
                table: "Coordinates",
                columns: new[] { "UserId", "RouteId", "CreatedAt" },
                unique: true);

            // El rol CHOFER tiene el valor 2 en este esquema. Los duplicados de un UUID normalizado
            // se ordenan para vincular el más reciente y preservar las demás filas en el histórico.
            migrationBuilder.Sql(
                """
                INSERT INTO "Routes" ("Id", "UserId", "RouteId", "Status", "UpdatedAt")
                SELECT legacy."Id", roles."UserId", legacy."RouteId", legacy."Status", legacy."UpdatedAt"
                FROM "LegacyRoutes" AS legacy
                JOIN "UserRoles" AS roles ON roles."UserId" = UPPER(TRIM(legacy."Client"))
                WHERE roles."Role" = 2
                ORDER BY legacy."UpdatedAt" DESC, legacy."Id" DESC
                ON CONFLICT ("UserId", "RouteId") DO NOTHING;

                INSERT INTO "Coordinates" ("Id", "UserId", "RouteId", "Coordinate", "CreatedAt", "ReceivedAt")
                SELECT legacy."Id", roles."UserId", legacy."RouteId", legacy."Coordinate", legacy."CreatedAt", legacy."ReceivedAt"
                FROM "LegacyCoordinates" AS legacy
                JOIN "UserRoles" AS roles ON roles."UserId" = UPPER(TRIM(legacy."Client"))
                WHERE roles."Role" = 2
                ORDER BY legacy."ReceivedAt" DESC, legacy."Id" DESC
                ON CONFLICT ("UserId", "RouteId", "CreatedAt") DO NOTHING;

                DELETE FROM "LegacyRoutes" WHERE "Id" IN (SELECT "Id" FROM "Routes");
                DELETE FROM "LegacyCoordinates" WHERE "Id" IN (SELECT "Id" FROM "Coordinates");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // El INSERT falla si el esquema anterior no puede representar ambas filas con la misma
            // clave. La transacción conserva los datos para resolver ese caso antes de reintentar.
            migrationBuilder.Sql(
                """
                INSERT INTO "LegacyRoutes" ("Client", "RouteId", "Status", "UpdatedAt")
                SELECT LOWER("UserId"), "RouteId", "Status", "UpdatedAt" FROM "Routes";

                INSERT INTO "LegacyCoordinates" ("Client", "RouteId", "Coordinate", "CreatedAt", "ReceivedAt")
                SELECT LOWER("UserId"), "RouteId", "Coordinate", "CreatedAt", "ReceivedAt" FROM "Coordinates";
                """);

            migrationBuilder.DropTable(name: "Coordinates");
            migrationBuilder.DropTable(name: "Routes");

            migrationBuilder.RenameTable(name: "LegacyRoutes", newName: "Routes");
            migrationBuilder.RenameTable(name: "LegacyCoordinates", newName: "Coordinates");
        }
    }
}
