using LiteBus.Commands.Abstractions;
using WebApi.Application.Abstractions.Persistence;
using WebApi.Domain.Coordinates;

namespace WebApi.Application.Coordinates.Commands.UpsertCoordinate;

internal sealed class UpsertCoordinateCommandHandler(
    ICoordinateRepository repository,
    TimeProvider timeProvider) : ICommandHandler<UpsertCoordinateCommand>
{
    public Task HandleAsync(UpsertCoordinateCommand command, CancellationToken cancellationToken)
    {
        // La entidad se crea mediante su fábrica para garantizar las invariantes del dominio.
        var coordinate = ClientCoordinate.Create(
            command.Client,
            command.RouteId,
            command.Coordinate,
            command.CreatedAt,
            receivedAt: timeProvider.GetUtcNow());

        return repository.UpsertAsync(coordinate, cancellationToken);
    }
}
