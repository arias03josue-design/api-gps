using Microsoft.AspNetCore.Identity;
using WebApi.Application.Abstractions.Persistence;
using WebApi.Domain.Users;

namespace WebApi.Application.Users;

internal sealed class UserService(IUserRepository repository, IPasswordHasher<UserAccount> passwordHasher)
{
    public Task<UserProfile[]> ListAsync(CancellationToken cancellationToken) =>
        repository.ListAsync(cancellationToken);

    public Task<UserProfile?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        repository.GetProfileAsync(id, version: null, cancellationToken);

    public Task<UserProfile?> GetSessionUserAsync(UserSession session, CancellationToken cancellationToken) =>
        repository.GetProfileAsync(session.UserId, session.Version, cancellationToken);

    public async Task<(UserWriteResult Result, UserProfile User)> CreateAsync(
        string username, string nombre, string password, UserRole role, CancellationToken cancellationToken)
    {
        var user = new UserAccount(username);
        user.ChangeNombre(nombre);
        user.Update(username, passwordHasher.HashPassword(user, password));
        user.RoleAssignments.Add(new UserRoleAssignment(user.Id, role));
        var result = await repository.AddAsync(user, cancellationToken);
        return (result, new UserProfile(user.Id, user.Username, user.Nombre, [role]));
    }

    public async Task<UserWriteResult> ChangeNombreAsync(Guid id, string nombre, CancellationToken cancellationToken)
    {
        var user = await repository.FindAsync(id, cancellationToken);
        if (user is null)
        {
            return UserWriteResult.NotFound;
        }

        user.ChangeNombre(nombre);
        return await repository.SaveAsync(cancellationToken);
    }

    public async Task<UserWriteResult> ChangePasswordAsync(
        Guid id, string password, CancellationToken cancellationToken)
    {
        var user = await repository.FindAsync(id, cancellationToken);
        if (user is null)
        {
            return UserWriteResult.NotFound;
        }

        user.Update(user.Username, passwordHasher.HashPassword(user, password));
        return await repository.SaveAsync(cancellationToken);
    }

    public Task<UserWriteResult> SetRoleAsync(Guid id, UserRole role, CancellationToken cancellationToken) =>
        repository.SetRoleAsync(id, role, cancellationToken);

    public async Task<UserSession?> AuthenticateAsync(
        string username, string password, CancellationToken cancellationToken)
    {
        var user = await repository.FindByUsernameAsync(UserAccount.NormalizeUsername(username), cancellationToken);
        if (user is null)
        {
            // Ejecuta una derivación también si el usuario no existe para reducir diferencias de tiempo.
            passwordHasher.HashPassword(new UserAccount(username), password);
            return null;
        }

        return passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password)
            == PasswordVerificationResult.Failed
            ? null
            : new UserSession(user.Id, user.Version);
    }
}
