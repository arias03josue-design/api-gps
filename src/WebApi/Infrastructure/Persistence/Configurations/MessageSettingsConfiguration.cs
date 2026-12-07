using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WebApi.Infrastructure.Persistence.Configurations;

internal sealed class MessageSettingsConfiguration : IEntityTypeConfiguration<MessageSettings>
{
    public void Configure(EntityTypeBuilder<MessageSettings> builder)
    {
        builder.ToTable("MessageSettings", table =>
        {
            table.HasCheckConstraint("CK_MessageSettings_Singleton", $"\"Id\" = {MessageSettings.SingletonId}");
            table.HasCheckConstraint("CK_MessageSettings_Minutes", "\"Minutes\" > 0");
        });
        builder.HasKey(settings => settings.Id);
        builder.Property(settings => settings.Id).ValueGeneratedNever();
        builder.Property(settings => settings.PhoneNumber).HasMaxLength(13);
    }
}
