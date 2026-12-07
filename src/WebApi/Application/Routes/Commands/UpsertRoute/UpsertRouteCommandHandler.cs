using LiteBus.Commands.Abstractions;

namespace WebApi.Application.Routes.Commands.UpsertRoute;

internal sealed class UpsertRouteCommandHandler(RouteService routes) : ICommandHandler<UpsertRouteCommand>
{
    public Task HandleAsync(UpsertRouteCommand command, CancellationToken cancellationToken) =>
        routes.UpsertAsync(command, cancellationToken);
}
