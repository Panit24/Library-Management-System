using Library.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Library.Infrastructure.Persistence.Configurations;

internal sealed class BookAuthorConfiguration : IEntityTypeConfiguration<BookAuthor>
{
    public void Configure(EntityTypeBuilder<BookAuthor> builder)
    {
        builder.ToTable("book_authors", t => t.HasCheckConstraint("ck_book_authors_order_positive", "author_order >= 1"));
        builder.HasKey(ba => new { ba.BookId, ba.AuthorId });

        // Exactly one primary author (order 1), one secondary (order 2), ... per book.
        builder.HasIndex(ba => new { ba.BookId, ba.AuthorOrder }).IsUnique();

        builder.HasOne(ba => ba.Author)
            .WithMany()
            .HasForeignKey(ba => ba.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
