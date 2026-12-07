using LiteBus.Messaging.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using WebApi.Application.Abstractions.Persistence;
using WebApi.Application.Abstractions.Validation;
using WebApi.Application.Routes;
using WebApi.Application.Routes.Commands.UpsertRoute;
using WebApi.Application.Users;
using WebApi.Domain.Coordinates;
using WebApi.Domain.Users;
using WebApi.Endpoints.Contracts;
using WebApi.Endpoints.ErrorHandling;
using WebApi.Endpoints.Mapping;
using WebApi.Infrastructure.Persistence;

namespace WebApi.Endpoints;

internal static class PanelEndpoints
{
    private static readonly object PanelActor = new();

    public static IEndpointRouteBuilder MapPanelEndpoints(this IEndpointRouteBuilder app)
    {
        var panel = app.MapGroup("/panel")
            .WithTags("Panel GPS")
            .RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = AuthEndpoints.Scheme });

        panel.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            var cancellationToken = http.RequestAborted;
            var db = http.RequestServices.GetRequiredService<GpsDbContext>();
            var users = http.RequestServices.GetRequiredService<UserService>();

            http.Response.Headers.CacheControl = "no-store";
            // Las escrituras comprueban el rol del operador y del usuario en la misma transacción.
            await using var transaction = HttpMethods.IsGet(http.Request.Method)
                ? null
                : await db.Database.BeginTransactionAsync(cancellationToken);

            var session = AuthEndpoints.GetSession(http.User);
            var actor = session is null ? null : await users.GetSessionUserAsync(session, cancellationToken);
            if (actor is null) return Results.Unauthorized();
            if (actor.Roles is not [UserRole.ADMINISTRADOR or UserRole.OFICINA]) return Forbidden();

            http.Items[PanelActor] = actor;
            var result = await next(context);
            if (transaction is not null && result is IStatusCodeHttpResult { StatusCode: >= 200 and < 300 })
            {
                await transaction.CommitAsync(cancellationToken);
            }
            return result;
        });

        panel.MapGet("/users", ListUsersAsync);
        panel.MapPost("/users", CreateUserAsync);
        panel.MapPut("/users/{id:guid}/nombre", ChangeNombreAsync)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
        panel.MapPut("/users/{id:guid}/password", ChangePasswordAsync);
        panel.MapPut("/users/{id:guid}/role", SetRoleAsync);
        panel.MapGet("/routes", ListRoutesAsync);
        panel.MapPut("/routes", UpsertRouteAsync)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);
        panel.MapPut("/routes/name", RenameRouteAsync)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);
        panel.MapGet("/coordinates", ListCoordinatesAsync);
        panel.MapVehicleEndpoints();
        return app;
    }

    private static UserProfile Actor(HttpContext http) => (UserProfile)http.Items[PanelActor]!;
    internal static bool IsAdmin(HttpContext http) => Actor(http).Roles[0] == UserRole.ADMINISTRADOR;
    internal static IResult Forbidden() => Results.Problem(statusCode: 403, title: "Tu rol no permite esta operación");

    private static async Task<IResult> ListUsersAsync(HttpContext http, UserService users, CancellationToken cancellationToken)
    {
        var profiles = await users.ListAsync(cancellationToken);
        return Results.Ok(IsAdmin(http) ? profiles : profiles.Where(user => user.Roles is [UserRole.CHOFER]).ToArray());
    }

    private static async Task<IResult> CreateUserAsync(
        HttpContext http, CreateUserRequest input, UserService users, CancellationToken cancellationToken)
    {
        if (!IsAdmin(http)) return Forbidden();
        var username = input.Username?.Trim() ?? string.Empty;
        var nombre = input.Nombre?.Trim() ?? username;
        var errors = UserInputValidation.Validate(username, input.Password, passwordRequired: true);
        UserInputValidation.ValidateNombre(errors, nombre);
        if (input.Role is not { } role || !Enum.IsDefined(role)) errors["role"] = ["Elegí un rol válido."];
        if (errors.Count > 0) return Results.ValidationProblem(errors);

        var (result, profile) = await users.CreateAsync(username, nombre, input.Password, input.Role!.Value, cancellationToken);
        return result == UserWriteResult.Saved ? Results.Json(profile, statusCode: 201) : UserEndpoints.WriteProblem(result);
    }

    private static async Task<IResult> ChangeNombreAsync(
        Guid id, HttpContext http, PanelNombre input, UserService users, CancellationToken cancellationToken)
    {
        if (!IsAdmin(http)) return Forbidden();
        var nombre = input.Nombre?.Trim() ?? string.Empty;
        var errors = new Dictionary<string, string[]>();
        UserInputValidation.ValidateNombre(errors, nombre);
        if (errors.Count > 0) return Results.ValidationProblem(errors);

        var result = await users.ChangeNombreAsync(id, nombre, cancellationToken);
        return result == UserWriteResult.Saved ? Results.NoContent() : UserEndpoints.WriteProblem(result);
    }

    private static async Task<IResult> ChangePasswordAsync(
        Guid id, HttpContext http, PanelPassword input, UserService users, CancellationToken cancellationToken)
    {
        var target = await users.GetAsync(id, cancellationToken);
        if (target is null) return UserEndpoints.WriteProblem(UserWriteResult.NotFound);
        if (!IsAdmin(http) && target.Roles is not [UserRole.CHOFER]) return Forbidden();

        var errors = UserInputValidation.Validate(target.Username, input.Password, passwordRequired: true);
        if (errors.Count > 0) return Results.ValidationProblem(errors);
        var result = await users.ChangePasswordAsync(id, input.Password!, cancellationToken);
        return result == UserWriteResult.Saved ? Results.NoContent() : UserEndpoints.WriteProblem(result);
    }

    private static async Task<IResult> SetRoleAsync(
        Guid id, HttpContext http, PanelRole input, UserService users, CancellationToken cancellationToken)
    {
        if (!IsAdmin(http)) return Forbidden();
        if (input.Role is not { } role || !Enum.IsDefined(role))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["role"] = ["Elegí un rol válido."] });
        }
        if (id == Actor(http).Id && role != UserRole.ADMINISTRADOR &&
            !(await users.ListAsync(cancellationToken)).Any(user => user.Id != id && user.Roles is [UserRole.ADMINISTRADOR]))
        {
            return Results.Problem(statusCode: 409, title: "Debe quedar al menos una cuenta administradora");
        }

        var result = await users.SetRoleAsync(id, role, cancellationToken);
        return result == UserWriteResult.Saved ? Results.NoContent() : UserEndpoints.WriteProblem(result);
    }

    private static async Task<IResult> UpsertRouteAsync(
        UpsertRouteRequest request, RouteService routes, CancellationToken cancellationToken)
    {
        var command = request.ToCommand();
        var errors = UpsertRouteCommandValidator.GetErrors(command);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(GlobalExceptionHandler.ToErrorDictionary(errors));
        }

        await routes.UpsertAsync(command, cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> RenameRouteAsync(
        RenameRouteRequest input, GpsDbContext db, CancellationToken cancellationToken)
    {
        var errors = new List<ValidationFailure>();
        CommonValidationRules.ValidateUserId(errors, input.UserId);
        CommonValidationRules.ValidateRouteId(errors, input.RouteId);
        CommonValidationRules.ValidateRouteName(errors, input.RouteName);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(GlobalExceptionHandler.ToErrorDictionary(errors));
        }

        var routeId = input.RouteId!.Trim();
        var routeName = input.RouteName!.Trim();
        var changed = await db.Routes.Where(route => route.UserId == input.UserId && route.RouteId == routeId)
            .ExecuteUpdateAsync(update => update.SetProperty(route => route.RouteName, routeName), cancellationToken);
        return changed > 0 ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> ListRoutesAsync(
        GpsDbContext db, CancellationToken cancellationToken, Guid? userId = null, string? routeId = null)
    {
        var routes = await db.Database.SqlQuery<PanelRoute>(
            $"""
             WITH activity AS (
                 SELECT "UserId", "RouteId", "UpdatedAt" AS "ActivityAt", 0 AS "Points"
                 FROM "Routes" WHERE {userId} IS NULL OR "UserId" = {userId}
                 UNION ALL
                 SELECT "UserId", "RouteId", MAX("CreatedAt"), COUNT(*)
                 FROM "Coordinates" WHERE {userId} IS NULL OR "UserId" = {userId}
                 GROUP BY "UserId", "RouteId"
             )
             SELECT activity."UserId", users."Username", users."Nombre", activity."RouteId", routes."VehicleId", vehicles."Chapa",
                    COALESCE(routes."RouteName", activity."RouteId") AS "RouteName", routes."Id" IS NOT NULL AS "IsRegistered",
                    CASE WHEN routes."Status" = 'Completado' THEN 'Finalizada' ELSE 'En progreso' END AS "Status",
                    MAX(activity."ActivityAt") AS "UpdatedAt", SUM(activity."Points") AS "PointCount"
             FROM activity JOIN "Users" AS users ON users."Id" = activity."UserId"
             LEFT JOIN "Routes" AS routes ON routes."UserId" = activity."UserId" AND routes."RouteId" = activity."RouteId"
             LEFT JOIN "Vehicles" AS vehicles ON vehicles."Id" = routes."VehicleId"
             WHERE {routeId} IS NULL OR activity."RouteId" = {routeId}
             GROUP BY activity."UserId", users."Username", users."Nombre", activity."RouteId", routes."Id", routes."RouteName",
                      routes."VehicleId", routes."Status", vehicles."Chapa"
             ORDER BY "UpdatedAt" DESC, users."Nombre", users."Username", activity."RouteId"
             """).ToListAsync(cancellationToken);
        return Results.Ok(routes);
    }

    private static async Task<IResult> ListCoordinatesAsync(
        Guid userId, string routeId, ICoordinateReadRepository coordinates, CancellationToken cancellationToken)
    {
        routeId = routeId.Trim();
        if (userId == Guid.Empty || routeId.Length is 0 or > DriverCoordinate.RouteIdMaxLength)
        {
            return Results.Problem(statusCode: 400, title: "El chofer o el identificador de ruta no son válidos");
        }
        return Results.Ok((await coordinates.ListByRouteAsync(userId, routeId, cancellationToken)).ToResponses());
    }

    private sealed record PanelPassword(string? Password);
    private sealed record PanelNombre(string? Nombre);
    private sealed record PanelRole(UserRole? Role);
    private sealed record RenameRouteRequest(Guid UserId, string? RouteId, string? RouteName);
    private sealed record PanelRoute(Guid UserId, string Username, string Nombre, string RouteId, string RouteName, bool IsRegistered,
        Guid? VehicleId, string? Chapa,
        string Status, DateTimeOffset UpdatedAt, long PointCount);
}
