using WebApi.Domain.Users;

namespace WebApi.Endpoints.Contracts;

internal sealed record UserCredentialsRequest(string Username, string Password);
internal sealed record CreateUserRequest(string Username, string Password, UserRole? Role);

internal sealed record UpdateUserRequest(string Username, string? Password = null);

internal sealed record AddUserRolesRequest(UserRole[] Roles);

internal sealed record UserTokenResponse(string TokenType, string AccessToken, long ExpiresIn);
