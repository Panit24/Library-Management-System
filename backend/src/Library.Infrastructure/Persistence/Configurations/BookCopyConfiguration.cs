using Library.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Library.Infrastructure.Persistence.Configurations;

internal sealed class BookCopyConfiguration : IEntityTypeConfiguration<BookCopy>
{
    public void Configure(EntityTypeBuilder<BookCopy> builder)
    {
        builder.ToTable("book_copies", t =>
            t.HasCheckConstraint("ck_book_copies_status", "status IN ('Available', 'OnLoan', 'Maintenance', 'Lost')"));

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).UseIdentityByDefaultColumn();

        // (id, book_id) is unique by definition (id is the PK). Declaring it as an alternate key lets
        // loans reference (copy_id, book_id) with a COMPOSITE foreign key, so a loan's book_id can never
        // disagree with its copy's book. Side effect: a copy can't be moved to another title (correct).
        builder.HasAlternateKey(c => new { c.Id, c.BookId });

        builder.Property(c => c.Barcode).HasMaxLength(50).IsRequired();
        builder.HasIndex(c => c.Barcode, "ux_book_copies_barcode_active").HasDatabaseName("ux_book_copies_barcode_active").IsUnique().HasFilter("deleted_at IS NULL");

        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.AcquiredOn).IsRequired();
        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.UpdatedAt).IsRequired();

        // Availability counts and the status filter: "copies of book X with status Y".
        builder.HasIndex(c => new { c.BookId, c.Status });

        builder.HasOne(c => c.Shelf)
            .WithMany()
            .HasForeignKey(c => c.ShelfId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasQueryFilter(c => c.DeletedAt == null);
    }
}
