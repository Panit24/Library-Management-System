using Library.Domain.Common;

namespace Library.Domain.Catalog;

/// <summary>
/// A book TITLE (the bibliographic record). The library may own several physical
/// <see cref="BookCopy"/> items of the same title; availability lives on the copies.
/// </summary>
public sealed class Book : Entity, IAuditable, ISoftDeletable
{
    private readonly List<BookAuthor> _authors = [];
    private readonly List<Category> _categories = [];
    private readonly List<BookCopy> _copies = [];

    public Book(string isbn, string title, long publisherId, int publicationYear, string? description)
    {
        UpdateDetails(isbn, title, publisherId, publicationYear, description);
    }

    public string Isbn { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public long PublisherId { get; private set; }

    public Publisher? Publisher { get; private set; }

    public int PublicationYear { get; private set; }

    public string? Description { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public IReadOnlyCollection<BookAuthor> Authors => _authors.AsReadOnly();

    public IReadOnlyCollection<Category> Categories => _categories.AsReadOnly();

    public IReadOnlyCollection<BookCopy> Copies => _copies.AsReadOnly();

    public void UpdateDetails(string isbn, string title, long publisherId, int publicationYear, string? description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (!IsbnRules.IsValid(isbn))
        {
            throw new DomainException($"'{isbn}' is not a valid ISBN-10 or ISBN-13.");
        }

        Isbn = IsbnRules.Normalize(isbn);
        Title = title.Trim();
        PublisherId = publisherId;
        PublicationYear = publicationYear;
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    /// <summary>Replaces the author list. The first id becomes the primary author (order 1).</summary>
    public void SetAuthors(IReadOnlyList<long> authorIds)
    {
        ArgumentNullException.ThrowIfNull(authorIds);
        if (authorIds.Count == 0)
        {
            throw new DomainException("A book must have at least one author.");
        }

        if (authorIds.Distinct().Count() != authorIds.Count)
        {
            throw new DomainException("The same author cannot be listed twice.");
        }

        // Reconcile instead of clear + re-add: existing links are kept (only their order changes), so the
        // ORM never has to delete and re-insert a row with the same key in one unit of work.
        _authors.RemoveAll(link => !authorIds.Contains(link.AuthorId));
        for (var i = 0; i < authorIds.Count; i++)
        {
            var order = (short)(i + 1);
            var existing = _authors.Find(link => link.AuthorId == authorIds[i]);
            if (existing is null)
            {
                _authors.Add(new BookAuthor(authorIds[i], order));
            }
            else
            {
                existing.ChangeOrder(order);
            }
        }
    }

    public void SetCategories(IEnumerable<Category> categories)
    {
        ArgumentNullException.ThrowIfNull(categories);
        var desired = categories.DistinctBy(c => c.Id).ToList();
        _categories.RemoveAll(current => desired.TrueForAll(c => c.Id != current.Id));
        _categories.AddRange(desired.Where(c => _categories.TrueForAll(current => current.Id != c.Id)));
    }

    public BookCopy AddCopy(string barcode, long shelfId, DateOnly acquiredOn)
    {
        EnsureNotDeleted();
        var copy = new BookCopy(barcode, shelfId, acquiredOn);
        _copies.Add(copy);
        return copy;
    }

    /// <summary>
    /// Soft-deletes the title and all its copies. Refused while any copy is on loan,
    /// so a borrower can never hold a copy of a "deleted" book.
    /// </summary>
    public void MarkDeleted(DateTimeOffset now)
    {
        EnsureNotDeleted();
        if (_copies.Any(c => c.Status == CopyStatus.OnLoan))
        {
            throw new DomainException("A book cannot be deleted while one of its copies is on loan.");
        }

        foreach (var copy in _copies.Where(c => !c.IsDeleted))
        {
            copy.MarkDeleted(now);
        }

        DeletedAt = now;
    }

    private void EnsureNotDeleted()
    {
        if (DeletedAt is not null)
        {
            throw new DomainException("The book has been deleted.");
        }
    }
}
