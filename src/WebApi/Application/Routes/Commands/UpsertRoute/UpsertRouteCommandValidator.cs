using LiteBus.Commands.Abstractions;
using LiteBus.Messaging.Abstractions;
using WebApi.Application.Abstractions.Validation;
using WebApi.Domain.Routes;

namespace WebApi.Application.Routes.Commands.UpsertRoute;

/// <summary>
/// Valida el comando antes de llegar al manejador y reporta todos los errores a la vez.
/// </summary>
internal sealed class UpsertRouteCommandValidator : ICommandValidator<UpsertRouteCommand>
{
    public Task<Validity> ValidateAsync(UpsertRouteCommand command, CancellationToken cancellationToken) =>
        Task.FromResult(Validity.Invalid(GetErrors(command)));

    public static List<ValidationFailure> GetErrors(UpsertRouteCommand command)
    {
        var errors = new List<ValidationFailure>();

        CommonValidationRules.ValidateRouteId(errors, command.RouteId);
        CommonValidationRules.ValidateUserId(errors, command.UserId);
        if (command.RouteName is not null)
        {
            CommonValidationRules.ValidateRouteName(errors, command.RouteName);
        }

        if (command.VehicleId == Guid.Empty || (command.Status == RouteStatus.Activo && command.VehicleId is null))
        {
            errors.Add(new("Elegí un vehículo válido para la ruta.", nameof(command.VehicleId)));
        }

        if (!Enum.IsDefined(command.Status))
        {
            errors.Add(new(
                $"El estado (status) es obligatorio y debe ser uno de: {string.Join(", ", Enum.GetNames<RouteStatus>())}.",
                nameof(command.Status)));
        }

        return errors;
    }
}
