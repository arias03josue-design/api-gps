using Serilog;
using WebApi.Application;
using WebApi.Endpoints;
using WebApi.Infrastructure;
using WebApi.Infrastructure.Logging;
using WebApi.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);
var configuredApplicationName = builder.Configuration["Logging:ApplicationName"]?.Trim();
var applicationName = string.IsNullOrEmpty(configuredApplicationName) ? "api-gps" : configuredApplicationName;

builder.Services.AddSerilog((services, logger) => logger
    .Enrich.WithProperty("ApplicationName", applicationName)
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .WriteToLogdy(builder.Configuration, applicationName));

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddPresentation(builder.Configuration);

var app = builder.Build();

// Crea la base de datos o aplica las migraciones pendientes, conservando los datos existentes.
await app.Services.InitializeDatabaseAsync();

app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Configuration.GetValue("Swagger:Enabled", defaultValue: true))
{
    app.UseOpenApi();                                     // /swagger/v1/swagger.json
    app.UseSwaggerUi(settings => settings.PersistAuthorization = true); // /swagger
    app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthChecks("/health");
app.MapCoordinateEndpoints();
app.MapRouteEndpoints();
app.MapUserEndpoints();
app.MapAuthEndpoints();
app.MapMessageSettingsEndpoints();
app.MapPanelEndpoints();
app.MapDriverEndpoints();
app.MapOfficeSmsEndpoints();

await app.RunAsync();
