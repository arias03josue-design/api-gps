using WebApi.Application.Abstractions.Persistence;
using WebApi.Domain.Coordinates;
using WebApi.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace WebApi.Infrastructure.Persistence.Repositories;

internal sealed class CoordinateRepository(GpsDbContext dbContext) : ICoordinateRepository
{
    public async Task<bool> UpsertAsync(DriverCoordinate coordinate, CancellationToken cancellationToken) =>
        // La asignación del rol y el upsert se comprueban en la misma sentencia.
        // Las fechas se envían como DateTime UTC, igual que las guarda UtcDateTimeOffsetConverter.
        await dbContext.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO "Coordinates" ("UserId", "RouteId", "Coordinate", "CreatedAt", "ReceivedAt")
             SELECT users."Id", {coordinate.RouteId}, {coordinate.Coordinate}, {coordinate.CreatedAt.UtcDateTime}, {coordinate.ReceivedAt.UtcDateTime}
             FROM "Users" AS users
             JOIN "UserRoles" AS roles ON roles."UserId" = users."Id"
             WHERE users."Id" = {coordinate.UserId} AND roles."Role" = {(int)UserRole.CHOFER}
               AND EXISTS (
                   SELECT 1 FROM "Routes" AS routes
                   WHERE routes."UserId" = users."Id" AND routes."RouteId" = {coordinate.RouteId}
               )
             ON CONFLICT ("UserId", "RouteId", "CreatedAt") DO UPDATE SET
                 "Coordinate" = excluded."Coordinate",
                 "ReceivedAt" = excluded."ReceivedAt";
             """,
            cancellationToken) > 0;
}
