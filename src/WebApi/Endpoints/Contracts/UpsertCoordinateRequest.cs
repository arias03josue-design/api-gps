namespace WebApi.Endpoints.Contracts;

/// <summary>
/// Posición reportada por un chofer durante una ruta.
/// </summary>
/// <param name="UserId">UUID de un usuario con el rol CHOFER.</param>
/// <param name="RouteId">Identificador de la ruta que está realizando el chofer (obligatorio, máximo 100 caracteres). Ejemplo: "ruta-2026-11-18-001".</param>
/// <param name="Coordinate">Coordenada en grados decimales con el formato "latitud,longitud". Ejemplo: "9.9281,-84.0907".</param>
/// <param name="CreatedAt">Fecha y hora ISO 8601 en que el chofer generó la posición. Ejemplo: "2026-11-18T15:30:00Z".</param>
public sealed record UpsertCoordinateRequest(Guid UserId, string RouteId, string Coordinate, DateTimeOffset CreatedAt);
