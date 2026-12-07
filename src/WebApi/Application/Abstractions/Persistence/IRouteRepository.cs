using WebApi.Domain.Routes;

namespace WebApi.Application.Abstractions.Persistence;

/// <summary>
/// Repositorio de escritura (lado de comandos) de las rutas.
/// </summary>
public interface IRouteRepository
{
    /// <summary>
    /// Inicia o finaliza la ruta del chofer en una operación atómica e idempotente.
    /// </summary>
    Task UpsertAsync(DriverRoute route, CancellationToken cancellationToken);
}
