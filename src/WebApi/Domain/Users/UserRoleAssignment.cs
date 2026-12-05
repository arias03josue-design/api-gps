namespace WebApi.Domain.Users;

internal sealed class UserRoleAssignment
{
    public UserRoleAssignment(Guid userId, UserRole role)
    {
        UserId = userId;
        Role = role;
    }

    public Guid UserId { get; private set; }
    public UserRole Role { get; private set; }
}
