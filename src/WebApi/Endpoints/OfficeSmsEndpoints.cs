using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using WebApi.Application.Abstractions.Persistence;
using WebApi.Application.Routes;
using WebApi.Application.Users;
using WebApi.Domain.Routes;
using WebApi.Domain.Users;
using WebApi.Endpoints.Contracts;
using WebApi.Endpoints.Mapping;
using WebApi.Infrastructure.Persistence;

namespace WebApi.Endpoints;

internal static class OfficeSmsEndpoints
{
    private const string Prefix = "SMSLOOK1";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static IEndpointRouteBuilder MapOfficeSmsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPut("/office/sms", ForwardAsync)
            .WithTags("Receptor SMS")
            .RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = AuthEndpoints.Scheme });
        return app;
    }

    internal static byte[] DriverSigningKey(Guid userId, Guid version) =>
        HMACSHA256.HashData(version.ToByteArray(), Encoding.UTF8.GetBytes($"api-gps.sms.v1:{userId:D}"));

    private static async Task<IResult> ForwardAsync(SmsRequest request, HttpContext http, GpsDbContext db,
        UserService users, RouteService routes, ICoordinateRepository coordinates, TimeProvider time,
        CancellationToken cancellationToken)
    {
        http.Response.Headers.CacheControl = "no-store";
        if (AuthEndpoints.GetSession(http.User) is not { } session) return Results.Unauthorized();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var office = await users.GetSessionUserAsync(session, cancellationToken);
        if (office is null) return Results.Unauthorized();
        if (office.Roles is not [UserRole.OFICINA]) return PanelEndpoints.Forbidden();

        if (request.Message is not { Length: > 0 and <= 2048 } body) return InvalidSms();
        var parts = body.Split('.');
        if (parts.Length != 3 || parts[0] != Prefix) return InvalidSms();

        byte[] data;
        byte[] signature;
        UpsertCoordinateRequest? position;
        Guid? vehicleId = null;
        try
        {
            data = WebEncoders.Base64UrlDecode(parts[1]);
            signature = WebEncoders.Base64UrlDecode(parts[2]);
            using var json = JsonDocument.Parse(data);
            if (json.RootElement.ValueKind != JsonValueKind.Object) return InvalidSms();
            if (json.RootElement.TryGetProperty("firstPoint", out _))
            {
                var activation = json.RootElement.Deserialize<Activation>(JsonOptions);
                position = activation?.FirstPoint;
                vehicleId = activation?.VehicleId;
                if (vehicleId is null || vehicleId == Guid.Empty) return InvalidSms();
            }
            else
            {
                position = json.RootElement.Deserialize<UpsertCoordinateRequest>(JsonOptions);
            }
        }
        catch (Exception e) when (e is FormatException or JsonException)
        {
            return InvalidSms();
        }
        if (position is null || signature.Length != 32) return InvalidSms();

        var version = await db.Users
            .Where(user => user.Id == position.UserId && user.RoleAssignments.Any(role => role.Role == UserRole.CHOFER))
            .Select(user => (Guid?)user.Version).SingleOrDefaultAsync(cancellationToken);
        if (version is null || !CryptographicOperations.FixedTimeEquals(signature,
            HMACSHA256.HashData(DriverSigningKey(position.UserId, version.Value), data)))
        {
            return InvalidSms();
        }

        var point = DriverEndpoints.ToCoordinate(position, time);
        var route = await db.Routes.SingleOrDefaultAsync(item => item.UserId == point.UserId &&
            item.RouteId == point.RouteId, cancellationToken);
        if (vehicleId is { } vehicle)
        {
            if (route is null || route.Status == RouteStatus.Activo)
            {
                await routes.UpsertAsync(new UpsertRouteRequest(
                    point.RouteId, point.UserId, RouteStatus.Activo, vehicle).ToCommand(), cancellationToken);
            }
            else if (route.VehicleId != vehicle)
            {
                return InvalidSms();
            }
        }
        else if (route is null)
        {
            return Results.Problem(statusCode: 409, type: "urn:smslook:sms-route-pending",
                title: "Todavía no se registró el SMS de activación de esta ruta.");
        }

        await DriverEndpoints.SaveCoordinateAsync(coordinates, point, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Ok();
    }

    private static IResult InvalidSms() =>
        Results.Problem(statusCode: 400, title: "El SMS de rastreo no es válido.");

    private sealed record SmsRequest(string? Message);
    private sealed record Activation(Guid VehicleId, UpsertCoordinateRequest? FirstPoint);
}
