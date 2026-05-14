using FluentValidation;
using StreamCircle.App.Contracts.Users.Requests;

namespace StreamCircle.App.WebApi.Validators;

internal sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    private static readonly string[] _supportedLangs = ["en", "tr", "nl"];

    public RegisterRequestValidator()
    {
        RuleFor(x => x.EmailAddress)
            .NotEmpty().WithMessage("Email address is required.")
            .EmailAddress().WithMessage("Please enter a valid email address.")
            .MaximumLength(200);

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.")
            .MinimumLength(8).WithMessage("Password must be at least 8 characters.")
            .MaximumLength(100);

        RuleFor(x => x.FirstName)
            .NotEmpty().WithMessage("First name is required.")
            .MaximumLength(55);

        RuleFor(x => x.LastName)
            .NotEmpty().WithMessage("Last name is required.")
            .MaximumLength(55);

        RuleFor(x => x.PhoneNumber)
            .MaximumLength(20)
            .Matches(@"^\+?[1-9]\d{1,14}$").WithMessage("Please enter a valid phone number.")
            .When(x => !string.IsNullOrEmpty(x.PhoneNumber));

        RuleFor(x => x.LangCode)
            .NotEmpty()
            .Must(c => _supportedLangs.Contains(c)).WithMessage("Language must be one of: en, tr, nl.");
    }
}
