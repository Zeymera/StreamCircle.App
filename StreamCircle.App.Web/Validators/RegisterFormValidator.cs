using FluentValidation;
using StreamCircle.App.Web.Models;

namespace StreamCircle.App.Web.Validators;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1515")]
public sealed class RegisterFormValidator : AbstractValidator<RegisterFormModel>
{
    public RegisterFormValidator()
    {
        RuleFor(x => x.FirstName)
            .NotEmpty().WithMessage("First name is required.")
            .MaximumLength(55);

        RuleFor(x => x.LastName)
            .NotEmpty().WithMessage("Last name is required.")
            .MaximumLength(55);

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email address is required.")
            .EmailAddress().WithMessage("Please enter a valid email address.")
            .MaximumLength(200);

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.")
            .MinimumLength(8).WithMessage("Must be at least 8 characters.")
            .MaximumLength(100);

        RuleFor(x => x.PhoneNumber)
            .MaximumLength(20)
            .Matches(@"^\+?[1-9]\d{1,14}$").WithMessage("Please enter a valid phone number.")
            .When(x => !string.IsNullOrEmpty(x.PhoneNumber));
    }
}
