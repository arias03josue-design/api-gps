using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WebApi.Application.Abstractions.Persistence;
using WebApi.Application.Users;
using WebApi.Domain.Users;

namespace WebApi.Infrastructure.Persistence.Repositories;

internal sealed class UserRepository(GpsDbContext dbContext) : IUserRepository
{
    public Task<UserProfile[]> ListAsync(CancellationToken cancellationToken) =>
        dbContext.Users.OrderBy(user => user.NormalizedUsername)
            .Select(user => new UserProfile(user.Id, user.Username))
            .ToArrayAsync(cancellationToken);

    public Task<UserProfile?> GetProfileAsync(Guid id, Guid? version, CancellationToken cancellationToken) =>
        dbContext.Users.Where(user => user.Id == id && (version == null || user.Version == version))
            .Select(user => new UserProfile(user.Id, user.Username))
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
}
