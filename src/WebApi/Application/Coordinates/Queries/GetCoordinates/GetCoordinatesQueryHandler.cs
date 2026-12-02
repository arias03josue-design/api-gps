using LiteBus.Queries.Abstractions;
using WebApi.Application.Abstractions.Persistence;
using WebApi.Application.Abstractions.Validation;
using WebApi.Domain.Users;

namespace WebApi.Application.Coordinates.Queries.GetCoordinates;

internal sealed class GetCoordinatesQueryHandler(ICoordinateReadRepository repository, IUserRepository users)
    : IQueryHandler<GetCoordinatesQuery, IReadOnlyList<CoordinateDto>>
{
    public async Task<IReadOnlyList<CoordinateDto>> HandleAsync(GetCoordinatesQuery query, CancellationToken cancellationToken)
    {
        CommonValidationRules.EnsureDriver(await users.HasRoleAsync(query.UserId, UserRole.CHOFER, cancellationToken));
        return await repository.ListByRouteAsync(query.UserId, query.RouteId.Trim(), cancellationToken);
    }
}
