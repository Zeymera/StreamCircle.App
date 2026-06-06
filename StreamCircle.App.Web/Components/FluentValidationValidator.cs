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
        foreach (var error in RunValidation(CurrentEditContext.Model))
            _messages.Add(CurrentEditContext.Field(error.PropertyName), error.ErrorMessage);
        CurrentEditContext.NotifyValidationStateChanged();
    }

    private void OnFieldChanged(object? sender, FieldChangedEventArgs e)
    {
        _messages.Clear(e.FieldIdentifier);
        foreach (var error in RunValidation(CurrentEditContext.Model)
                     .Where(err => err.PropertyName == e.FieldIdentifier.FieldName))
            _messages.Add(e.FieldIdentifier, error.ErrorMessage);
        CurrentEditContext.NotifyValidationStateChanged();
    }

    private List<FluentValidation.Results.ValidationFailure> RunValidation(object model)
    {
        var validatorType = typeof(IValidator<>).MakeGenericType(model.GetType());
        if (ServiceProvider.GetService(validatorType) is not IValidator validator)
            return [];

        var ctx = new ValidationContext<object>(model);
        return validator.Validate(ctx).Errors;
    }

    public void Dispose()
    {
        CurrentEditContext.OnValidationRequested -= OnValidationRequested;
        CurrentEditContext.OnFieldChanged -= OnFieldChanged;
    }
}
