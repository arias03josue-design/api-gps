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
    public Task<Validity> ValidateAsync(UpsertRouteCommand command, CancellationToken cancellationToken)
    {
        var errors = new List<ValidationFailure>();

        CommonValidationRules.ValidateRouteId(errors, command.RouteId);
        CommonValidationRules.ValidateClient(errors, command.Client);

        if (!Enum.IsDefined(command.Status))
        {
            errors.Add(new(
                $"El estado (status) es obligatorio y debe ser uno de: {string.Join(", ", Enum.GetNames<RouteStatus>())}.",
                nameof(command.Status)));
        }

        return Task.FromResult(Validity.Invalid(errors));
    }
}
