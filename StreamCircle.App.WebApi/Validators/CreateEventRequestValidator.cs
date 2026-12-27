using FluentValidation;
using StreamCircle.App.Contracts.Events.Requests;

namespace StreamCircle.App.WebApi.Validators;

internal sealed class CreateEventRequestValidator : AbstractValidator<CreateEventRequest>
{
    public CreateEventRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Event name is required.")
            .MaximumLength(100).WithMessage("Event name must be at most 100 characters.");

        RuleFor(x => x.EventHeader)
            .NotEmpty().WithMessage("Event header is required.")
            .MaximumLength(200).WithMessage("Event header must be at most 200 characters.");

        RuleFor(x => x.DateTime)
            .NotEmpty().WithMessage("Event date and time is required.");

        RuleFor(x => x.Address)
            .MaximumLength(150).WithMessage("Address must be at most 150 characters.")
            .When(x => x.Address is not null);

        RuleFor(x => x.Description)
            .MaximumLength(2000).WithMessage("Description must be at most 2000 characters.")
            .When(x => x.Description is not null);
    }
}
