namespace WebApi.Application.Users;

internal sealed record UserProfile(Guid Id, string Username);

internal sealed record UserSession(Guid UserId, Guid Version);
