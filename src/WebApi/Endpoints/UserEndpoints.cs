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
        return app;
    }

    /// <summary>Crea una cuenta mediante la clave de servicio. Permite inicializar el primer administrador.</summary>
    private static async Task<Results<Created<UserProfile>, ValidationProblem, ProblemHttpResult>> CreateAsync(
        CreateUserRequest request, UserService users, CancellationToken cancellationToken)
    {
        var username = request.Username?.Trim() ?? string.Empty;
        var nombre = request.Nombre?.Trim() ?? username;
        var errors = UserInputValidation.Validate(username, request.Password, passwordRequired: true);
        UserInputValidation.ValidateNombre(errors, nombre);
        if (request.Role is not { } role || !Enum.IsDefined(role)) errors["role"] = ["Elegí un rol válido."];
        if (errors.Count != 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var (result, user) = await users.CreateAsync(username, nombre, request.Password, request.Role!.Value, cancellationToken);
        return result == UserWriteResult.Saved
            ? TypedResults.Created((string?)null, user)
            : WriteProblem(result);
    }

    internal static ProblemHttpResult WriteProblem(UserWriteResult result) => result switch
    {
        UserWriteResult.NotFound => TypedResults.Problem(
            statusCode: StatusCodes.Status404NotFound, title: "Usuario no encontrado"),
        UserWriteResult.DuplicateUsername => TypedResults.Problem(
            statusCode: StatusCodes.Status409Conflict, title: "El nombre de usuario ya está en uso"),
        UserWriteResult.ConcurrentUpdate => TypedResults.Problem(
            statusCode: StatusCodes.Status409Conflict, title: "El usuario cambió durante la operación"),
        _ => throw new ArgumentOutOfRangeException(nameof(result)),
    };
}
