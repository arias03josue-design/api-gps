using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using WebApi.Application.Users;
using WebApi.Domain.Users;
using WebApi.Endpoints.Contracts;

namespace WebApi.Endpoints;

internal static class AuthEndpoints
{
    public const string Scheme = "Bearer";
    public const string LoginRateLimit = "login";
    private const string UserVersionClaim = "user_version";
    private const string DriverSessionPurpose = "api-gps.driver-session.v1";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/auth").WithTags("Autenticación");

        auth.MapPost("/login", LoginAsync)
            .WithName("Login")
            .AllowAnonymous()
            .RequireRateLimiting(LoginRateLimit)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        var driverSessions = auth.MapGroup("/driver");
        driverSessions.MapPost("/login", LoginDriverAsync)
            .WithName("LoginDriver")
            .AllowAnonymous()
            .RequireRateLimiting(LoginRateLimit);
        driverSessions.MapPost("/refresh", RefreshDriverAsync)
            .WithName("RefreshDriver")
            .AllowAnonymous()
            .RequireRateLimiting(LoginRateLimit);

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
        var session = await AuthenticateAsync(request, users, cancellationToken);
        return session is null
            ? InvalidCredentials()
            : TypedResults.Ok(IssueAccessToken(session, bearerOptions.Get(Scheme), timeProvider));
    }

    private static async Task<IResult> LoginDriverAsync(UserCredentialsRequest request, UserService users,
        IDataProtectionProvider protection, IOptionsMonitor<BearerTokenOptions> bearerOptions,
        TimeProvider timeProvider, HttpContext context, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        var session = await AuthenticateAsync(request, users, cancellationToken);
        if (session is null) return InvalidCredentials();

        var user = await users.GetSessionUserAsync(session, cancellationToken);
        if (user is null) return InvalidCredentials();
        if (user.Roles is not [UserRole.CHOFER]) return PanelEndpoints.Forbidden();

        var renewal = protection.CreateProtector(DriverSessionPurpose).Protect($"{session.UserId:N}:{session.Version:N}");
        var access = IssueAccessToken(session, bearerOptions.Get(Scheme), timeProvider);
        return TypedResults.Ok(new DriverSessionResponse(user.Id, access.AccessToken, access.ExpiresIn, renewal));
    }

    private static async Task<IResult> RefreshDriverAsync(DriverRefreshRequest request, UserService users,
        IDataProtectionProvider protection, IOptionsMonitor<BearerTokenOptions> bearerOptions,
        TimeProvider timeProvider, HttpContext context, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (request.RenewalCredential is not { Length: > 0 and <= 1024 } renewal) return InvalidCredentials();

        string[] parts;
        try
        {
            parts = protection.CreateProtector(DriverSessionPurpose).Unprotect(renewal).Split(':');
        }
        catch (CryptographicException)
        {
            return InvalidCredentials();
        }

        if (parts.Length != 2 || !Guid.TryParseExact(parts[0], "N", out var userId) ||
            !Guid.TryParseExact(parts[1], "N", out var version))
        {
            return InvalidCredentials();
        }

        var session = new UserSession(userId, version);
        var user = await users.GetSessionUserAsync(session, cancellationToken);
        return user?.Roles is [UserRole.CHOFER]
            ? TypedResults.Ok(IssueAccessToken(session, bearerOptions.Get(Scheme), timeProvider))
            : InvalidCredentials();
    }

    private static Task<UserSession?> AuthenticateAsync(UserCredentialsRequest request, UserService users,
        CancellationToken cancellationToken)
    {
        var username = request.Username?.Trim() ?? string.Empty;
        var password = request.Password;
        return password is null || UserInputValidation.Validate(username, password, passwordRequired: true).Count != 0
            ? Task.FromResult<UserSession?>(null)
            : users.AuthenticateAsync(username, password, cancellationToken);
    }

    private static UserTokenResponse IssueAccessToken(UserSession session, BearerTokenOptions options, TimeProvider timeProvider)
    {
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

        return new UserTokenResponse(Scheme, accessToken, (long)options.BearerTokenExpiration.TotalSeconds);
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

    private sealed record DriverRefreshRequest(string? RenewalCredential);
    private sealed record DriverSessionResponse(Guid DriverId, string AccessToken, long ExpiresIn, string RenewalCredential);

    private static ProblemHttpResult InvalidCredentials() =>
        TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Credenciales inválidas");
}
