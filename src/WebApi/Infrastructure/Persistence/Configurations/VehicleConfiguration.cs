using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WebApi.Domain.Vehicles;

namespace WebApi.Infrastructure.Persistence.Configurations;

internal sealed class VehicleConfiguration : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> builder)
    {
        builder.ToTable("Vehicles");
        builder.HasKey(vehicle => vehicle.Id);
        builder.Property(vehicle => vehicle.Id).ValueGeneratedNever();
        builder.Property(vehicle => vehicle.Marca).HasMaxLength(Vehicle.TextMaxLength);
        builder.Property(vehicle => vehicle.Modelo).HasMaxLength(Vehicle.TextMaxLength);
        builder.Property(vehicle => vehicle.Chapa).HasMaxLength(Vehicle.PlateMaxLength);
        builder.HasIndex(vehicle => vehicle.Chapa).IsUnique();
    }
}
