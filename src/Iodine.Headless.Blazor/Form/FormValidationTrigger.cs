namespace Iodine.Headless.Blazor;

// ADR 19 decision 3: the form calls its validators where a field runs its own validator.
/// <summary>Specifies why a <see cref="Form"/> asks its validators for a verdict.</summary>
public enum FormValidationTrigger
{
    /// <summary>The form is being submitted; the validation covers the whole form, and the submission waits for it.</summary>
    Submit,

    /// <summary>
    /// <see cref="Form.ValidateAsync(string?)"/> or <see cref="FieldRoot.ValidateAsync"/> was called; the validation covers
    /// the whole form, or the one field named by <see cref="FormValidationRequest.Field"/>.
    /// </summary>
    Validate,

    /// <summary>A field's value changed while the field validates on change; the validation covers that field.</summary>
    Change,

    /// <summary>A field lost focus while it validates on blur; the validation covers that field.</summary>
    Blur,
}
