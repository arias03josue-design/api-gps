namespace WebApi.Domain.Common;

internal sealed class ConflictException(string message) : Exception(message);
