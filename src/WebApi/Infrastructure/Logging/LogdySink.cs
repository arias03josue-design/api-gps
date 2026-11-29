using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace WebApi.Infrastructure.Logging;

internal sealed class LogdySink : IBatchedLogEventSink, IDisposable
{
    private readonly Uri _endpoint;
    private readonly HttpClient _client;
    private readonly string _applicationName;
    private readonly RenderedCompactJsonFormatter _formatter = new();

    public LogdySink(Uri endpoint, string apiKey, string applicationName)
    {
        _endpoint = endpoint;
        _applicationName = applicationName;
        var authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        _client = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        })
        {
            Timeout = TimeSpan.FromSeconds(5),
            DefaultRequestHeaders = { Authorization = authorization },
        };
    }

    public async Task EmitBatchAsync(IReadOnlyCollection<LogEvent> batch)
    {
        using var payload = new MemoryStream();
        using (var json = new Utf8JsonWriter(payload))
        using (var formattedLog = new StringWriter())
        {
            json.WriteStartObject();
            json.WriteString("source", _applicationName);
            json.WriteStartArray("logs");

            foreach (var logEvent in batch)
            {
                formattedLog.GetStringBuilder().Clear();
                _formatter.Format(logEvent, formattedLog);

                json.WriteStartObject();
                json.WriteNumber("ts", logEvent.Timestamp.ToUnixTimeMilliseconds());
                json.WritePropertyName("log");
                json.WriteRawValue(formattedLog.ToString());
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        payload.Position = 0;
        using var content = new StreamContent(payload);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        using var response = await _client.PostAsync(_endpoint, content);
        if (response.StatusCode != HttpStatusCode.Accepted)
        {
            throw new HttpRequestException(
                $"Logdy devolvió HTTP {(int)response.StatusCode}. Se esperaba HTTP 202.",
                inner: null,
                response.StatusCode);
        }
    }

    public void Dispose() => _client.Dispose();
}
