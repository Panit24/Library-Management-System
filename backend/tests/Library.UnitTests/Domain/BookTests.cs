using Library.Domain.Catalog;
using Library.Domain.Common;

namespace Library.UnitTests.Domain;

public class BookTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    private static Book NewBook() => new("978-0-441-17271-9", " Dune ", publisherId: 1, publicationYear: 1965, description: null);

    [Fact]
    public void Constructor_normalizes_isbn_and_title()
    {
        var book = NewBook();

        book.Isbn.ShouldBe("9780441172719");
        book.Title.ShouldBe("Dune");
    }

    [Fact]
    public void Invalid_isbn_is_rejected() =>
        Should.Throw<DomainException>(() => new Book("123", "Dune", 1, 1965, null));

    [Fact]
    public void SetAuthors_assigns_order_with_first_as_primary()
    {
        var book = NewBook();

        book.SetAuthors([7, 3]);

        book.Authors.Select(a => (a.AuthorId, a.AuthorOrder)).ShouldBe([(7L, (short)1), (3L, (short)2)]);
    }

    [Fact]
    public void SetAuthors_rejects_empty_and_duplicate_lists()
    {
        var book = NewBook();

        Should.Throw<DomainException>(() => book.SetAuthors([]));
        Should.Throw<DomainException>(() => book.SetAuthors([1, 1]));
    }

    [Fact]
    public void Book_with_a_copy_on_loan_cannot_be_deleted()
    {
        var book = NewBook();
        var copy = book.AddCopy("LIB-1", 1, new DateOnly(2024, 1, 1));
        copy.MarkOnLoan();

        Should.Throw<DomainException>(() => book.MarkDeleted(Now));
    }

    [Fact]
    public void Deleting_a_book_soft_deletes_its_copies()
    {
        var book = NewBook();
        var copy = book.AddCopy("LIB-1", 1, new DateOnly(2024, 1, 1));

        book.MarkDeleted(Now);

        book.DeletedAt.ShouldBe(Now);
        copy.IsDeleted.ShouldBeTrue();
        Should.Throw<DomainException>(() => book.AddCopy("LIB-2", 1, new DateOnly(2024, 1, 1)));
    }

    [Fact]
    public void SetAuthors_reorders_existing_links_instead_of_recreating_them()
    {
        var book = NewBook();
        book.SetAuthors([1, 2]);
        var original = book.Authors.ToList();

        book.SetAuthors([2, 1, 3]);

        book.Authors.Single(a => a.AuthorId == 1).ShouldBeSameAs(original.Single(a => a.AuthorId == 1));
        book.Authors.OrderBy(a => a.AuthorOrder).Select(a => a.AuthorId).ShouldBe([2L, 1L, 3L]);

        book.SetAuthors([3]);
        book.Authors.Select(a => (a.AuthorId, a.AuthorOrder)).ShouldBe([(3L, (short)1)]);
    }
}
