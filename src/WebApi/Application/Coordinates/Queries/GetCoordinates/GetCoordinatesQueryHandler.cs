using LiteBus.Queries.Abstractions;
using WebApi.Application.Abstractions.Persistence;

namespace WebApi.Application.Coordinates.Queries.GetCoordinates;

internal sealed class GetCoordinatesQueryHandler(ICoordinateReadRepository repository)
    : IQueryHandler<GetCoordinatesQuery, IReadOnlyList<CoordinateDto>>
{
    public Task<IReadOnlyList<CoordinateDto>> HandleAsync(GetCoordinatesQuery query, CancellationToken cancellationToken) =>
        // Se recortan los espacios igual que al guardar (ClientCoordinate.Create).
        repository.ListByRouteAsync(query.Client.Trim(), query.RouteId.Trim(), cancellationToken);
}
