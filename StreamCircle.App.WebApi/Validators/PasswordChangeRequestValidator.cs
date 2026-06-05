using FluentValidation;
using StreamCircle.App.Contracts.Auths.Requests;

namespace StreamCircle.App.WebApi.Validators;

internal sealed class PasswordChangeRequestValidator : AbstractValidator<PasswordChangeRequest>
{
    public PasswordChangeRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x.CurrentPassword)
            .NotEmpty().WithMessage("Current password is required.");

        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("New password is required.")
            .MinimumLength(8).WithMessage("New password must be at least 8 characters.")
            .MaximumLength(100)
            .NotEqual(x => x.CurrentPassword).WithMessage("New password must differ from current password.");
    }
}
