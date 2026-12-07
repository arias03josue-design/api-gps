using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WebApi.Domain.Users;

namespace WebApi.Infrastructure.Persistence.Configurations;

internal sealed class UserAccountConfiguration : IEntityTypeConfiguration<UserAccount>
{
    public void Configure(EntityTypeBuilder<UserAccount> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(user => user.Id);
        builder.Property(user => user.Id).ValueGeneratedNever();
        builder.Property(user => user.Username).HasMaxLength(UserAccount.UsernameMaxLength);
        builder.Property(user => user.Nombre).HasMaxLength(UserAccount.NombreMaxLength);
        builder.Property(user => user.NormalizedUsername).HasMaxLength(UserAccount.UsernameMaxLength);
        builder.HasIndex(user => user.NormalizedUsername).IsUnique();
        builder.Property(user => user.Version).IsConcurrencyToken();
    }
}
