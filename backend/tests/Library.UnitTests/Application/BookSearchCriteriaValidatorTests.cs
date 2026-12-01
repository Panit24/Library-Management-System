using FluentValidation;
using Library.Application.Catalog;
using Library.Domain.Catalog;

namespace Library.UnitTests.Application;

public class BookSearchCriteriaValidatorTests
{
    private readonly IValidator<BookSearchCriteria> _validator = new ServiceValidators().Get<BookSearchCriteria>();

    [Fact]
    public void Default_criteria_are_valid() => _validator.Validate(new BookSearchCriteria()).IsValid.ShouldBeTrue();

    [Fact]
    public void Full_advanced_query_is_valid() =>
        _validator.Validate(new BookSearchCriteria
        {
            Q = "dune", CategoriesAny = [1, 2], CategoriesAll = [3], CategoriesExclude = [4],
            Statuses = [CopyStatus.Available, CopyStatus.OnLoan], Sort = "AUTHOR_LAST_DESC", Page = 2, PageSize = 100,
        }).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData("random")]
    [InlineData("title")]
    public void Unknown_sort_is_rejected(string sort) =>
        _validator.Validate(new BookSearchCriteria { Sort = sort }).IsValid.ShouldBeFalse();

    [Fact]
    public void Category_both_required_and_excluded_is_rejected() =>
        _validator.Validate(new BookSearchCriteria { CategoriesAll = [5], CategoriesExclude = [5] }).IsValid.ShouldBeFalse();

    [Fact]
    public void Non_positive_category_ids_are_rejected() =>
        _validator.Validate(new BookSearchCriteria { CategoriesAny = [0] }).IsValid.ShouldBeFalse();

    [Theory]
    [InlineData(null, BookSort.TitleAsc)]
    [InlineData("title_desc", BookSort.TitleDesc)]
    [InlineData("Author_Full_Asc", BookSort.AuthorFullAsc)]
    public void Sort_parsing_is_case_insensitive_with_title_default(string? value, BookSort expected) =>
        BookSortParser.Parse(value).ShouldBe(expected);
}
