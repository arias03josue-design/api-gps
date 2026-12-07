using WebApi.Application.Abstractions.Persistence;
using WebApi.Domain.Common;
using WebApi.Domain.Routes;
using WebApi.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace WebApi.Infrastructure.Persistence.Repositories;

internal sealed class RouteRepository(GpsDbContext dbContext) : IRouteRepository
{
    public async Task UpsertAsync(DriverRoute route, CancellationToken cancellationToken)
    {
        await using var transaction = dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;
        var existing = await dbContext.Routes.SingleOrDefaultAsync(
            item => item.UserId == route.UserId && item.RouteId == route.RouteId, cancellationToken);

        if (route.Status == RouteStatus.Activo)
        {
            await StartAsync(route, existing, cancellationToken);
        }
        else
        {
            await CompleteAsync(route, existing, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }

    private async Task StartAsync(DriverRoute route, DriverRoute? existing, CancellationToken cancellationToken)
    {
        if (!await dbContext.Users.AnyAsync(user => user.Id == route.UserId &&
            user.RoleAssignments.Any(assignment => assignment.Role == UserRole.CHOFER), cancellationToken))
        {
            throw new DomainException("El userId debe corresponder a un usuario con el rol CHOFER.");
        }

        if (existing?.Status == RouteStatus.Completado)
        {
            throw new ConflictException("La ruta ya está finalizada.");
        }

        var vehicleId = route.VehicleId!.Value;
        if (existing?.VehicleId is { } assigned)
        {
            if (assigned != vehicleId)
            {
                throw new ConflictException("La ruta ya tiene otro vehículo asignado.");
            }
            return;
        }

        if (!await dbContext.Vehicles.AnyAsync(vehicle => vehicle.Id == vehicleId, cancellationToken))
        {
            throw new DomainException("El vehículo indicado no existe.");
        }
        if (await dbContext.Routes.AnyAsync(item => item.VehicleId == vehicleId &&
            item.Status == RouteStatus.Activo, cancellationToken))
        {
            throw new ConflictException("El vehículo ya está en una ruta en progreso.");
        }

        if (existing is null)
        {
            dbContext.Routes.Add(route);
        }
        else
        {
            existing.AssignVehicle(vehicleId, route.UpdatedAt, route.RouteName);
        }
    }

    private async Task CompleteAsync(DriverRoute route, DriverRoute? existing, CancellationToken cancellationToken)
    {
        if (route.VehicleId is not null && route.VehicleId != existing?.VehicleId)
        {
            throw new ConflictException("El vehículo indicado no coincide con el de la ruta.");
        }

        if (existing is not null)
        {
            if (existing.Status == RouteStatus.Activo)
            {
                existing.Complete(route.UpdatedAt);
            }
            return;
        }

        // Permite cerrar los recorridos históricos que solo tenían posiciones.
        if (!await dbContext.Coordinates.AnyAsync(coordinate => coordinate.UserId == route.UserId &&
            coordinate.RouteId == route.RouteId, cancellationToken))
        {
            throw new ConflictException("Iniciá la ruta antes de finalizarla.");
        }

        dbContext.Routes.Add(route);
    }
}
