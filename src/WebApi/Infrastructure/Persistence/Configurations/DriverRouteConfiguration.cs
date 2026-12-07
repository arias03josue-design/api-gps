using WebApi.Domain.Routes;
using WebApi.Domain.Users;
using WebApi.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WebApi.Infrastructure.Persistence.Configurations;

internal sealed class DriverRouteConfiguration : IEntityTypeConfiguration<DriverRoute>
{
    // Si se cambian estos nombres, actualice también el SQL de RouteRepository.
    public const string TableName = "Routes";

    public void Configure(EntityTypeBuilder<DriverRoute> builder)
    {
        builder.ToTable(TableName);

        builder.HasKey(route => route.Id);

        builder.Property(route => route.Id)
            .ValueGeneratedOnAdd();

        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(route => route.UserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<Vehicle>()
            .WithMany()
            .HasForeignKey(route => route.VehicleId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(route => route.VehicleId)
            .IsUnique()
            .HasFilter($"\"VehicleId\" IS NOT NULL AND \"Status\" = '{nameof(RouteStatus.Activo)}'");

        builder.Property(route => route.RouteId)
            .HasMaxLength(DriverRoute.RouteIdMaxLength)
            .IsRequired();

        builder.Property(route => route.RouteName).HasMaxLength(DriverRoute.RouteNameMaxLength);

        // Se guarda el nombre del estado ("Activo", "Completado") para que la base sea legible
        // y no dependa del valor numérico del enum.
        builder.Property(route => route.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(route => route.UpdatedAt)
            .IsRequired();

        // Una sola ruta por chofer e identificador: hace idempotente el PUT y es el destino
        // del "ON CONFLICT" del upsert.
        builder.HasIndex(route => new { route.UserId, route.RouteId })
            .IsUnique();
    }
}
