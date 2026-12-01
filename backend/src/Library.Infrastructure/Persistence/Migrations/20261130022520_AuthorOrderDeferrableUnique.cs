using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Library.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AuthorOrderDeferrableUnique : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_book_authors_book_id_author_order",
                table: "book_authors");

            // Hand-written: EF Core cannot model DEFERRABLE constraints. Checked at COMMIT instead of per statement,
            // so re-ordering authors (1<->2) inside one transaction never trips over a transient duplicate.
            migrationBuilder.Sql(
                "ALTER TABLE book_authors ADD CONSTRAINT ux_book_authors_book_order " +
                "UNIQUE (book_id, author_order) DEFERRABLE INITIALLY DEFERRED;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE book_authors DROP CONSTRAINT ux_book_authors_book_order;");

            migrationBuilder.CreateIndex(
                name: "ix_book_authors_book_id_author_order",
                table: "book_authors",
                columns: new[] { "book_id", "author_order" },
                unique: true);
        }
    }
}
