using System.Linq.Expressions;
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

    public async Task<UserWriteResult> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await dbContext.Users
            .Where(user => user.Id == id &&
                !dbContext.Routes.Any(route => route.UserId == user.Id) &&
                !dbContext.Coordinates.Any(coordinate => coordinate.UserId == user.Id))
            .ExecuteDeleteAsync(cancellationToken);
        if (deleted > 0)
        {
            return UserWriteResult.Saved;
        }

        return await dbContext.Users.AnyAsync(user => user.Id == id, cancellationToken)
            ? UserWriteResult.HasGpsHistory
            : UserWriteResult.NotFound;
    }

    public Task<bool> HasRoleAsync(Guid id, UserRole role, CancellationToken cancellationToken) =>
        dbContext.Users.AnyAsync(user => user.Id == id &&
            user.RoleAssignments.Any(assignment => assignment.Role == role), cancellationToken);

    public async Task<UserWriteResult> SetRoleAsync(Guid id, UserRole role, bool replace, CancellationToken cancellationToken)
    {
        await using var transaction = dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;
        var profile = await GetProfileAsync(id, version: null, cancellationToken);
        if (profile is null) return UserWriteResult.NotFound;
        if (profile.Roles.Contains(role)) return UserWriteResult.Saved;
        if (!replace && profile.Roles.Length > 0) return UserWriteResult.RoleAlreadyAssigned;

        await dbContext.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO "UserRoles" ("UserId", "Role") VALUES ({id}, {(int)role})
             ON CONFLICT ("UserId") DO UPDATE SET "Role" = excluded."Role"
             """,
            cancellationToken);
        var version = Guid.NewGuid();
        await dbContext.Users.Where(user => user.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(user => user.Version, version), cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return UserWriteResult.Saved;
    }
}
