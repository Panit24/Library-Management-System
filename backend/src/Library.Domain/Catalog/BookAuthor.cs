namespace Library.Domain.Catalog;

/// <summary>
/// Join entity between <see cref="Book"/> and <see cref="Author"/>. It is an explicit entity (not a hidden
/// join table) because it carries data: <see cref="AuthorOrder"/>. Order 1 is the primary author, which
/// is used for "sort by author" in the catalog.
/// </summary>
public sealed class BookAuthor
{
    public BookAuthor(long authorId, short authorOrder)
    {
        if (authorOrder < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(authorOrder), "Author order starts at 1.");
        }

        AuthorId = authorId;
        AuthorOrder = authorOrder;
    }

    public long BookId { get; private set; }

    public long AuthorId { get; private set; }

    public short AuthorOrder { get; private set; }

    public Author? Author { get; private set; }

    internal void ChangeOrder(short authorOrder)
    {
        if (authorOrder < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(authorOrder), "Author order starts at 1.");
        }

        AuthorOrder = authorOrder;
    }
}
