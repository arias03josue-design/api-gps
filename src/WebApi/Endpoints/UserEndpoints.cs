using Microsoft.AspNetCore.Http.HttpResults;
using WebApi.Application.Abstractions.Persistence;
using WebApi.Application.Users;
using WebApi.Endpoints.Contracts;

namespace WebApi.Endpoints;

internal static class UserEndpoints
{
    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var users = app.MapGroup("/users")
            .WithTags("Usuarios")
            .RequireAuthorization()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        users.MapPost("", CreateAsync).WithName("CreateUser")
            .ProducesProblem(StatusCodes.Status409Conflict);
        users.MapGet("", ListAsync).WithName("ListUsers");
        users.MapGet("/{id:guid}", GetAsync).WithName("GetUser")
            .ProducesProblem(StatusCodes.Status404NotFound);
        users.MapPut("/{id:guid}", UpdateAsync).WithName("UpdateUser")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
        users.MapDelete("/{id:guid}", DeleteAsync).WithName("DeleteUser")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
        users.MapPost("/{id:guid}/roles", AddRolesAsync).WithName("AddUserRoles")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    /// <summary>Crea un usuario que puede iniciar sesión.</summary>
    private static async Task<Results<CreatedAtRoute<UserProfile>, ValidationProblem, ProblemHttpResult>> CreateAsync(
        CreateUserRequest request, UserService users, CancellationToken cancellationToken)
    {
        var username = request.Username?.Trim() ?? string.Empty;
        var errors = UserInputValidation.Validate(username, request.Password, passwordRequired: true);
        if (request.Role is not { } role || !Enum.IsDefined(role)) errors["role"] = ["Elegí un rol válido."];
        if (errors.Count != 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var (result, user) = await users.CreateAsync(username, request.Password, request.Role!.Value, cancellationToken);
        return result == UserWriteResult.Saved
            ? TypedResults.CreatedAtRoute(user, "GetUser", new { id = user.Id })
            : WriteProblem(result);
    }

    /// <summary>Lista los usuarios por nombre.</summary>
    private static async Task<Ok<UserProfile[]>> ListAsync(UserService users, CancellationToken cancellationToken) =>
        TypedResults.Ok(await users.ListAsync(cancellationToken));

    /// <summary>Consulta un usuario por su identificador.</summary>
    private static async Task<Results<Ok<UserProfile>, NotFound>> GetAsync(
        Guid id, UserService users, CancellationToken cancellationToken)
    {
        var user = await users.GetAsync(id, cancellationToken);
        return user is null ? TypedResults.NotFound() : TypedResults.Ok(user);
    }

    /// <summary>Actualiza el nombre de usuario y permite cambiar la contraseña.</summary>
    private static async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> UpdateAsync(
        Guid id, UpdateUserRequest request, UserService users, CancellationToken cancellationToken)
    {
        var username = request.Username?.Trim() ?? string.Empty;
        var errors = UserInputValidation.Validate(username, request.Password, passwordRequired: false);
        if (errors.Count != 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var result = await users.UpdateAsync(id, username, request.Password, cancellationToken);
        return result == UserWriteResult.Saved ? TypedResults.NoContent() : WriteProblem(result);
    }

    /// <summary>Elimina un usuario sin historial GPS e invalida sus tokens.</summary>
    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(
        Guid id, UserService users, CancellationToken cancellationToken)
    {
        var result = await users.DeleteAsync(id, cancellationToken);
        return result == UserWriteResult.Saved ? TypedResults.NoContent() : WriteProblem(result);
    }

    /// <summary>Asigna el rol inicial de una cuenta. Cada cuenta admite un solo rol.</summary>
    private static async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> AddRolesAsync(
        Guid id, AddUserRolesRequest request, UserService users, CancellationToken cancellationToken)
    {
        if (request.Roles is not { Length: 1 } || !Enum.IsDefined(request.Roles[0]))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["roles"] = ["Enviá un solo rol válido: ADMINISTRADOR, OFICINA o CHOFER."],
            });
        }

        var result = await users.SetRoleAsync(id, request.Roles[0], replace: false, cancellationToken);
        return result == UserWriteResult.Saved ? TypedResults.NoContent() : WriteProblem(result);
    }

    internal static ProblemHttpResult WriteProblem(UserWriteResult result) => result switch
    {
        UserWriteResult.NotFound => TypedResults.Problem(
            statusCode: StatusCodes.Status404NotFound, title: "Usuario no encontrado"),
        UserWriteResult.DuplicateUsername => TypedResults.Problem(
            statusCode: StatusCodes.Status409Conflict, title: "El nombre de usuario ya está en uso"),
        UserWriteResult.ConcurrentUpdate => TypedResults.Problem(
            statusCode: StatusCodes.Status409Conflict, title: "El usuario cambió durante la operación"),
        UserWriteResult.HasGpsHistory => TypedResults.Problem(
            statusCode: StatusCodes.Status409Conflict, title: "El usuario tiene rutas o coordenadas registradas"),
        UserWriteResult.RoleAlreadyAssigned => TypedResults.Problem(
            statusCode: StatusCodes.Status409Conflict, title: "La cuenta ya tiene un rol asignado"),
        _ => throw new ArgumentOutOfRangeException(nameof(result)),
    };
}
