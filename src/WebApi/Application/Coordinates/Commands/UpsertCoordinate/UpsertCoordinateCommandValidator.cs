using LiteBus.Commands.Abstractions;
using LiteBus.Messaging.Abstractions;
using WebApi.Application.Abstractions.Validation;
using WebApi.Domain.Coordinates;

namespace WebApi.Application.Coordinates.Commands.UpsertCoordinate;

/// <summary>
/// Valida el comando antes de llegar al manejador y reporta todos los errores a la vez.
/// Reutiliza las reglas del dominio (<see cref="GeoCoordinate"/> y los límites de <see cref="ClientCoordinate"/>).
/// </summary>
internal sealed class UpsertCoordinateCommandValidator : ICommandValidator<UpsertCoordinateCommand>
{
    public Task<Validity> ValidateAsync(UpsertCoordinateCommand command, CancellationToken cancellationToken)
    {
        var errors = new List<ValidationFailure>();

        CommonValidationRules.ValidateClient(errors, command.Client);
        CommonValidationRules.ValidateRouteId(errors, command.RouteId);

        if (string.IsNullOrWhiteSpace(command.Coordinate))
        {
            errors.Add(new("La coordenada es obligatoria.", nameof(command.Coordinate)));
        }
        else if (!GeoCoordinate.TryParse(command.Coordinate, out var coordinate))
        {
            errors.Add(new(
                "La coordenada debe tener el formato 'latitud,longitud' en grados decimales, con latitud entre -90 y 90 " +
                "y longitud entre -180 y 180. Ejemplo: '9.9281,-84.0907'.",
                nameof(command.Coordinate)));
        }
        else if (coordinate.Value.Length > ClientCoordinate.CoordinateMaxLength)
        {
            errors.Add(new($"La coordenada no puede superar los {ClientCoordinate.CoordinateMaxLength} caracteres.", nameof(command.Coordinate)));
        }

        if (command.CreatedAt == default)
        {
            errors.Add(new("La fecha de creación (createdAt) es obligatoria.", nameof(command.CreatedAt)));
        }

        return Task.FromResult(Validity.Invalid(errors));
    }
}
