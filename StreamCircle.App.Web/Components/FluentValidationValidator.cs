using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace StreamCircle.App.Web.Components;

/// <summary>
/// Bridges FluentValidation with Blazor's EditForm — no external package required.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1515")]
public sealed class FluentValidationValidator : ComponentBase, IDisposable
{
    [CascadingParameter] private EditContext CurrentEditContext { get; set; } = default!;
    [Inject] private IServiceProvider ServiceProvider { get; set; } = default!;

    private ValidationMessageStore _messages = default!;

    protected override void OnInitialized()
    {
        _messages = new ValidationMessageStore(CurrentEditContext);
        CurrentEditContext.OnValidationRequested += OnValidationRequested;
        CurrentEditContext.OnFieldChanged += OnFieldChanged;
    }

    private void OnValidationRequested(object? sender, ValidationRequestedEventArgs e)
    {
        _messages.Clear();
        RunValidation(CurrentEditContext.Model);
        CurrentEditContext.NotifyValidationStateChanged();
    }

    private void OnFieldChanged(object? sender, FieldChangedEventArgs e)
    {
        _messages.Clear(e.FieldIdentifier);
        var errors = RunValidation(CurrentEditContext.Model);

        foreach (var error in errors.Where(err => err.PropertyName == e.FieldIdentifier.FieldName))
            _messages.Add(e.FieldIdentifier, error.ErrorMessage);

        CurrentEditContext.NotifyValidationStateChanged();
    }

    private List<FluentValidation.Results.ValidationFailure> RunValidation(object model)
    {
        var validatorType = typeof(IValidator<>).MakeGenericType(model.GetType());
        if (ServiceProvider.GetService(validatorType) is not IValidator validator)
            return [];

        var ctx = new ValidationContext<object>(model);
        var result = validator.Validate(ctx);

        foreach (var error in result.Errors)
            _messages.Add(CurrentEditContext.Field(error.PropertyName), error.ErrorMessage);

        return result.Errors;
    }

    public void Dispose()
    {
        CurrentEditContext.OnValidationRequested -= OnValidationRequested;
        CurrentEditContext.OnFieldChanged -= OnFieldChanged;
    }
}
