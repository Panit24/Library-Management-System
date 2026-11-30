using Library.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Library.Infrastructure.Persistence.Configurations;

internal sealed class AuthorConfiguration : IEntityTypeConfiguration<Author>
{
    public void Configure(EntityTypeBuilder<Author> builder)
    {
        builder.ToTable("authors");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).UseIdentityByDefaultColumn();
        builder.Property(a => a.FirstName).HasMaxLength(100);
        builder.Property(a => a.LastName).HasMaxLength(100).IsRequired();

        // B-tree for ORDER BY last_name, first_name (author sorting).
        builder.HasIndex(a => new { a.LastName, a.FirstName });

        // Trigram GIN indexes make "author contains 'tolk'" (ILIKE '%tolk%') use an index instead of a full scan.
        builder.HasIndex(a => a.LastName, "ix_authors_last_name_trgm").HasDatabaseName("ix_authors_last_name_trgm").HasMethod("gin").HasOperators("gin_trgm_ops");
        builder.HasIndex(a => a.FirstName, "ix_authors_first_name_trgm").HasDatabaseName("ix_authors_first_name_trgm").HasMethod("gin").HasOperators("gin_trgm_ops");
    }
}
