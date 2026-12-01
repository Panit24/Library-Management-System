using FluentValidation;

namespace Library.Application.Catalog;

internal sealed class SaveAuthorRequestValidator : AbstractValidator<SaveAuthorRequest>
{
    public SaveAuthorRequestValidator()
    {
        RuleFor(x => x.FirstName).MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
    }
}

internal sealed class SavePublisherRequestValidator : AbstractValidator<SavePublisherRequest>
{
    public SavePublisherRequestValidator() => RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
}

internal sealed class SaveCategoryRequestValidator : AbstractValidator<SaveCategoryRequest>
{
    public SaveCategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Slug!).MaximumLength(100).Matches("^[a-z0-9]+(-[a-z0-9]+)*$")
            .WithMessage("Slug may contain lowercase letters, digits and single hyphens.")
            .When(x => !string.IsNullOrWhiteSpace(x.Slug));
    }
}

internal sealed class SaveShelfRequestValidator : AbstractValidator<SaveShelfRequest>
{
    public SaveShelfRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Floor).MaximumLength(20);
        RuleFor(x => x.Section).MaximumLength(100);
    }
}
