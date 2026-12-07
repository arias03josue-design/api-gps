using WebApi.Application.Abstractions.Persistence;
using WebApi.Application.Routes.Commands.UpsertRoute;
using WebApi.Domain.Routes;

namespace WebApi.Application.Routes;

internal sealed class RouteService(IRouteRepository repository, TimeProvider timeProvider)
{
    public Task UpsertAsync(UpsertRouteCommand command, CancellationToken cancellationToken)
    {
        var route = DriverRoute.Create(command.UserId, command.RouteId, command.Status, command.VehicleId,
            updatedAt: timeProvider.GetUtcNow(), routeName: command.RouteName);
        return repository.UpsertAsync(route, cancellationToken);
    }
}
