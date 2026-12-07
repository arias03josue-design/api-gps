using LiteBus.Commands.Abstractions;
using WebApi.Application.Abstractions.Persistence;
using WebApi.Domain.Common;
using WebApi.Domain.Coordinates;

namespace WebApi.Application.Coordinates.Commands.UpsertCoordinate;

internal sealed class UpsertCoordinateCommandHandler(
    ICoordinateRepository repository,
    TimeProvider timeProvider) : ICommandHandler<UpsertCoordinateCommand>
{
    public async Task HandleAsync(UpsertCoordinateCommand command, CancellationToken cancellationToken)
    {
        // La entidad se crea mediante su fábrica para garantizar las invariantes del dominio.
        var coordinate = DriverCoordinate.Create(
            command.UserId,
            command.RouteId,
            command.Coordinate,
            command.CreatedAt,
            receivedAt: timeProvider.GetUtcNow());

        if (!await repository.UpsertAsync(coordinate, cancellationToken))
        {
            throw new DomainException("El userId debe corresponder a un chofer con esa ruta registrada.");
        }
    }
}
