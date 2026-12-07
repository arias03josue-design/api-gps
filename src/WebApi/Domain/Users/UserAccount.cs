using WebApi.Domain.Common;

namespace WebApi.Domain.Users;

internal sealed class UserAccount
{
    public const int UsernameMinLength = 3;
    public const int UsernameMaxLength = 64;
    public const int NombreMaxLength = 120;
    public const int PasswordMinLength = 12;
    public const int PasswordMaxLength = 128;

    private UserAccount()
    {
    }

    public UserAccount(string username)
    {
        Id = Guid.NewGuid();
        SetUsername(username);
        Nombre = username;
        Version = Guid.NewGuid();
    }

    public Guid Id { get; private set; }
    public string Username { get; private set; } = string.Empty;
    public string Nombre { get; private set; } = string.Empty;
    public string NormalizedUsername { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public Guid Version { get; private set; }
    public ICollection<UserRoleAssignment> RoleAssignments { get; } = [];

    public void Update(string username, string passwordHash)
    {
        SetUsername(username);
        PasswordHash = passwordHash;
        Version = Guid.NewGuid();
    }

    public static string NormalizeUsername(string username) => username.ToUpperInvariant();

    public void ChangeNombre(string nombre) => Nombre = RequiredText.Normalize(nombre, NombreMaxLength, "El nombre");

    private void SetUsername(string username)
    {
        Username = username;
        NormalizedUsername = NormalizeUsername(username);
    }
}
