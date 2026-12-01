using FluentValidation;
using Library.Application.Common.Validation;

namespace Library.Application.Circulation;

internal sealed class BorrowRequestValidator : AbstractValidator<BorrowRequest>
{
    public BorrowRequestValidator() => RuleFor(x => x.BookId).GreaterThan(0);
}

internal sealed class AssignLoanRequestValidator : AbstractValidator<AssignLoanRequest>
{
    public AssignLoanRequestValidator()
    {
        RuleFor(x => x.UserId).GreaterThan(0);
        RuleFor(x => x).Must(x => x.CopyId is not null ^ !string.IsNullOrWhiteSpace(x.Barcode))
            .WithName("Copy").WithMessage("Provide exactly one of copyId or barcode.");
        RuleFor(x => x.CopyId).GreaterThan(0).When(x => x.CopyId is not null);
        RuleFor(x => x.Barcode).MaximumLength(50);
    }
}

internal sealed class LoanSearchCriteriaValidator : AbstractValidator<LoanSearchCriteria>
{
    public static readonly string[] Sorts = ["newest", "oldest", "due_asc"];

    public LoanSearchCriteriaValidator()
    {
        this.AddPagingRules();
        RuleFor(x => x.UserId).GreaterThan(0).When(x => x.UserId is not null);
        RuleFor(x => x.BookId).GreaterThan(0).When(x => x.BookId is not null);
        RuleFor(x => x.Status).IsInEnum().When(x => x.Status is not null);
        RuleFor(x => x.Q).MaximumLength(200);
        RuleFor(x => x).Must(x => x.From is null || x.To is null || x.From < x.To)
            .WithName("To").WithMessage("'To' must be after 'From'.");
        RuleFor(x => x.Sort).Must(s => s is null || Sorts.Contains(s, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"Sort must be one of: {string.Join(", ", Sorts)}.");
    }
}
