using WebApi.Application.Users;
using WebApi.Domain.Users;

namespace WebApi.Application.Abstractions.Persistence;

internal interface IUserRepository
{
    Task<UserProfile[]> ListAsync(CancellationToken cancellationToken);
    Task<UserProfile?> GetProfileAsync(Guid id, Guid? version, CancellationToken cancellationToken);
    Task<UserAccount?> FindAsync(Guid id, CancellationToken cancellationToken);
    Task<UserAccount?> FindByUsernameAsync(string normalizedUsername, CancellationToken cancellationToken);
    Task<UserWriteResult> AddAsync(UserAccount user, CancellationToken cancellationToken);
    Task<UserWriteResult> SaveAsync(CancellationToken cancellationToken);
    Task<UserWriteResult> DeleteAsync(Guid id, CancellationToken cancellationToken);
    Task<UserWriteResult> SetRoleAsync(Guid id, UserRole role, bool replace, CancellationToken cancellationToken);
    Task<bool> HasRoleAsync(Guid id, UserRole role, CancellationToken cancellationToken);
}

internal enum UserWriteResult
{
    Saved,
    NotFound,
    DuplicateUsername,
    ConcurrentUpdate,
    HasGpsHistory,
    RoleAlreadyAssigned
}
