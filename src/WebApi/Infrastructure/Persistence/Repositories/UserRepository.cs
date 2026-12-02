using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WebApi.Application.Abstractions.Persistence;
using WebApi.Application.Users;
using WebApi.Domain.Users;

namespace WebApi.Infrastructure.Persistence.Repositories;

internal sealed class UserRepository(GpsDbContext dbContext) : IUserRepository
{
    private static readonly Expression<Func<UserAccount, UserProfile>> ProfileProjection = user =>
        new UserProfile(user.Id, user.Username,
            user.RoleAssignments.OrderBy(assignment => assignment.Role).Select(assignment => assignment.Role).ToArray());

    public Task<UserProfile[]> ListAsync(CancellationToken cancellationToken) =>
        dbContext.Users.OrderBy(user => user.NormalizedUsername)
            .Select(ProfileProjection)
            .ToArrayAsync(cancellationToken);

    public Task<UserProfile?> GetProfileAsync(Guid id, Guid? version, CancellationToken cancellationToken) =>
        dbContext.Users.Where(user => user.Id == id && (version == null || user.Version == version))
            .Select(ProfileProjection)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<UserAccount?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Users.SingleOrDefaultAsync(user => user.Id == id, cancellationToken);

    public Task<UserAccount?> FindByUsernameAsync(string normalizedUsername, CancellationToken cancellationToken) =>
        dbContext.Users.AsNoTracking()
            .SingleOrDefaultAsync(user => user.NormalizedUsername == normalizedUsername, cancellationToken);

    public Task<UserWriteResult> AddAsync(UserAccount user, CancellationToken cancellationToken)
    {
        dbContext.Users.Add(user);
        return SaveAsync(cancellationToken);
    }

    public async Task<UserWriteResult> SaveAsync(CancellationToken cancellationToken)
    {
        const int sqliteUniqueConstraint = 2067;
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return UserWriteResult.Saved;
        }
        catch (DbUpdateConcurrencyException)
        {
            return UserWriteResult.ConcurrentUpdate;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqliteException { SqliteExtendedErrorCode: sqliteUniqueConstraint })
        {
            return UserWriteResult.DuplicateUsername;
        }
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        await dbContext.Users.Where(user => user.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    public async Task<bool> AddRolesAsync(Guid id, UserRole[] roles, CancellationToken cancellationToken)
    {
        var roleIds = JsonSerializer.Serialize(roles.Select(role => (int)role));
        // Una sola escritura agrega todos los roles y permite reintentos sin duplicar asignaciones.
        var inserted = await dbContext.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO "UserRoles" ("UserId", "Role")
             SELECT "Users"."Id", requested.value
             FROM "Users" CROSS JOIN json_each({roleIds}) AS requested
             WHERE "Users"."Id" = {id}
             ON CONFLICT ("UserId", "Role") DO NOTHING
             """,
            cancellationToken);

        return inserted > 0 || await dbContext.Users.AnyAsync(user => user.Id == id, cancellationToken);
    }
}
