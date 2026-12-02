using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;
using WebApi.Endpoints.ErrorHandling;
using WebApi.Endpoints.OpenApi;
using WebApi.Endpoints.Security;
using NSwag;

namespace WebApi.Endpoints;

internal static class DependencyInjection
{
    public static IServiceCollection AddPresentation(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();

        // Ante un JSON inválido se lanza BadHttpRequestException para que GlobalExceptionHandler
        // responda con un ProblemDetails descriptivo (por defecto sería un 400 sin detalle).
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

        // Los enums viajan como texto ("Activo", "Completado"); no se aceptan sus valores numéricos.
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

        var dataProtection = services.AddDataProtection().SetApplicationName("api-gps");
        var keysPath = configuration["Authentication:DataProtectionKeysPath"];
        if (!string.IsNullOrWhiteSpace(keysPath))
        {
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
        }

        services.AddApiKeyAuthentication(configuration)
            .AddBearerToken(AuthEndpoints.Scheme, options => options.BearerTokenExpiration = TimeSpan.FromHours(1));
        services.AddAuthorization();
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddFixedWindowLimiter(AuthEndpoints.LoginRateLimit, limiter =>
            {
                limiter.PermitLimit = 60;
                limiter.Window = TimeSpan.FromMinutes(1);
            });
        });

        services.AddEndpointsApiExplorer();
        services.AddNSwagDocument(configuration);

        return services;
    }

    private static AuthenticationBuilder AddApiKeyAuthentication(
        this IServiceCollection services, IConfiguration configuration)
    {
        var authentication = services
            .AddAuthentication(ApiKeyAuthenticationDefaults.AuthenticationScheme)
            .AddScheme<ApiKeyAuthenticationOptions, ApiKeyAuthenticationHandler>(
                ApiKeyAuthenticationDefaults.AuthenticationScheme,
                configureOptions: null);

        // La aplicación no arranca si la clave no está configurada (falla rápido y de forma explícita).
        services
            .AddOptions<ApiKeyAuthenticationOptions>(ApiKeyAuthenticationDefaults.AuthenticationScheme)
            .Bind(configuration.GetSection(ApiKeyAuthenticationDefaults.ConfigurationSection))
            .Validate(options => !string.IsNullOrWhiteSpace(options.HeaderName),
                "Debe configurar el header de la ApiKey en 'ApiKey:HeaderName'.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Value),
                "Debe configurar la ApiKey en 'ApiKey:Value' (variable de entorno ApiKey__Value).")
            .ValidateOnStart();

        return authentication;
    }

    private static IServiceCollection AddNSwagDocument(this IServiceCollection services, IConfiguration configuration)
    {
        var headerName = configuration[$"{ApiKeyAuthenticationDefaults.ConfigurationSection}:HeaderName"];

        if (string.IsNullOrWhiteSpace(headerName))
        {
            headerName = ApiKeyAuthenticationDefaults.DefaultHeaderName;
        }

        services.AddOpenApiDocument(settings =>
        {
            settings.DocumentName = "v1";
            settings.Title = "API GPS";
            settings.Version = "v1";
            settings.Description = "API para registrar y consultar las coordenadas GPS reportadas por los clientes y registrar el estado de sus rutas.";

            settings.AddSecurity(ApiKeyAuthenticationDefaults.AuthenticationScheme, new OpenApiSecurityScheme
            {
                Type = OpenApiSecuritySchemeType.ApiKey,
                In = OpenApiSecurityApiKeyLocation.Header,
                Name = headerName,
                Description = $"Clave de acceso enviada en el header '{headerName}'.",
            });
            settings.AddSecurity(AuthEndpoints.Scheme, new OpenApiSecurityScheme
            {
                Type = OpenApiSecuritySchemeType.Http,
                Scheme = "bearer",
                Description = "Token obtenido mediante POST /auth/login.",
            });

            settings.OperationProcessors.Add(new AuthenticationOperationProcessor());

            settings.SchemaSettings.SchemaProcessors.Add(new RequireNonNullablePropertiesSchemaProcessor());

            // Documenta como obligatorio todo parámetro sin valor por defecto. client y routeId del GET se
            // reciben como string? (para validarlos en la capa de aplicación) pero son obligatorios.
            settings.RequireParametersWithoutDefault = true;
        });

        return services;
    }
}
