using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using WebApi.Application.Users;
using WebApi.Endpoints.Contracts;

namespace WebApi.Endpoints;

internal static class AuthEndpoints
{
    public const string Scheme = "Bearer";
    public const string LoginRateLimit = "login";
    private const string UserVersionClaim = "user_version";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/auth").WithTags("Autenticación");

        auth.MapPost("/login", LoginAsync)
            .WithName("Login")
            .AllowAnonymous()
            .RequireRateLimiting(LoginRateLimit)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        auth.MapGet("/me", GetCurrentUserAsync)
            .WithName("GetCurrentUser")
            .RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = Scheme })
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return app;
    }

    /// <summary>Inicia sesión con un usuario y emite un token Bearer válido durante una hora.</summary>
    private static async Task<Results<Ok<UserTokenResponse>, ProblemHttpResult>> LoginAsync(
        UserCredentialsRequest request,
        UserService users,
        IOptionsMonitor<BearerTokenOptions> bearerOptions,
        TimeProvider timeProvider,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        var username = request.Username?.Trim() ?? string.Empty;
        var password = request.Password;
        if (password is null || UserInputValidation.Validate(username, password, passwordRequired: true).Count != 0)
        {
            return InvalidCredentials();
        }

        var session = await users.AuthenticateAsync(username, password, cancellationToken);
        if (session is null)
        {
            return InvalidCredentials();
        }

        var options = bearerOptions.Get(Scheme);
        var expiresAt = timeProvider.GetUtcNow().Add(options.BearerTokenExpiration);
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, session.UserId.ToString()),
                new Claim(UserVersionClaim, session.Version.ToString()),
            ],
            Scheme);
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(identity), new AuthenticationProperties { ExpiresUtc = expiresAt }, Scheme);
        var accessToken = options.BearerTokenProtector.Protect(ticket);

        return TypedResults.Ok(new UserTokenResponse(Scheme, accessToken, (long)options.BearerTokenExpiration.TotalSeconds));
    }

    /// <summary>Devuelve el usuario asociado al token Bearer.</summary>
    private static async Task<Results<Ok<UserProfile>, ChallengeHttpResult>> GetCurrentUserAsync(
        HttpContext context, UserService users, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (GetSession(context.User) is not { } session)
        {
            return TypedResults.Challenge(authenticationSchemes: [Scheme]);
        }

        var user = await users.GetSessionUserAsync(session, cancellationToken);
        return user is null
            ? TypedResults.Challenge(authenticationSchemes: [Scheme])
            : TypedResults.Ok(user);
    }

    internal static UserSession? GetSession(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) &&
        Guid.TryParse(principal.FindFirstValue(UserVersionClaim), out var version)
            ? new UserSession(userId, version)
            : null;

    private static ProblemHttpResult InvalidCredentials() =>
        TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Credenciales inválidas");
}
