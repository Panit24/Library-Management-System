using Library.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Library.Infrastructure.Persistence.Configurations;

internal sealed class BookConfiguration : IEntityTypeConfiguration<Book>
{
    public void Configure(EntityTypeBuilder<Book> builder)
    {
        builder.ToTable("books", t =>
        {
            // Defence in depth: the domain normalizes ISBNs, the database refuses anything else.
            t.HasCheckConstraint("ck_books_isbn_format", "isbn ~ '^([0-9]{9}[0-9X]|[0-9]{13})$'");
            t.HasCheckConstraint("ck_books_publication_year", "publication_year BETWEEN 1000 AND 9999");
        });

        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).UseIdentityByDefaultColumn();
        builder.Property(b => b.Isbn).HasMaxLength(13).IsRequired();
        builder.Property(b => b.Title).HasMaxLength(300).IsRequired();
        builder.Property(b => b.Description).HasMaxLength(4000);
        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.UpdatedAt).IsRequired();

        // ISBN is unique among NON-deleted books: a withdrawn title can be re-catalogued later
        // while the old row (and its loan history) is preserved.
        builder.HasIndex(b => b.Isbn, "ux_books_isbn_active").HasDatabaseName("ux_books_isbn_active").IsUnique().HasFilter("deleted_at IS NULL");

        // Several indexes on the same column must be NAMED (otherwise EF merges them into one), and the
        // explicit HasDatabaseName stops EFCore.NamingConventions from renaming them back to a clashing name.
        builder.HasIndex(b => b.Title, "ix_books_title").HasDatabaseName("ix_books_title");   // ORDER BY title
        builder.HasIndex(b => b.Title, "ix_books_title_trgm").HasDatabaseName("ix_books_title_trgm").HasMethod("gin").HasOperators("gin_trgm_ops");
        builder.HasIndex(b => b.Isbn, "ix_books_isbn_trgm").HasDatabaseName("ix_books_isbn_trgm").HasMethod("gin").HasOperators("gin_trgm_ops");

        builder.HasOne(b => b.Publisher)
            .WithMany()
            .HasForeignKey(b => b.PublisherId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(b => b.Authors)
            .WithOne()
            .HasForeignKey(ba => ba.BookId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(b => b.Copies)
            .WithOne(c => c.Book)
            .HasForeignKey(c => c.BookId)
            .OnDelete(DeleteBehavior.Restrict);

        // Many-to-many without extra columns: a plain join table, no join entity class needed.
        builder.HasMany(b => b.Categories)
            .WithMany()
            .UsingEntity<Dictionary<string, object>>(
                "book_categories",
                right => right.HasOne<Category>().WithMany().HasForeignKey("category_id").OnDelete(DeleteBehavior.Restrict),
                left => left.HasOne<Book>().WithMany().HasForeignKey("book_id").OnDelete(DeleteBehavior.Cascade),
                join =>
                {
                    join.ToTable("book_categories");
                    join.HasKey("book_id", "category_id");
                    join.HasIndex("category_id"); // "which books are in category X" (filters)
                });

        builder.HasQueryFilter(b => b.DeletedAt == null);
    }
}
