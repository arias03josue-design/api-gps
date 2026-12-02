using LiteBus.Messaging.Abstractions;
using LiteBus.Queries.Abstractions;
using WebApi.Application.Abstractions.Validation;

namespace WebApi.Application.Coordinates.Queries.GetCoordinates;

/// <summary>
/// Exige el chofer y la ruta que se quieren consultar.
/// </summary>
internal sealed class GetCoordinatesQueryValidator : IQueryValidator<GetCoordinatesQuery>
{
    public Task<Validity> ValidateAsync(GetCoordinatesQuery query, CancellationToken cancellationToken)
    {
        var errors = new List<ValidationFailure>();

        CommonValidationRules.ValidateUserId(errors, query.UserId);
        CommonValidationRules.ValidateRouteId(errors, query.RouteId);

        return Task.FromResult(Validity.Invalid(errors));
    }
}
