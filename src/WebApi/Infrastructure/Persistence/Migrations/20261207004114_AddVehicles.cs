using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebApi.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddVehicles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Vehicles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Marca = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Modelo = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Anio = table.Column<int>(type: "INTEGER", nullable: false),
                    Chapa = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vehicles", x => x.Id);
                });

            // Una columna opcional admite la referencia inline sin reconstruir Routes en SQLite.
            migrationBuilder.Sql(
                """
                ALTER TABLE "Routes" ADD COLUMN "VehicleId" TEXT
                    CONSTRAINT "FK_Routes_Vehicles_VehicleId" REFERENCES "Vehicles" ("Id");
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Routes_VehicleId",
                table: "Routes",
                column: "VehicleId",
                unique: true,
                filter: "\"VehicleId\" IS NOT NULL AND \"Status\" = 'Activo'");

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_Chapa",
                table: "Vehicles",
                column: "Chapa",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Routes_VehicleId",
                table: "Routes");

            migrationBuilder.Sql("""ALTER TABLE "Routes" DROP COLUMN "VehicleId";""");

            migrationBuilder.DropTable(
                name: "Vehicles");
        }
    }
}
