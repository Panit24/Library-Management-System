using FluentValidation;
using Library.Application.Common.Validation;
using Library.Domain.Identity;

namespace Library.Application.Identity;

internal sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email).ValidEmail();
        RuleFor(x => x.Password).StrongPassword();
        RuleFor(x => x.FirstName).PersonName();
        RuleFor(x => x.LastName).PersonName();
    }
}

internal sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(254);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(200);
    }
}

internal sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.Email).ValidEmail();
        RuleFor(x => x.Password).StrongPassword();
        RuleFor(x => x.FirstName).PersonName();
        RuleFor(x => x.LastName).PersonName();
        RuleFor(x => x.Role).NotEmpty().Must(r => RoleNames.All.Contains(r))
            .WithMessage($"Role must be one of: {string.Join(", ", RoleNames.All)}.");
    }
}

internal sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(x => x).Must(x => x.Role is not null || x.IsActive is not null)
            .WithName("request").WithMessage("Provide at least one of: role, isActive.");
        RuleFor(x => x.Role!).Must(r => RoleNames.All.Contains(r)).When(x => x.Role is not null)
            .WithMessage($"Role must be one of: {string.Join(", ", RoleNames.All)}.");
    }
}

internal sealed class UserSearchCriteriaValidator : AbstractValidator<UserSearchCriteria>
{
    public UserSearchCriteriaValidator()
    {
        this.AddPagingRules();
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Role!).Must(r => RoleNames.All.Contains(r)).When(x => x.Role is not null)
            .WithMessage($"Role must be one of: {string.Join(", ", RoleNames.All)}.");
    }
}
