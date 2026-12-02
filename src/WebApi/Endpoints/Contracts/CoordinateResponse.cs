namespace WebApi.Endpoints.Contracts;

/// <summary>
/// Posición registrada.
/// </summary>
/// <param name="UserId">Identificador del chofer.</param>
/// <param name="RouteId">Identificador de la ruta a la que pertenece la posición.</param>
/// <param name="Coordinate">Coordenada con el formato "latitud,longitud".</param>
/// <param name="CreatedAt">Fecha y hora (UTC) en que el chofer generó la posición.</param>
public sealed record CoordinateResponse(Guid UserId, string RouteId, string Coordinate, DateTimeOffset CreatedAt);
