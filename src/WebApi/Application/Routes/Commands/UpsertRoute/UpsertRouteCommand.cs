using LiteBus.Commands.Abstractions;
using WebApi.Domain.Routes;

namespace WebApi.Application.Routes.Commands.UpsertRoute;

/// <summary>
/// Registra el estado de la ruta de un chofer. Si ya existe una ruta con el mismo
/// <see cref="UserId"/> y <see cref="RouteId"/>, se actualiza su estado (semántica idempotente de PUT).
/// </summary>
public sealed record UpsertRouteCommand(string RouteId, Guid UserId, RouteStatus Status, Guid? VehicleId, string? RouteName) : ICommand;
