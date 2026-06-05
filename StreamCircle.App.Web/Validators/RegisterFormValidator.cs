using FluentValidation;
using Microsoft.Extensions.Localization;
using StreamCircle.App.Web.Models;
using StreamCircle.App.Web.Resources;
using System.Globalization;

namespace StreamCircle.App.Web.Validators;

internal sealed class RegisterFormValidator : AbstractValidator<RegisterFormModel>
{
    public RegisterFormValidator(IStringLocalizer<SharedResource> L)
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.FirstName)
            .NotEmpty().WithMessage(_ => L["Validation_Required"])
            .MaximumLength(55).WithMessage(_ => string.Format(CultureInfo.CurrentCulture, L["Validation_MaxLength"], 55));

        RuleFor(x => x.LastName)
            .NotEmpty().WithMessage(_ => L["Validation_Required"])
            .MaximumLength(55).WithMessage(_ => string.Format(CultureInfo.CurrentCulture, L["Validation_MaxLength"], 55));

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage(_ => L["Validation_Required"])
            .EmailAddress().WithMessage(_ => L["Validation_Email_Invalid"])
            .MaximumLength(200).WithMessage(_ => string.Format(CultureInfo.CurrentCulture, L["Validation_MaxLength"], 200));

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage(_ => L["Validation_Required"])
            .MinimumLength(8).WithMessage(_ => string.Format(CultureInfo.CurrentCulture, L["Validation_MinLength"], 8))
            .MaximumLength(100).WithMessage(_ => string.Format(CultureInfo.CurrentCulture, L["Validation_MaxLength"], 100));

        // Legal: cannot register without accepting the Terms.
        RuleFor(x => x.TermsAccepted)
            .Equal(true).WithMessage(_ => L["Register_TermsRequired"]);
    }
}
