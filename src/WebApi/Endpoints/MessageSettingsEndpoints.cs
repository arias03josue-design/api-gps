using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using WebApi.Application.Users;
using WebApi.Domain.Users;
using WebApi.Endpoints.Security;
using WebApi.Infrastructure.Persistence;

namespace WebApi.Endpoints;

internal static class MessageSettingsEndpoints
{
    public static IEndpointRouteBuilder MapMessageSettingsEndpoints(this IEndpointRouteBuilder app)
    {
        var settings = app.MapGroup("/settings/message-interval").WithTags("Configuración");

        settings.MapGet("", GetAsync).WithName("GetMessageInterval")
            .RequireAuthorization(new AuthorizeAttribute
            {
                AuthenticationSchemes = AuthEndpoints.Scheme + "," + ApiKeyAuthenticationDefaults.AuthenticationScheme,
            })
            .Produces<int>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        settings.MapPut("", SetAsync).WithName("SetMessageInterval")
            .RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = AuthEndpoints.Scheme })
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        return app;
    }

    /// <summary>Devuelve el intervalo de envío de mensajes en minutos.</summary>
    private static async Task<IResult> GetAsync(
        HttpContext http, UserService users, GpsDbContext db, CancellationToken cancellationToken)
    {
        http.Response.Headers.CacheControl = "no-store";
        if (!http.User.Identities.Any(identity => identity.IsAuthenticated &&
            identity.AuthenticationType == ApiKeyAuthenticationDefaults.AuthenticationScheme))
        {
            var actor = await GetActorAsync(http, users, cancellationToken);
            if (actor is null) return Results.Challenge(authenticationSchemes: [AuthEndpoints.Scheme]);
            if (actor.Roles is not [UserRole.ADMINISTRADOR or UserRole.OFICINA]) return PanelEndpoints.Forbidden();
        }

        var minutes = await db.MessageSettings
            .Where(settings => settings.Id == MessageSettings.SingletonId)
            .Select(settings => (int?)settings.Minutes)
            .SingleOrDefaultAsync(cancellationToken);
        return Results.Ok(minutes ?? MessageSettings.DefaultMinutes);
    }

    /// <summary>Guarda un nuevo intervalo de envío de mensajes en minutos.</summary>
    private static async Task<IResult> SetAsync(
        SetMessageIntervalRequest request, HttpContext http, UserService users, GpsDbContext db,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var actor = await GetActorAsync(http, users, cancellationToken);
        if (actor is null) return Results.Challenge(authenticationSchemes: [AuthEndpoints.Scheme]);
        if (actor.Roles is not [UserRole.ADMINISTRADOR]) return PanelEndpoints.Forbidden();

        if (request.Minutes < 1)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["minutes"] = ["Ingresá una cantidad entera de minutos mayor que cero."],
            });
        }

        await db.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO "MessageSettings" ("Id", "Minutes") VALUES ({MessageSettings.SingletonId}, {request.Minutes})
             ON CONFLICT ("Id") DO UPDATE SET "Minutes" = excluded."Minutes"
             """,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.NoContent();
    }

    private static Task<UserProfile?> GetActorAsync(HttpContext http, UserService users, CancellationToken cancellationToken) =>
        AuthEndpoints.GetSession(http.User) is { } session
            ? users.GetSessionUserAsync(session, cancellationToken)
            : Task.FromResult<UserProfile?>(null);

    private sealed record SetMessageIntervalRequest(int Minutes);
}
