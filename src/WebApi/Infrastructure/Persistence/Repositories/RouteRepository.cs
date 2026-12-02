using WebApi.Application.Abstractions.Persistence;
using WebApi.Domain.Routes;
using WebApi.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace WebApi.Infrastructure.Persistence.Repositories;

internal sealed class RouteRepository(GpsDbContext dbContext) : IRouteRepository
{
    public async Task<bool> UpsertAsync(DriverRoute route, CancellationToken cancellationToken) =>
        // La asignación del rol y el upsert se comprueban en la misma sentencia.
        await dbContext.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO "Routes" ("UserId", "RouteId", "Status", "UpdatedAt")
             SELECT users."Id", {route.RouteId}, {route.Status.ToString()}, {route.UpdatedAt.UtcDateTime}
             FROM "Users" AS users
             JOIN "UserRoles" AS roles ON roles."UserId" = users."Id"
             WHERE users."Id" = {route.UserId} AND roles."Role" = {(int)UserRole.CHOFER}
             ON CONFLICT ("UserId", "RouteId") DO UPDATE SET
                 "Status" = excluded."Status",
                 "UpdatedAt" = excluded."UpdatedAt";
             """,
            cancellationToken) > 0;
}
