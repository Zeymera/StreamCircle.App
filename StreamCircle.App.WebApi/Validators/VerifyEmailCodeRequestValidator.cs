using FluentValidation;
using StreamCircle.App.Contracts.Users.Requests;

namespace StreamCircle.App.WebApi.Validators;

internal sealed class VerifyEmailCodeRequestValidator : AbstractValidator<VerifyEmailCodeRequest>
{
    public VerifyEmailCodeRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x.EmailAddress)
            .NotEmpty().WithMessage("Email address is required.")
            .EmailAddress().WithMessage("Please enter a valid email address.")
            .MaximumLength(200);

        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Verification code is required.")
            .Length(6).WithMessage("Verification code must be 6 digits.")
            .Matches("^[0-9]{6}$").WithMessage("Verification code must contain only digits.");
    }
}
