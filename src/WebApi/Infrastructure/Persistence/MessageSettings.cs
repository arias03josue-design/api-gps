namespace WebApi.Infrastructure.Persistence;

internal sealed class MessageSettings
{
    public const int SingletonId = 1;
    public const int DefaultMinutes = 30;

    public int Id { get; init; } = SingletonId;
    public int Minutes { get; init; } = DefaultMinutes;
    public string? PhoneNumber { get; init; }
}
