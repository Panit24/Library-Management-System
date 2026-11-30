using Library.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Library.Infrastructure.Persistence.Configurations;

internal sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("roles");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever(); // fixed ids, referenced from code (Role.AdminId ...)
        builder.Property(r => r.Name).HasMaxLength(50).IsRequired();
        builder.HasIndex(r => r.Name).IsUnique();

        // Reference data belongs in the migration: every environment gets identical roles.
        builder.HasData(
            new Role(Role.AdminId, RoleNames.Admin),
            new Role(Role.LibrarianId, RoleNames.Librarian),
            new Role(Role.MemberId, RoleNames.Member));
    }
}
