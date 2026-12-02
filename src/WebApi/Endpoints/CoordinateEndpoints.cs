using WebApi.Endpoints.Contracts;
using WebApi.Endpoints.Mapping;
using LiteBus.Commands.Abstractions;
using LiteBus.Queries.Abstractions;
using WebApi.Application.Coordinates.Queries.GetCoordinates;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace WebApi.Endpoints;

internal static class CoordinateEndpoints
{
    public static IEndpointRouteBuilder MapCoordinateEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(string.Empty)
            .WithTags("Coordenadas")
            .RequireAuthorization();

        // NSwag toma el resumen, la descripción, los parámetros y las respuestas de los comentarios XML de cada handler.
        group.MapPut("/coordinate", UpsertCoordinateAsync)
            .WithName("UpsertCoordinate")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapGet("/coordinate", GetCoordinatesAsync)
            .WithName("GetCoordinates")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        return app;
    }

    /// <summary>Registra una posición del chofer dentro de una ruta.</summary>
    /// <remarks>
    /// Cada posición enviada se agrega al historial de la ruta indicada en routeId. La operación es
    /// idempotente: si se reenvía una posición con el mismo userId, routeId y createdAt (mismo instante,
    /// aunque se envíe con otra zona horaria), se actualiza en lugar de duplicarse.
    /// </remarks>
    /// <response code="200">Posición registrada.</response>
    /// <response code="400">La solicitud no es válida (ver el detalle de "errors").</response>
    /// <response code="401">Falta el header ApiKey o su valor no es válido.</response>
    /// <response code="500">Error inesperado del servidor.</response>
    private static async Task<Ok> UpsertCoordinateAsync(
        UpsertCoordinateRequest request,
        ICommandMediator mediator,
        CancellationToken cancellationToken)
    {
        await mediator.SendAsync(request.ToCommand(), cancellationToken);
        return TypedResults.Ok();
    }

    /// <summary>Lista las posiciones de una ruta de un chofer.</summary>
    /// <remarks>
    /// Devuelve las posiciones de la ruta indicada ordenadas por createdAt, de la más antigua a la más
    /// reciente. userId debe identificar a un usuario con el rol CHOFER. routeId distingue mayúsculas
    /// y minúsculas. Si la ruta no tiene posiciones, devuelve una lista vacía.
    /// </remarks>
    /// <param name="userId">Identificador del chofer.</param>
    /// <param name="routeId">Identificador de la ruta.</param>
    /// <param name="mediator">Mediador de consultas inyectado por la aplicación.</param>
    /// <param name="cancellationToken">Se cancela si el chofer aborta la petición.</param>
    /// <response code="200">Posiciones de la ruta (lista vacía si no hay).</response>
    /// <response code="400">El usuario no tiene el rol CHOFER o los parámetros son inválidos.</response>
    /// <response code="401">Falta el header ApiKey o su valor no es válido.</response>
    /// <response code="500">Error inesperado del servidor.</response>
    private static async Task<Ok<IReadOnlyList<CoordinateResponse>>> GetCoordinatesAsync(
        [FromQuery] Guid? userId,
        [FromQuery] string? routeId,
        IQueryMediator mediator,
        CancellationToken cancellationToken)
    {
        // Se reciben como opcionales para que, si faltan, responda la validación de la capa de aplicación
        // con el mismo formato de errores que el PUT (y no el 400 genérico de ASP.NET Core).
        var query = new GetCoordinatesQuery(userId ?? Guid.Empty, routeId ?? string.Empty);
        var coordinates = await mediator.QueryAsync(query, cancellationToken);
        return TypedResults.Ok(coordinates.ToResponses());
    }
}
