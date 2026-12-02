using WebApi.Domain.Users;

namespace WebApi.Application.Users;

internal sealed record UserProfile(Guid Id, string Username, UserRole[] Roles);

internal sealed record UserSession(Guid UserId, Guid Version);
