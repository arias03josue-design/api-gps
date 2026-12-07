using WebApi.Endpoints.Contracts;
using WebApi.Endpoints.Mapping;
using LiteBus.Commands.Abstractions;
using Microsoft.AspNetCore.Http.HttpResults;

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
}
