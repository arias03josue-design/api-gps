using WebApi.Domain.Routes;

namespace WebApi.Endpoints.Contracts;

/// <summary>
/// Estado de la ruta de un chofer.
/// </summary>
/// <param name="RouteId">Identificador de la ruta (obligatorio, máximo 100 caracteres). Es el mismo que se envía en las posiciones. Ejemplo: "ruta-2026-11-18-001".</param>
/// <param name="UserId">UUID del usuario con el rol CHOFER que realiza la ruta.</param>
/// <param name="Status">Estado de la ruta: "Activo" o "Completado".</param>
/// <param name="VehicleId">UUID del vehículo. Es obligatorio al iniciar la ruta.</param>
/// <param name="RouteName">Nombre visible de la ruta. Es independiente del identificador GPS.</param>
public sealed record UpsertRouteRequest(string RouteId, Guid UserId, RouteStatus Status, Guid? VehicleId = null, string? RouteName = null);
