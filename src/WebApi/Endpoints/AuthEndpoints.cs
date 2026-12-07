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
    private const string OfficeSessionPurpose = "api-gps.office-session.v1";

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
        driverSessions.MapPost("/login", LoginMobileAsync)
            .WithName("LoginDriver")
            .AllowAnonymous()
            .RequireRateLimiting(LoginRateLimit);
        driverSessions.MapPost("/refresh", RefreshMobileAsync)
            .WithName("RefreshDriver")
            .AllowAnonymous()
            .RequireRateLimiting(LoginRateLimit);

        auth.MapPost("/mobile/login", LoginMobileAsync)
            .WithName("LoginMobile")
            .WithMetadata(new AllowOfficeLogin())
            .AllowAnonymous()
            .RequireRateLimiting(LoginRateLimit);
        auth.MapPost("/office/refresh", RefreshMobileAsync)
            .WithName("RefreshOffice")
            .WithMetadata(new OfficeRenewal())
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

    private static async Task<IResult> LoginMobileAsync(UserCredentialsRequest request, UserService users,
        IDataProtectionProvider protection, IOptionsMonitor<BearerTokenOptions> bearerOptions,
        TimeProvider timeProvider, HttpContext context, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        var session = await AuthenticateAsync(request, users, cancellationToken);
        if (session is null) return InvalidCredentials();

        var user = await users.GetSessionUserAsync(session, cancellationToken);
        if (user is null) return InvalidCredentials();
        var officeAllowed = context.GetEndpoint()?.Metadata.GetMetadata<AllowOfficeLogin>() is not null;
        if (user.Roles is not [UserRole.CHOFER] && !(officeAllowed && user.Roles is [UserRole.OFICINA]))
            return PanelEndpoints.Forbidden();

        var role = user.Roles[0];
        var purpose = role == UserRole.OFICINA ? OfficeSessionPurpose : DriverSessionPurpose;
        var renewal = protection.CreateProtector(purpose).Protect($"{session.UserId:N}:{session.Version:N}");
        var access = IssueAccessToken(session, bearerOptions.Get(Scheme), timeProvider);
        return TypedResults.Ok(new MobileSessionResponse(user.Id, role, access.AccessToken, access.ExpiresIn, renewal,
            role == UserRole.CHOFER ? SmsKey(session) : null));
    }

    private static async Task<IResult> RefreshMobileAsync(MobileRefreshRequest request, UserService users,
        IDataProtectionProvider protection, IOptionsMonitor<BearerTokenOptions> bearerOptions,
        TimeProvider timeProvider, HttpContext context, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (request.RenewalCredential is not { Length: > 0 and <= 1024 } renewal) return InvalidCredentials();

        var office = context.GetEndpoint()?.Metadata.GetMetadata<OfficeRenewal>() is not null;
        var role = office ? UserRole.OFICINA : UserRole.CHOFER;
        var purpose = office ? OfficeSessionPurpose : DriverSessionPurpose;
        string[] parts;
        try
        {
            parts = protection.CreateProtector(purpose).Unprotect(renewal).Split(':');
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
        if (user?.Roles is not [var assigned] || assigned != role) return InvalidCredentials();

        var access = IssueAccessToken(session, bearerOptions.Get(Scheme), timeProvider);
        return TypedResults.Ok(new MobileAccessResponse(access.TokenType, access.AccessToken, access.ExpiresIn,
            office ? null : SmsKey(session)));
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

    private static string SmsKey(UserSession session) =>
        Convert.ToBase64String(OfficeSmsEndpoints.DriverSigningKey(session.UserId, session.Version));

    private sealed record AllowOfficeLogin;
    private sealed record OfficeRenewal;
    private sealed record MobileRefreshRequest(string? RenewalCredential);
    private sealed record MobileSessionResponse(Guid DriverId, UserRole Role, string AccessToken, long ExpiresIn,
        string RenewalCredential, string? SmsKey);
    private sealed record MobileAccessResponse(string TokenType, string AccessToken, long ExpiresIn, string? SmsKey);

    private static ProblemHttpResult InvalidCredentials() =>
        TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Credenciales inválidas");
}
