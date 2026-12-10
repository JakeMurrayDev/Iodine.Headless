using Microsoft.AspNetCore.Components;

namespace Iodine.Headless.Blazor.Fixtures.Client.FormFixtures;

/// <summary>Registers a validator with the enclosing form's host, as a validation library's component does (ADR 19).</summary>
public sealed class FormValidatorRegistration : ComponentBase, IDisposable
{
    private IDisposable? registration;

    /// <summary>Gets or sets the host the enclosing form cascades.</summary>
    [CascadingParameter]
    public IFormValidationHost? Host { get; set; }

    /// <summary>Gets or sets the validator to register.</summary>
    [Parameter]
    [EditorRequired]
    public IFormValidator Validator { get; set; } = default!;

    /// <inheritdoc />
    public void Dispose() => registration?.Dispose();

    /// <inheritdoc />
    protected override void OnInitialized() =>
        registration = (Host ?? throw new InvalidOperationException("The validator must be placed within a Form.")).AddValidator(Validator);
}
