using Library.Application.Catalog;
using Library.Application.Circulation;
using Library.Application.Identity;

namespace Library.UnitTests.Application;

/// <summary>Input validation rules (the API's first line of defence; every rule produces a 400 with a field error).</summary>
public class ValidatorTests
{
    private readonly ServiceValidators _validators = new();

    [Fact]
    public void Create_book_rejects_future_year_duplicate_barcodes_and_duplicate_authors()
    {
        var request = new CreateBookRequest("9780441172719", "Dune", 1, DateTime.UtcNow.Year + 5, null, [1, 1], [],
            [new NewCopyRequest("LIB-1", 1, null), new NewCopyRequest("lib-1", 1, null)]);

        var result = _validators.Get<CreateBookRequest>().Validate(request);

        result.Errors.Select(e => e.PropertyName).ShouldContain("PublicationYear");
        result.Errors.Select(e => e.ErrorMessage).ShouldContain("Authors must not repeat.");
        result.Errors.Select(e => e.ErrorMessage).ShouldContain("Copy barcodes must be unique.");
    }

    [Fact]
    public void Create_book_accepts_hyphenated_isbn_10() =>
        _validators.Get<CreateBookRequest>().Validate(new CreateBookRequest("0-441-17271-7", "Dune", 1, 1965, null, [1], [2], null))
            .IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(null, null, false)]       // neither
    [InlineData(5L, "LIB-1", false)]      // both
    [InlineData(5L, null, true)]
    [InlineData(null, "LIB-1", true)]
    public void Assign_requires_exactly_one_copy_identifier(long? copyId, string? barcode, bool valid) =>
        _validators.Get<AssignLoanRequest>().Validate(new AssignLoanRequest(1, copyId, barcode)).IsValid.ShouldBe(valid);

    [Fact]
    public void Loan_history_date_range_must_be_ordered()
    {
        var now = DateTimeOffset.UtcNow;
        _validators.Get<LoanSearchCriteria>().Validate(new LoanSearchCriteria { From = now, To = now.AddDays(-1) }).IsValid.ShouldBeFalse();
        _validators.Get<LoanSearchCriteria>().Validate(new LoanSearchCriteria { From = now.AddDays(-1), To = now, Sort = "OLDEST" }).IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(null, null, false)]
    [InlineData("Superuser", null, false)]
    [InlineData("Librarian", null, true)]
    [InlineData(null, false, true)]
    public void Update_user_needs_a_valid_change(string? role, bool? isActive, bool valid) =>
        _validators.Get<UpdateUserRequest>().Validate(new UpdateUserRequest(role, isActive)).IsValid.ShouldBe(valid);

    [Fact]
    public void Update_copy_never_allows_on_loan() =>
        _validators.Get<UpdateCopyRequest>().Validate(new UpdateCopyRequest(1, Library.Domain.Catalog.CopyStatus.OnLoan)).IsValid.ShouldBeFalse();

    [Theory]
    [InlineData("Science Fiction & Fantasy!", "science-fiction-fantasy")]
    [InlineData("  Children's  Books ", "children-s-books")]
    [InlineData("Non-Fiction", "non-fiction")]
    public void Category_slugs_are_generated_from_names(string name, string slug) =>
        CategoryService.Slugify(name).ShouldBe(slug);
}
