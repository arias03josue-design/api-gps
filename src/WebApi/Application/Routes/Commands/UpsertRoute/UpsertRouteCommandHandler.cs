using LiteBus.Commands.Abstractions;
using WebApi.Application.Abstractions.Persistence;
using WebApi.Application.Abstractions.Validation;
using WebApi.Domain.Routes;

namespace WebApi.Application.Routes.Commands.UpsertRoute;

internal sealed class UpsertRouteCommandHandler(
    IRouteRepository repository,
    TimeProvider timeProvider) : ICommandHandler<UpsertRouteCommand>
{
    public async Task HandleAsync(UpsertRouteCommand command, CancellationToken cancellationToken)
    {
        // La entidad se crea mediante su fábrica para garantizar las invariantes del dominio.
        var route = DriverRoute.Create(
            command.UserId,
            command.RouteId,
            command.Status,
            updatedAt: timeProvider.GetUtcNow());

        CommonValidationRules.EnsureDriver(await repository.UpsertAsync(route, cancellationToken));
    }
}
