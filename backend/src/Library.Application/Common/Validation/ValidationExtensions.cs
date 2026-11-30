using FluentValidation;
using Library.Application.Common.Models;

namespace Library.Application.Common.Validation;

/// <summary>Reusable validation rules (DRY): paging and passwords are validated identically everywhere.</summary>
public static class ValidationExtensions
{
    public static void AddPagingRules<T>(this AbstractValidator<T> validator)
        where T : IPagedQuery
    {
        ArgumentNullException.ThrowIfNull(validator);
        validator.RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        validator.RuleFor(x => x.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
    }

    /// <summary>
    /// 8-72 characters with at least one letter and one digit. 72 is BCrypt's input limit: longer
    /// passwords would be silently truncated, so they are rejected instead.
    /// </summary>
    public static IRuleBuilderOptions<T, string> StrongPassword<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty()
            .MinimumLength(8)
            .Must(p => p is null || System.Text.Encoding.UTF8.GetByteCount(p) <= 72).WithMessage("Password must be at most 72 bytes.")
            .Matches("[A-Za-z]").WithMessage("Password must contain at least one letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.");

    public static IRuleBuilderOptions<T, string> ValidEmail<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(254).EmailAddress();

    public static IRuleBuilderOptions<T, string> PersonName<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(100);
}
