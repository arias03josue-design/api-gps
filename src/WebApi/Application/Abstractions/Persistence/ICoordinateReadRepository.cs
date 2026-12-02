using WebApi.Application.Coordinates;

namespace WebApi.Application.Abstractions.Persistence;

/// <summary>
/// Repositorio de lectura (lado de consultas) de las coordenadas: devuelve directamente
/// modelos de lectura (DTO) proyectados desde la base de datos.
/// </summary>
public interface ICoordinateReadRepository
{
    /// <summary>
    /// Devuelve las posiciones de la ruta <paramref name="routeId"/> del chofer <paramref name="userId"/>,
    /// ordenadas por <c>CreatedAt</c> de la más antigua a la más reciente. Si no hay, devuelve una lista vacía.
    /// </summary>
    Task<IReadOnlyList<CoordinateDto>> ListByRouteAsync(Guid userId, string routeId, CancellationToken cancellationToken);
}
