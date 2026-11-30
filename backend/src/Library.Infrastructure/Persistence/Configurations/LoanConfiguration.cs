using Library.Domain.Circulation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Library.Infrastructure.Persistence.Configurations;

internal sealed class LoanConfiguration : IEntityTypeConfiguration<Loan>
{
    public void Configure(EntityTypeBuilder<Loan> builder)
    {
        builder.ToTable("loans", t =>
        {
            t.HasCheckConstraint("ck_loans_status", "status IN ('Active', 'Returned')");
            // A loan is "Returned" exactly when the return event has been recorded.
            t.HasCheckConstraint(
                "ck_loans_return_consistency",
                "(status = 'Returned') = (returned_at IS NOT NULL AND returned_to_id IS NOT NULL)");
            t.HasCheckConstraint("ck_loans_due_after_borrow", "due_at > borrowed_at");
            t.HasCheckConstraint("ck_loans_returned_after_borrow", "returned_at IS NULL OR returned_at >= borrowed_at");
        });

        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).UseIdentityByDefaultColumn();
        builder.Property(l => l.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(l => l.BorrowedAt).IsRequired();
        builder.Property(l => l.DueAt).IsRequired();

        // ---- Integrity under concurrency: the database is the final referee. -------------------------
        // 1) A physical copy can have at most ONE open loan.
        builder.HasIndex(l => l.CopyId, "ux_loans_active_copy").HasDatabaseName("ux_loans_active_copy")
            .IsUnique()
            .HasFilter("returned_at IS NULL");

        // 2) A user cannot hold two open loans of the same title (duplicate active borrowing).
        builder.HasIndex(l => new { l.BorrowerId, l.BookId }, "ux_loans_active_borrower_book").HasDatabaseName("ux_loans_active_borrower_book")
            .IsUnique()
            .HasFilter("returned_at IS NULL");

        // ---- Query performance ---------------------------------------------------------------------
        builder.HasIndex(l => new { l.BorrowerId, l.BorrowedAt }).IsDescending(false, true); // "my loans", newest first
        builder.HasIndex(l => new { l.Status, l.DueAt });                                      // active / overdue lists
        builder.HasIndex(l => l.BorrowedAt).IsDescending();                                    // full history, newest first

        // ---- Relationships (RESTRICT everywhere: history must never be deleted by a cascade) --------
        builder.HasOne(l => l.Copy)
            .WithMany()
            .HasForeignKey(l => new { l.CopyId, l.BookId })
            .HasPrincipalKey(c => new { c.Id, c.BookId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(l => l.Book)
            .WithMany()
            .HasForeignKey(l => l.BookId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(l => l.Borrower)
            .WithMany()
            .HasForeignKey(l => l.BorrowerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(l => l.IssuedBy)
            .WithMany()
            .HasForeignKey(l => l.IssuedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(l => l.ReturnedTo)
            .WithMany()
            .HasForeignKey(l => l.ReturnedToId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
