using LiteBus.Commands.Abstractions;

namespace WebApi.Application.Coordinates.Commands.UpsertCoordinate;

/// <summary>
/// Registra una posición del chofer dentro de una ruta. Si ya existe una posición del mismo
/// chofer, en la misma ruta y con el mismo <see cref="CreatedAt"/>, se actualiza
/// (semántica idempotente de PUT); en cualquier otro caso se agrega al historial.
/// </summary>
public sealed record UpsertCoordinateCommand(
    Guid UserId,
    string RouteId,
    string Coordinate,
    DateTimeOffset CreatedAt) : ICommand;
