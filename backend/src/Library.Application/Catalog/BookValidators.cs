using FluentValidation;
using Library.Domain.Catalog;

namespace Library.Application.Catalog;

/// <summary>Shared rules for create and update (DRY).</summary>
internal static class BookRules
{
    public static void Apply<T>(AbstractValidator<T> v, Func<T, string> isbn, Func<T, string> title, Func<T, int> year,
        Func<T, long> publisherId, Func<T, string?> description, Func<T, IReadOnlyList<long>> authorIds,
        Func<T, IReadOnlyList<long>> categoryIds, TimeProvider clock)
    {
        v.RuleFor(x => isbn(x)).NotEmpty().Must(IsbnRules.IsValid).WithName("Isbn")
            .WithMessage("ISBN must be a valid ISBN-10 or ISBN-13 (hyphens allowed).");
        v.RuleFor(x => title(x)).NotEmpty().MaximumLength(300).WithName("Title");
        v.RuleFor(x => description(x)).MaximumLength(4000).WithName("Description");
        v.RuleFor(x => year(x)).InclusiveBetween(1000, clock.GetUtcNow().Year + 1).WithName("PublicationYear");
        v.RuleFor(x => publisherId(x)).GreaterThan(0).WithName("PublisherId");
        v.RuleFor(x => authorIds(x)).NotEmpty().WithMessage("At least one author is required.")
            .Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("Authors must not repeat.")
            .Must(ids => ids.Count <= 20).WithMessage("At most 20 authors.").WithName("AuthorIds");
        v.RuleFor(x => categoryIds(x)).NotNull()
            .Must(ids => ids is null || ids.Distinct().Count() == ids.Count).WithMessage("Categories must not repeat.").WithName("CategoryIds");
    }
}

internal sealed class NewCopyRequestValidator : AbstractValidator<NewCopyRequest>
{
    public NewCopyRequestValidator()
    {
        RuleFor(x => x.Barcode).NotEmpty().MaximumLength(50);
        RuleFor(x => x.ShelfId).GreaterThan(0);
    }
}

internal sealed class CreateBookRequestValidator : AbstractValidator<CreateBookRequest>
{
    public CreateBookRequestValidator(TimeProvider clock)
    {
        BookRules.Apply(this, x => x.Isbn, x => x.Title, x => x.PublicationYear, x => x.PublisherId, x => x.Description,
            x => x.AuthorIds, x => x.CategoryIds, clock);
        RuleForEach(x => x.Copies).SetValidator(new NewCopyRequestValidator());
        RuleFor(x => x.Copies)
            .Must(copies => copies is null || copies.Select(c => c.Barcode.Trim().ToUpperInvariant()).Distinct().Count() == copies.Count)
            .WithMessage("Copy barcodes must be unique.");
    }
}

internal sealed class UpdateBookRequestValidator : AbstractValidator<UpdateBookRequest>
{
    public UpdateBookRequestValidator(TimeProvider clock) =>
        BookRules.Apply(this, x => x.Isbn, x => x.Title, x => x.PublicationYear, x => x.PublisherId, x => x.Description,
            x => x.AuthorIds, x => x.CategoryIds, clock);
}

internal sealed class UpdateCopyRequestValidator : AbstractValidator<UpdateCopyRequest>
{
    public UpdateCopyRequestValidator()
    {
        RuleFor(x => x.ShelfId).GreaterThan(0);
        RuleFor(x => x.Status).IsInEnum().NotEqual(CopyStatus.OnLoan)
            .WithMessage("A copy is put on loan by borrowing it, not by editing it.");
    }
}
