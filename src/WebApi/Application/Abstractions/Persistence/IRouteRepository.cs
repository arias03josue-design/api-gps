using WebApi.Domain.Routes;

namespace WebApi.Application.Abstractions.Persistence;

/// <summary>
/// Repositorio de escritura (lado de comandos) de las rutas.
/// </summary>
public interface IRouteRepository
{
    /// <summary>
    /// Inserta la ruta o, si ya existe una del mismo chofer con el mismo identificador de ruta,
    /// actualiza su estado. La operación es atómica e idempotente.
    /// </summary>
    Task<bool> UpsertAsync(DriverRoute route, CancellationToken cancellationToken);
}
