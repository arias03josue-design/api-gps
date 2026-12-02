namespace WebApi.Application.Coordinates;

/// <summary>
/// Modelo de lectura de una posición registrada.
/// </summary>
public sealed record CoordinateDto(Guid UserId, string RouteId, string Coordinate, DateTimeOffset CreatedAt);
