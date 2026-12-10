namespace Iodine.Headless.Blazor;

// ADR 19 decision 1: the form pulls each validator's verdict, so it can await, cancel and tell what is pending.
/// <summary>Represents a validator that takes part in a <see cref="Form"/>'s validation, registered through <see cref="IFormValidationHost"/>.</summary>
public interface IFormValidator
{
    /// <summary>Validates the form, or one of its fields.</summary>
    /// <param name="request">What the form asks: the reason, the field the validation is for, and the form's values.</param>
    /// <param name="cancellationToken">
    /// The token the form cancels when the validation is no longer needed: a newer validation of the same field or of the
    /// whole form started, the validator was removed, or the form was disposed.
    /// </param>
    /// <returns>The messages the validator reports.</returns>
    /// <remarks>
    /// <para>
    /// A validation started for a field raises messages only on that field; set <see cref="FormValidationResult.IsComplete"/>
    /// (the default) when the result holds every message the validator has for the whole form, so the form can also
    /// remove messages the validator no longer reports on other fields.
    /// </para>
    /// <para>
    /// An exception other than the cancellation the form asked for goes to the form's error boundary, and a submission
    /// waiting for the validator is blocked.
    /// </para>
    /// </remarks>
    ValueTask<FormValidationResult> ValidateAsync(FormValidationRequest request, CancellationToken cancellationToken);
}
