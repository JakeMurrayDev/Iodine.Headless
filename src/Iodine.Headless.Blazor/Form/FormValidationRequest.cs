using Microsoft.AspNetCore.Components.Forms;

namespace Iodine.Headless.Blazor;

// ADR 19 decision 1. One request per validation, shared by the form's validators; the values are built on first read
// (ADR 16 rule 7), as a field's own validator receives them.
/// <summary>Represents what a <see cref="Form"/> asks an <see cref="IFormValidator"/> to validate.</summary>
public sealed class FormValidationRequest
{
    private readonly FieldRegistry registry;
    private FormValues? values;

    internal FormValidationRequest(FormValidationTrigger trigger, bool fieldScoped, FieldIdentifier? field, string? fieldName, FieldRegistry registry)
    {
        Trigger = trigger;
        IsFieldScoped = fieldScoped;
        Field = field;
        FieldName = fieldName;
        this.registry = registry;
    }

    /// <summary>Gets why the form asks for a verdict.</summary>
    /// <value>The trigger.</value>
    public FormValidationTrigger Trigger { get; }

    /// <summary>Gets the field the validation is for.</summary>
    /// <value>
    /// The identifier of the field's control, built from the control's expression parameter (such as
    /// <c>@bind-Value</c>'s); <see langword="null"/> when the validation covers the whole form, or for a field whose
    /// control has no expression.
    /// </value>
    public FieldIdentifier? Field { get; }

    /// <summary>Gets the name of the field the validation is for.</summary>
    /// <value>The field's effective name; <see langword="null"/> when the validation covers the whole form, or for a field without a name.</value>
    public string? FieldName { get; }

    /// <summary>Gets the values of the form's named fields.</summary>
    /// <value>The values, as a submission's callbacks receive them; built when first read.</value>
    public FormValues Values => values ??= registry.BuildValues();

    /// <summary>Gets a value indicating whether the validation covers one field rather than the whole form.</summary>
    /// <value><see langword="true"/> for a <see cref="FormValidationTrigger.Change"/> or <see cref="FormValidationTrigger.Blur"/> validation, and for a field's <see cref="FormValidationTrigger.Validate"/>.</value>
    public bool IsFieldScoped { get; }
}
