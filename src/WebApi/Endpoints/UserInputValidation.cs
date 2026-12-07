using WebApi.Domain.Users;

namespace WebApi.Endpoints;

internal static class UserInputValidation
{
    public static void ValidateNombre(Dictionary<string, string[]> errors, string nombre)
    {
        if (nombre.Length is 0 or > UserAccount.NombreMaxLength || nombre.Any(char.IsControl))
        {
            errors["nombre"] = [$"Ingresá un nombre de una sola línea y de hasta {UserAccount.NombreMaxLength} caracteres."];
        }
    }

    public static Dictionary<string, string[]> Validate(string username, string? password, bool passwordRequired)
    {
        var errors = new Dictionary<string, string[]>();
        if (username.Length is < UserAccount.UsernameMinLength or > UserAccount.UsernameMaxLength ||
            !username.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-'))
        {
            errors["username"] =
                [$"El nombre de usuario debe tener entre {UserAccount.UsernameMinLength} y {UserAccount.UsernameMaxLength} caracteres. Usá letras de la A a la Z, números, puntos, guiones o guiones bajos."];
        }

        if ((passwordRequired || password is not null) &&
            (string.IsNullOrWhiteSpace(password) ||
             password.Length is < UserAccount.PasswordMinLength or > UserAccount.PasswordMaxLength))
        {
            errors["password"] =
                [$"La contraseña debe tener entre {UserAccount.PasswordMinLength} y {UserAccount.PasswordMaxLength} caracteres y contener al menos un carácter distinto de un espacio."];
        }

        return errors;
    }
}
