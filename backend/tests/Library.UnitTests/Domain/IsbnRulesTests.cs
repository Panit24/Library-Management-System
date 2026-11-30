using Library.Domain.Catalog;

namespace Library.UnitTests.Domain;

public class IsbnRulesTests
{
    [Theory]
    [InlineData("9780441172719")]      // ISBN-13
    [InlineData("978-0-441-17271-9")]  // hyphenated
    [InlineData(" 978 0441172719 ")]   // spaces
    [InlineData("0441172717")]         // ISBN-10
    [InlineData("080442957x")]         // ISBN-10 with lowercase check digit X
    public void IsValid_returns_true_for_valid_isbns(string isbn) =>
        IsbnRules.IsValid(isbn).ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("9780441172718")]  // wrong check digit
    [InlineData("978044117271")]   // 12 digits
    [InlineData("97804411727X9")]  // letter inside ISBN-13
    [InlineData("X441172717")]     // X only allowed as last ISBN-10 char
    public void IsValid_returns_false_for_invalid_isbns(string? isbn) =>
        IsbnRules.IsValid(isbn).ShouldBeFalse();

    [Fact]
    public void Normalize_removes_separators_and_uppercases_x() =>
        IsbnRules.Normalize("0-8044-2957-x").ShouldBe("080442957X");
}
