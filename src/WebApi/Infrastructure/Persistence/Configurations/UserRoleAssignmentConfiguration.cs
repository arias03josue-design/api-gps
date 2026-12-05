using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WebApi.Domain.Users;

namespace WebApi.Infrastructure.Persistence.Configurations;

internal sealed class UserRoleAssignmentConfiguration : IEntityTypeConfiguration<UserRoleAssignment>
{
    public void Configure(EntityTypeBuilder<UserRoleAssignment> builder)
    {
        builder.ToTable("UserRoles", table =>
            table.HasCheckConstraint("CK_UserRoles_Role", "Role IN (0, 1, 2)"));
        builder.HasKey(assignment => new { assignment.UserId, assignment.Role });
        builder.HasIndex(assignment => assignment.UserId).IsUnique();
        builder.HasOne<UserAccount>()
            .WithMany(user => user.RoleAssignments)
            .HasForeignKey(assignment => assignment.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
