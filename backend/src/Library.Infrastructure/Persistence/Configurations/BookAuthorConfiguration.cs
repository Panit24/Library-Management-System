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

        // "One author per position per book" is enforced by the constraint ux_book_authors_book_order, created as
        // DEFERRABLE INITIALLY DEFERRED in migration AuthorOrderDeferrableUnique (EF Core can't model deferrable
        // constraints). Deferred = checked at COMMIT, so swapping two authors' order in one transaction works.

        builder.HasOne(ba => ba.Author)
            .WithMany()
            .HasForeignKey(ba => ba.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
