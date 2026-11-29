using Serilog;
using Serilog.Configuration;
using Serilog.Debugging;

namespace WebApi.Infrastructure.Logging;

internal static class LogdyLogging
{
    public static LoggerConfiguration WriteToLogdy(
        this LoggerConfiguration logger,
        IConfiguration configuration,
        string applicationName)
    {
        var endpointValue = configuration["Logdy:Endpoint"]?.Trim();
        if (string.IsNullOrEmpty(endpointValue))
        {
            return logger;
        }

        var allowInsecureHttp = configuration.GetValue<bool>("Logdy:AllowInsecureHttp");
        if (!Uri.TryCreate(endpointValue, UriKind.Absolute, out var endpoint)
            || (endpoint.Scheme != Uri.UriSchemeHttps
                && !(endpoint.Scheme == Uri.UriSchemeHttp && (endpoint.IsLoopback || allowInsecureHttp))))
        {
            throw new InvalidOperationException(
                "Logdy:Endpoint debe usar HTTPS. Para HTTP interno, configure Logdy:AllowInsecureHttp.");
        }

        var apiKey = configuration["Logdy:ApiKey"]?.Trim();
        if (string.IsNullOrEmpty(apiKey))
        {
            throw new InvalidOperationException("Configure Logdy:ApiKey para enviar logs a Logdy.");
        }

        SelfLog.Enable(TextWriter.Synchronized(Console.Error));
        return logger.WriteTo.Sink(new LogdySink(endpoint, apiKey, applicationName), new BatchingOptions
        {
            BatchSizeLimit = 50,
            BufferingTimeLimit = TimeSpan.FromSeconds(2),
            QueueLimit = 1000,
            RetryTimeLimit = TimeSpan.FromSeconds(30),
        });
    }
}
