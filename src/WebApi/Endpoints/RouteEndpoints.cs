using WebApi.Endpoints.Contracts;
using WebApi.Endpoints.Mapping;
using LiteBus.Commands.Abstractions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace WebApi.Endpoints;

internal static class RouteEndpoints
{
    public static IEndpointRouteBuilder MapRouteEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(string.Empty)
            .WithTags("Rutas")
            .RequireAuthorization();

        // NSwag toma el resumen, la descripción y las respuestas de los comentarios XML de cada handler.
        group.MapPut("/route", UpsertRouteAsync)
            .WithName("UpsertRoute")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        return app;
    }

    /// <summary>Registra el estado de la ruta de un chofer.</summary>
    /// <remarks>
    /// Para iniciar una ruta, envía Activo y el identificador de un vehículo disponible.
    /// Para finalizarla, envía Completado con el mismo userId y routeId.
    /// </remarks>
    /// <response code="200">Estado de la ruta registrado.</response>
    /// <response code="400">La solicitud no es válida (ver el detalle de "errors").</response>
    /// <response code="401">Falta el header ApiKey o su valor no es válido.</response>
    /// <response code="500">Error inesperado del servidor.</response>
    private static async Task<Ok> UpsertRouteAsync(
        UpsertRouteRequest request,
        ICommandMediator mediator,
        CancellationToken cancellationToken)
    {
        await mediator.SendAsync(request.ToCommand(), cancellationToken);
        return TypedResults.Ok();
    }
}
