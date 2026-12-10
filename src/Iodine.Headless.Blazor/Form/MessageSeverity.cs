namespace Iodine.Headless.Blazor;

// ADR 19 decision 7: two severities; a warning never affects validity.
/// <summary>Specifies the severity of a message an <see cref="IFormValidator"/> reports.</summary>
public enum MessageSeverity
{
    /// <summary>An error: the field is invalid, and the form's submission is blocked.</summary>
    Error,

    /// <summary>
    /// A warning: shown to the user without affecting validity. A field's warnings are in
    /// <see cref="FieldValidityState.Warnings"/>; a form's are in <see cref="FormErrorSummaryState.Warnings"/>.
    /// </summary>
    Warning,
}
