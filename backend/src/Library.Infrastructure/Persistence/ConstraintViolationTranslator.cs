using Library.Application.Common.Exceptions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Library.Infrastructure.Persistence;

/// <summary>
/// Turns PostgreSQL integrity errors into business-friendly <see cref="ConflictException"/>s.
/// This is what makes the database constraints from Phase 2 the safe "last line of defence":
/// even if two requests race past the service checks, the loser gets a clean 409, not a 500.
/// </summary>
internal static class ConstraintViolationTranslator
{
    private static readonly Dictionary<string, string> Messages = new(StringComparer.Ordinal)
    {
        ["ix_users_email"] = "An account with this email already exists.",
        ["ux_books_isbn_active"] = "A book with this ISBN already exists.",
        ["ux_book_copies_barcode_active"] = "A copy with this barcode already exists.",
        ["ix_categories_name"] = "A category with this name already exists.",
        ["ix_categories_slug"] = "A category with this slug already exists.",
        ["ix_publishers_name"] = "A publisher with this name already exists.",
        ["ix_shelves_code"] = "A shelf with this code already exists.",
        ["ux_loans_active_copy"] = "This copy is already on loan.",
        ["ux_loans_active_borrower_book"] = "The user already has an active loan of this book.",
    };

    public static bool TryTranslate(DbUpdateException exception, out ConflictException? conflict)
    {
        conflict = null;
        if (exception.InnerException is not PostgresException postgres)
        {
            return false;
        }

        var message = postgres.SqlState switch
        {
            PostgresErrorCodes.UniqueViolation => Messages.GetValueOrDefault(postgres.ConstraintName ?? string.Empty, "The record conflicts with an existing one."),
            PostgresErrorCodes.ForeignKeyViolation => postgres.MessageText.Contains("update or delete", StringComparison.Ordinal)
                ? "The record is still in use and cannot be removed."
                : "A referenced record does not exist.",
            PostgresErrorCodes.CheckViolation => "The data violates a business rule.",
            _ => null,
        };

        if (message is null)
        {
            return false;
        }

        conflict = new ConflictException(message, exception);
        return true;
    }
}
