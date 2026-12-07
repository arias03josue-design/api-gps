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
        var settings = app.MapGroup("/settings").WithTags("Configuración");
        var readers = settings.MapGroup("")
            .RequireAuthorization(new AuthorizeAttribute
            {
                AuthenticationSchemes = AuthEndpoints.Scheme + "," + ApiKeyAuthenticationDefaults.AuthenticationScheme,
            })
            .AddEndpointFilter(AuthorizeReadAsync)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        var writers = settings.MapGroup("")
            .RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = AuthEndpoints.Scheme })
            .AddEndpointFilter(AuthorizeWriteAsync)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        readers.MapGet("/message-interval", GetIntervalAsync).WithName("GetMessageInterval").Produces<int>();
        writers.MapPut("/message-interval", SetIntervalAsync).WithName("SetMessageInterval")
            .Produces(StatusCodes.Status204NoContent).ProducesValidationProblem();
        readers.MapGet("/message-phone", GetPhoneAsync).WithName("GetMessagePhone")
            .Produces<string>().ProducesProblem(StatusCodes.Status404NotFound);
        writers.MapPut("/message-phone", SetPhoneAsync).WithName("SetMessagePhone")
            .Produces(StatusCodes.Status204NoContent).ProducesValidationProblem();

        return app;
    }

    private static async ValueTask<object?> AuthorizeReadAsync(EndpointFilterInvocationContext invocation, EndpointFilterDelegate next)
    {
        var http = invocation.HttpContext;
        http.Response.Headers.CacheControl = "no-store";
        if (!http.User.Identities.Any(identity => identity.IsAuthenticated &&
            identity.AuthenticationType == ApiKeyAuthenticationDefaults.AuthenticationScheme))
        {
            var actor = await GetActorAsync(http);
            if (actor is null) return Results.Challenge(authenticationSchemes: [AuthEndpoints.Scheme]);
            if (actor.Roles is not [UserRole.ADMINISTRADOR or UserRole.OFICINA]) return PanelEndpoints.Forbidden();
        }

        return await next(invocation);
    }

    private static async ValueTask<object?> AuthorizeWriteAsync(EndpointFilterInvocationContext invocation, EndpointFilterDelegate next)
    {
        var http = invocation.HttpContext;
        var db = http.RequestServices.GetRequiredService<GpsDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(http.RequestAborted);
        var actor = await GetActorAsync(http);
        if (actor is null) return Results.Challenge(authenticationSchemes: [AuthEndpoints.Scheme]);
        if (actor.Roles is not [UserRole.ADMINISTRADOR]) return PanelEndpoints.Forbidden();

        var result = await next(invocation);
        if (result is IStatusCodeHttpResult { StatusCode: StatusCodes.Status204NoContent })
        {
            await transaction.CommitAsync(http.RequestAborted);
        }

        return result;
    }

    /// <summary>Devuelve el intervalo de envío de mensajes en minutos.</summary>
    internal static async Task<IResult> GetIntervalAsync(GpsDbContext db, CancellationToken cancellationToken)
    {
        var minutes = await db.MessageSettings
            .Where(settings => settings.Id == MessageSettings.SingletonId)
            .Select(settings => (int?)settings.Minutes)
            .SingleOrDefaultAsync(cancellationToken);
        return Results.Ok(minutes ?? MessageSettings.DefaultMinutes);
    }

    /// <summary>Guarda un nuevo intervalo de envío de mensajes en minutos.</summary>
    private static async Task<IResult> SetIntervalAsync(
        SetMessageIntervalRequest request, GpsDbContext db, CancellationToken cancellationToken)
    {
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
        return Results.NoContent();
    }

    /// <summary>Devuelve el teléfono de destino de los mensajes.</summary>
    internal static async Task<IResult> GetPhoneAsync(GpsDbContext db, CancellationToken cancellationToken)
    {
        var phone = await db.MessageSettings
            .Where(settings => settings.Id == MessageSettings.SingletonId)
            .Select(settings => settings.PhoneNumber)
            .SingleOrDefaultAsync(cancellationToken);
        return phone is null
            ? Results.Problem(
                statusCode: StatusCodes.Status404NotFound,
                type: "urn:smslook:message-phone-not-configured",
                title: "Todavía no hay un teléfono de destino configurado.")
            : Results.Ok(phone);
    }

    /// <summary>Guarda el teléfono en formato +595 seguido de nueve dígitos.</summary>
    private static async Task<IResult> SetPhoneAsync(
        SetMessagePhoneRequest request, GpsDbContext db, CancellationToken cancellationToken)
    {
        var phone = NormalizePhone(request.PhoneNumber);
        if (phone is null)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["phoneNumber"] = ["Ingresá un número de Paraguay con nueve dígitos después de +595."],
            });
        }

        await db.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO "MessageSettings" ("Id", "Minutes", "PhoneNumber")
             VALUES ({MessageSettings.SingletonId}, {MessageSettings.DefaultMinutes}, {phone})
             ON CONFLICT ("Id") DO UPDATE SET "PhoneNumber" = excluded."PhoneNumber"
             """,
            cancellationToken);
        return Results.NoContent();
    }

    private static string? NormalizePhone(string? value)
    {
        if (value is null || value.Length > 64) return null;

        const string prefix = "+595";
        var compact = string.Concat(value.Where(character => character is not (' ' or '-' or '.' or '(' or ')')));
        var national = compact.Length switch
        {
            14 when compact.StartsWith("00595", StringComparison.Ordinal) => compact[5..],
            13 when compact.StartsWith(prefix, StringComparison.Ordinal) => compact[4..],
            12 when compact.StartsWith("595", StringComparison.Ordinal) => compact[3..],
            10 when compact[0] == '0' => compact[1..],
            9 => compact,
            _ => null,
        };
        return national is not null && national.All(char.IsAsciiDigit) ? prefix + national : null;
    }

    private static Task<UserProfile?> GetActorAsync(HttpContext http) =>
        AuthEndpoints.GetSession(http.User) is { } session
            ? http.RequestServices.GetRequiredService<UserService>().GetSessionUserAsync(session, http.RequestAborted)
            : Task.FromResult<UserProfile?>(null);

    private sealed record SetMessageIntervalRequest(int Minutes);
    private sealed record SetMessagePhoneRequest(string? PhoneNumber);
}
