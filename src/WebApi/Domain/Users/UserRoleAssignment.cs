namespace WebApi.Domain.Users;

internal sealed class UserRoleAssignment
{
    public Guid UserId { get; private set; }
    public UserRole Role { get; private set; }
}
