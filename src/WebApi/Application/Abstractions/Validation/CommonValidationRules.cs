using LiteBus.Messaging.Abstractions;
using WebApi.Domain.Coordinates;

namespace WebApi.Application.Abstractions.Validation;

/// <summary>
/// Reglas de validación compartidas por los comandos y las consultas que identifican
/// un cliente y una ruta, basadas en los límites que define el dominio.
/// </summary>
internal static class CommonValidationRules
{
    public static void ValidateClient(ICollection<ValidationFailure> errors, string? client) =>
        ValidateRequiredText(errors, nameof(ClientCoordinate.Client), client, ClientCoordinate.ClientMaxLength, "El cliente (client)");

    public static void ValidateRouteId(ICollection<ValidationFailure> errors, string? routeId) =>
        ValidateRequiredText(errors, nameof(ClientCoordinate.RouteId), routeId, ClientCoordinate.RouteIdMaxLength, "El identificador de la ruta (routeId)");

    private static void ValidateRequiredText(
        ICollection<ValidationFailure> errors,
        string propertyName,
        string? value,
        int maxLength,
        string displayName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add(new($"{displayName} es obligatorio.", propertyName));
        }
        else if (value.Trim().Length > maxLength)
        {
            errors.Add(new($"{displayName} no puede superar los {maxLength} caracteres.", propertyName));
        }
    }
}
