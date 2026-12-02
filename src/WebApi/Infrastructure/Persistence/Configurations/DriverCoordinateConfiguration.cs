using WebApi.Domain.Coordinates;
using WebApi.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WebApi.Infrastructure.Persistence.Configurations;

internal sealed class DriverCoordinateConfiguration : IEntityTypeConfiguration<DriverCoordinate>
{
    // Si se cambian estos nombres, actualice también el SQL de CoordinateRepository.
    public const string TableName = "Coordinates";

    public void Configure(EntityTypeBuilder<DriverCoordinate> builder)
    {
        builder.ToTable(TableName);

        builder.HasKey(coordinate => coordinate.Id);

        builder.Property(coordinate => coordinate.Id)
            .ValueGeneratedOnAdd();

        builder.HasOne<UserAccount>()
            .WithMany()
            .HasForeignKey(coordinate => coordinate.UserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.Property(coordinate => coordinate.RouteId)
            .HasMaxLength(DriverCoordinate.RouteIdMaxLength)
            .IsRequired();

        builder.Property(coordinate => coordinate.Coordinate)
            .HasMaxLength(DriverCoordinate.CoordinateMaxLength)
            .IsRequired();

        builder.Property(coordinate => coordinate.CreatedAt)
            .IsRequired();

        builder.Property(coordinate => coordinate.ReceivedAt)
            .IsRequired();

        // Una sola posición por chofer, ruta e instante: hace idempotente el PUT, es el destino
        // del "ON CONFLICT" del upsert y acelera la lectura de una ruta en orden cronológico.
        builder.HasIndex(coordinate => new { coordinate.UserId, coordinate.RouteId, coordinate.CreatedAt })
            .IsUnique();
    }
}
