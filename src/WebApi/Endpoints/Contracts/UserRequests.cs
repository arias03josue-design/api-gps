using WebApi.Domain.Users;

namespace WebApi.Endpoints.Contracts;

internal sealed record UserCredentialsRequest(string Username, string Password);
internal sealed record CreateUserRequest(string Username, string Password, UserRole? Role, string? Nombre = null);

internal sealed record UserTokenResponse(string TokenType, string AccessToken, long ExpiresIn);
