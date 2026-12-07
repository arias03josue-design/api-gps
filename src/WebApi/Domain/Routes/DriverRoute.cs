using WebApi.Domain.Common;
using WebApi.Domain.Coordinates;

namespace WebApi.Domain.Routes;

/// <summary>
/// Ruta que realiza un chofer y su estado actual. Hay una sola ruta por chofer e identificador
/// de ruta: reenviarla actualiza su estado en lugar de duplicarla.
/// </summary>
public sealed class DriverRoute
{
    public const int RouteIdMaxLength = DriverCoordinate.RouteIdMaxLength;

    // Constructor requerido por EF Core para materializar la entidad.
    private DriverRoute()
    {
    }

    private DriverRoute(Guid userId, string routeId, RouteStatus status, Guid? vehicleId, DateTimeOffset updatedAt)
    {
        UserId = userId;
        RouteId = routeId;
        Status = status;
        VehicleId = vehicleId;
        UpdatedAt = updatedAt;
    }

    public long Id { get; private set; }

    /// <summary>Identificador del chofer que realiza la ruta.</summary>
    public Guid UserId { get; private set; }

    /// <summary>Identificador de la ruta (el mismo que usan sus posiciones).</summary>
    public string RouteId { get; private set; } = string.Empty;

    public RouteStatus Status { get; private set; }
    public Guid? VehicleId { get; private set; }

    /// <summary>Instante (en UTC) en que el servidor recibió el estado por última vez.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>
    /// Crea una ruta válida. Los textos se recortan y la fecha se normaliza a UTC.
    /// </summary>
    /// <exception cref="DomainException">Si algún dato viola las reglas del dominio.</exception>
    public static DriverRoute Create(Guid userId, string routeId, RouteStatus status, Guid? vehicleId, DateTimeOffset updatedAt)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("El identificador del chofer (userId) es obligatorio.");
        }

        var normalizedRouteId = RequiredText.Normalize(routeId, RouteIdMaxLength, "El identificador de la ruta");

        if (!Enum.IsDefined(status))
        {
            throw new DomainException($"El estado de la ruta no es válido. Valores posibles: {string.Join(", ", Enum.GetNames<RouteStatus>())}.");
        }

        if (status == RouteStatus.Activo && (vehicleId is null || vehicleId == Guid.Empty))
        {
            throw new DomainException("El identificador del vehículo (vehicleId) es obligatorio para iniciar una ruta.");
        }

        return new DriverRoute(userId, normalizedRouteId, status, vehicleId, updatedAt.ToUniversalTime());
    }

    internal void AssignVehicle(Guid vehicleId, DateTimeOffset updatedAt)
    {
        VehicleId = vehicleId;
        UpdatedAt = updatedAt;
    }

    internal void Complete(DateTimeOffset updatedAt)
    {
        Status = RouteStatus.Completado;
        UpdatedAt = updatedAt;
    }
}
