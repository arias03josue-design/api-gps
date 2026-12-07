using LiteBus.Messaging.Abstractions;
using WebApi.Domain.Coordinates;
using WebApi.Domain.Routes;

namespace WebApi.Application.Abstractions.Validation;

/// <summary>
/// Reglas de validación compartidas por los comandos y las consultas que identifican
/// un chofer y una ruta, basadas en los límites que define el dominio.
/// </summary>
internal static class CommonValidationRules
{
    public static void ValidateUserId(ICollection<ValidationFailure> errors, Guid userId)
    {
        if (userId == Guid.Empty)
        {
            errors.Add(new("El identificador del chofer (userId) es obligatorio.", nameof(DriverCoordinate.UserId)));
        }
    }

    public static void ValidateRouteId(ICollection<ValidationFailure> errors, string? routeId) =>
        ValidateRequiredText(errors, nameof(DriverCoordinate.RouteId), routeId, DriverCoordinate.RouteIdMaxLength, "El identificador de la ruta (routeId)");

    public static void ValidateRouteName(ICollection<ValidationFailure> errors, string? routeName)
    {
        if (!DriverRoute.IsValidRouteName(routeName?.Trim() ?? string.Empty))
        {
            errors.Add(new($"Ingresá un nombre de ruta de una sola línea y de hasta {DriverRoute.RouteNameMaxLength} caracteres.",
                nameof(DriverRoute.RouteName)));
        }
    }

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
