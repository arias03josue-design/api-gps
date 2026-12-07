using WebApi.Domain.Coordinates;
using WebApi.Domain.Routes;
using WebApi.Domain.Users;
using WebApi.Domain.Vehicles;
using WebApi.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;

namespace WebApi.Infrastructure.Persistence;

public sealed class GpsDbContext(DbContextOptions<GpsDbContext> options) : DbContext(options)
{
    public DbSet<DriverCoordinate> Coordinates => Set<DriverCoordinate>();

    public DbSet<DriverRoute> Routes => Set<DriverRoute>();
    internal DbSet<UserAccount> Users => Set<UserAccount>();
    internal DbSet<Vehicle> Vehicles => Set<Vehicle>();
    internal DbSet<MessageSettings> MessageSettings => Set<MessageSettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GpsDbContext).Assembly);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // SQLite no tiene un tipo nativo para DateTimeOffset y EF Core no puede ordenar ni comparar
        // ese tipo en SQL. Se guarda como fecha UTC en texto ISO-8601, que sí se ordena correctamente.
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>();
    }
}
