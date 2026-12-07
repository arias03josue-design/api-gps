using WebApi.Application.Abstractions.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using WebApi.Application.Routes;
using WebApi.Application.Users;
using WebApi.Domain.Common;
using WebApi.Domain.Coordinates;
using WebApi.Domain.Routes;
using WebApi.Domain.Users;
using WebApi.Endpoints.Contracts;
using WebApi.Endpoints.Mapping;
using WebApi.Infrastructure.Persistence;

namespace WebApi.Endpoints;

internal static class DriverEndpoints
{
    private static readonly object DriverId = new();

    public static IEndpointRouteBuilder MapDriverEndpoints(this IEndpointRouteBuilder app)
    {
        var driver = app.MapGroup("/driver").WithTags("Chofer")
            .RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = AuthEndpoints.Scheme })
            .AddEndpointFilter(AuthorizeDriverAsync);

        driver.MapGet("/vehicles", ListAvailableVehiclesAsync).Produces<AvailableVehicle[]>();
        driver.MapGet("/settings/message-interval", MessageSettingsEndpoints.GetIntervalAsync).Produces<int>();
        driver.MapGet("/settings/message-phone", MessageSettingsEndpoints.GetPhoneAsync).Produces<string>();
        driver.MapPut("/route", ActivateRouteAsync);
        driver.MapPut("/coordinate", RegisterCoordinateAsync);
        return app;
    }

    private static async ValueTask<object?> AuthorizeDriverAsync(EndpointFilterInvocationContext invocation,
        EndpointFilterDelegate next)
    {
        var http = invocation.HttpContext;
        http.Response.Headers.CacheControl = "no-store";
        if (AuthEndpoints.GetSession(http.User) is not { } session) return Results.Unauthorized();

        var db = http.RequestServices.GetRequiredService<GpsDbContext>();
        await using var transaction = HttpMethods.IsGet(http.Request.Method)
            ? null
            : await db.Database.BeginTransactionAsync(http.RequestAborted);
        var users = http.RequestServices.GetRequiredService<UserService>();
        var actor = await users.GetSessionUserAsync(session, http.RequestAborted);
        if (actor is null) return Results.Unauthorized();
        if (actor.Roles is not [UserRole.CHOFER]) return PanelEndpoints.Forbidden();

        http.Items[DriverId] = actor.Id;
        var result = await next(invocation);
        if (transaction is not null && result is IStatusCodeHttpResult { StatusCode: >= 200 and < 300 })
        {
            await transaction.CommitAsync(http.RequestAborted);
        }
        return result;
    }

    private static async Task<IResult> ListAvailableVehiclesAsync(GpsDbContext db, CancellationToken cancellationToken) =>
        Results.Ok(await db.Vehicles
            .Where(vehicle => !db.Routes.Any(route => route.VehicleId == vehicle.Id && route.Status == RouteStatus.Activo))
            .OrderBy(vehicle => vehicle.Chapa)
            .Select(vehicle => new AvailableVehicle(vehicle.Id, vehicle.Chapa, vehicle.Marca, vehicle.Modelo))
            .ToArrayAsync(cancellationToken));

    private static async Task<IResult> ActivateRouteAsync(DriverActivation request, HttpContext http,
        RouteService routes, ICoordinateRepository coordinates, TimeProvider time, CancellationToken cancellationToken)
    {
        var position = request.FirstPoint;
        if (position is null) return Results.BadRequest();
        if (position.UserId != (Guid)http.Items[DriverId]!) return PanelEndpoints.Forbidden();

        var point = ToCoordinate(position, time);
        var route = new UpsertRouteRequest(point.RouteId, point.UserId, RouteStatus.Activo, request.VehicleId);
        // El servicio y el repositorio comparten la transacción de esta solicitud.
        await routes.UpsertAsync(route.ToCommand(), cancellationToken);
        await SaveCoordinateAsync(coordinates, point, cancellationToken);
        return Results.Ok();
    }

    private static async Task<IResult> RegisterCoordinateAsync(UpsertCoordinateRequest request, HttpContext http,
        ICoordinateRepository coordinates, GpsDbContext db, TimeProvider time, CancellationToken cancellationToken)
    {
        if (request.UserId != (Guid)http.Items[DriverId]!) return PanelEndpoints.Forbidden();
        var point = ToCoordinate(request, time);
        if (!await db.Routes.AnyAsync(route => route.UserId == point.UserId &&
            route.RouteId == point.RouteId && route.Status == RouteStatus.Activo, cancellationToken))
        {
            return Results.Problem(statusCode: 409, type: "urn:smslook:route-not-active",
                title: "La ruta ya no está activa.");
        }

        await SaveCoordinateAsync(coordinates, point, cancellationToken);
        return Results.Ok();
    }

    internal static DriverCoordinate ToCoordinate(UpsertCoordinateRequest request, TimeProvider time) =>
        DriverCoordinate.Create(request.UserId, request.RouteId, request.Coordinate, request.CreatedAt, time.GetUtcNow());

    internal static async Task SaveCoordinateAsync(ICoordinateRepository coordinates, DriverCoordinate point,
        CancellationToken cancellationToken)
    {
        if (!await coordinates.UpsertAsync(point, cancellationToken))
        {
            throw new DomainException("El userId debe corresponder a un chofer con esa ruta registrada.");
        }
    }

    private sealed record AvailableVehicle(Guid Id, string Chapa, string Marca, string Modelo);
    private sealed record DriverActivation(Guid VehicleId, UpsertCoordinateRequest? FirstPoint);
}
