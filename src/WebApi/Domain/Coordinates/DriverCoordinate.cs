using WebApi.Domain.Common;

namespace WebApi.Domain.Coordinates;

/// <summary>
/// Posición reportada por un chofer durante una ruta. Se guardan todas las posiciones
/// (historial completo) para poder reconstruir el recorrido de cada ruta.
/// Dentro de una misma ruta, un chofer tiene como máximo una posición por cada
/// <see cref="CreatedAt"/>. Reenviar la misma lectura la actualiza.
/// </summary>
public sealed class DriverCoordinate
{
    public const int RouteIdMaxLength = 100;
    public const int CoordinateMaxLength = 64;

    // Constructor requerido por EF Core para materializar la entidad.
    private DriverCoordinate()
    {
    }

    private DriverCoordinate(
        Guid userId,
        string routeId,
        GeoCoordinate coordinate,
        DateTimeOffset createdAt,
        DateTimeOffset receivedAt)
    {
        UserId = userId;
        RouteId = routeId;
        Coordinate = coordinate.Value;
        CreatedAt = createdAt;
        ReceivedAt = receivedAt;
    }

    public long Id { get; private set; }

    /// <summary>Identificador del chofer que reporta la posición.</summary>
    public Guid UserId { get; private set; }

    /// <summary>Identificador de la ruta que está realizando el chofer.</summary>
    public string RouteId { get; private set; } = string.Empty;

    /// <summary>Coordenada normalizada con el formato <c>"latitud,longitud"</c>.</summary>
    public string Coordinate { get; private set; } = string.Empty;

    /// <summary>Instante (en UTC) en que el chofer generó la posición.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Instante (en UTC) en que el servidor recibió o actualizó la posición por última vez.</summary>
    public DateTimeOffset ReceivedAt { get; private set; }

    /// <summary>
    /// Crea una posición válida. Los textos se recortan y las fechas se normalizan a UTC.
    /// </summary>
    /// <exception cref="DomainException">Si algún dato viola las reglas del dominio.</exception>
    public static DriverCoordinate Create(
        Guid userId,
        string routeId,
        string coordinate,
        DateTimeOffset createdAt,
        DateTimeOffset receivedAt)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException("El identificador del chofer (userId) es obligatorio.");
        }

        var normalizedRouteId = RequiredText.Normalize(routeId, RouteIdMaxLength, "El identificador de la ruta");

        var geoCoordinate = GeoCoordinate.Parse(coordinate);

        if (geoCoordinate.Value.Length > CoordinateMaxLength)
        {
            throw new DomainException($"La coordenada no puede superar los {CoordinateMaxLength} caracteres.");
        }

        if (createdAt == default)
        {
            throw new DomainException("La fecha de creación de la coordenada es obligatoria.");
        }

        return new DriverCoordinate(
            userId,
            normalizedRouteId,
            geoCoordinate,
            createdAt.ToUniversalTime(),
            receivedAt.ToUniversalTime());
    }
}
