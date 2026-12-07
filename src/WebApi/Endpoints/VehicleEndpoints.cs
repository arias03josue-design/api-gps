using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using WebApi.Domain.Vehicles;
using WebApi.Infrastructure.Persistence;

namespace WebApi.Endpoints;

internal static class VehicleEndpoints
{
    public static void MapVehicleEndpoints(this RouteGroupBuilder panel)
    {
        var vehicles = panel.MapGroup("/vehicles").WithTags("Vehículos");
        vehicles.MapGet("", ListAsync).Produces<VehicleResponse[]>();
        vehicles.MapGet("/{id:guid}", GetAsync).WithName("GetVehicle").Produces<VehicleResponse>();
        vehicles.MapPost("", CreateAsync).Produces<VehicleResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status409Conflict);
        vehicles.MapPut("/{id:guid}", UpdateAsync).Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status409Conflict);
        vehicles.MapDelete("/{id:guid}", DeleteAsync).Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> ListAsync(GpsDbContext db, CancellationToken cancellationToken) =>
        Results.Ok(await db.Vehicles.OrderBy(vehicle => vehicle.Chapa)
            .Select(vehicle => new VehicleResponse(vehicle.Id, vehicle.Marca, vehicle.Modelo, vehicle.Anio, vehicle.Chapa))
            .ToArrayAsync(cancellationToken));

    private static async Task<IResult> GetAsync(Guid id, GpsDbContext db, CancellationToken cancellationToken)
    {
        var vehicle = await db.Vehicles.FindAsync([id], cancellationToken);
        return vehicle is null ? Results.NotFound() : Results.Ok(ToResponse(vehicle));
    }

    private static Task<IResult> CreateAsync(VehicleInput input, HttpContext http, GpsDbContext db,
        TimeProvider timeProvider, CancellationToken cancellationToken) =>
        SaveAsync(null, input, http, db, timeProvider, cancellationToken);

    private static Task<IResult> UpdateAsync(Guid id, VehicleInput input, HttpContext http, GpsDbContext db,
        TimeProvider timeProvider, CancellationToken cancellationToken) =>
        SaveAsync(id, input, http, db, timeProvider, cancellationToken);

    private static async Task<IResult> SaveAsync(Guid? id, VehicleInput input, HttpContext http, GpsDbContext db,
        TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        if (!PanelEndpoints.IsAdmin(http)) return PanelEndpoints.Forbidden();

        var marca = input.Marca?.Trim() ?? string.Empty;
        var modelo = input.Modelo?.Trim() ?? string.Empty;
        var chapa = (input.Chapa ?? string.Empty).Replace(" ", "").Replace("-", "").ToUpperInvariant();
        var latestYear = timeProvider.GetUtcNow().Year + 1;
        var errors = new Dictionary<string, string[]>();
        if (marca.Length is 0 or > Vehicle.TextMaxLength)
            errors["marca"] = [$"Ingresá una marca de hasta {Vehicle.TextMaxLength} caracteres."];
        if (modelo.Length is 0 or > Vehicle.TextMaxLength)
            errors["modelo"] = [$"Ingresá un modelo de hasta {Vehicle.TextMaxLength} caracteres."];
        if (input.Anio < Vehicle.FirstModelYear || input.Anio > latestYear)
            errors["año"] = [$"Ingresá un año entre {Vehicle.FirstModelYear} y {latestYear}."];
        if (chapa.Length is 0 or > Vehicle.PlateMaxLength || !chapa.All(char.IsAsciiLetterOrDigit))
            errors["chapa"] = [$"Ingresá una chapa de hasta {Vehicle.PlateMaxLength} letras o números."];
        if (errors.Count > 0) return Results.ValidationProblem(errors);

        var vehicle = id is null ? new Vehicle() : await db.Vehicles.FindAsync([id.Value], cancellationToken);
        if (vehicle is null) return Results.NotFound();
        if (await db.Vehicles.AnyAsync(item => item.Chapa == chapa && item.Id != vehicle.Id, cancellationToken))
        {
            return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "La chapa ya está registrada.");
        }

        vehicle.Update(marca, modelo, input.Anio, chapa);
        if (id is null) db.Vehicles.Add(vehicle);
        await db.SaveChangesAsync(cancellationToken);
        return id is null
            ? Results.CreatedAtRoute("GetVehicle", new { id = vehicle.Id }, ToResponse(vehicle))
            : Results.NoContent();
    }

    private static async Task<IResult> DeleteAsync(
        Guid id, HttpContext http, GpsDbContext db, CancellationToken cancellationToken)
    {
        if (!PanelEndpoints.IsAdmin(http)) return PanelEndpoints.Forbidden();

        var vehicle = await db.Vehicles.FindAsync([id], cancellationToken);
        if (vehicle is null) return Results.NotFound();
        if (await db.Routes.AnyAsync(route => route.VehicleId == id, cancellationToken))
        {
            return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "El vehículo tiene rutas registradas.");
        }

        db.Vehicles.Remove(vehicle);
        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    private static VehicleResponse ToResponse(Vehicle vehicle) =>
        new(vehicle.Id, vehicle.Marca, vehicle.Modelo, vehicle.Anio, vehicle.Chapa);

    private sealed record VehicleInput(string? Marca, string? Modelo,
        [property: JsonPropertyName("año")] int Anio, string? Chapa);
    private sealed record VehicleResponse(Guid Id, string Marca, string Modelo,
        [property: JsonPropertyName("año")] int Anio, string Chapa);
}
