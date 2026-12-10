namespace Iodine.Headless.Blazor;

// ADR 19 decision 1: the host a Form cascades to an external validator component. The internal IFormScope extends it, so
// the form's existing fixed CascadingValue<IFormScope> supplies a [CascadingParameter] of this type (Blazor matches a
// cascading parameter whose type is assignable from the supplied value's type; ADR 19 verification item 1). Only a Form
// is a host (ADR 19 decision 9): outside a Form the parameter receives nothing.
/// <summary>
/// Represents a form that external validators can join: a component receives it as a cascading parameter inside a
/// <see cref="Form"/> and registers an <see cref="IFormValidator"/> with it.
/// </summary>
/// <remarks>
/// <para>
/// Declare <c>[CascadingParameter] IFormValidationHost? Host { get; set; }</c> in the validator component; inside a
/// <see cref="Form"/> it receives the form, and outside one it receives nothing.
/// </para>
/// <para>
/// The form calls each registered validator when its fields validate: on every submission, on
/// <see cref="Form.ValidateAsync(string?)"/> and <see cref="FieldRoot.ValidateAsync"/>, and on a field's change or blur
/// as the field's <see cref="ValidationMode"/> decides. A submission waits for every validator and is blocked by any
/// error one reports.
/// </para>
/// </remarks>
public interface IFormValidationHost
{
    /// <summary>Registers a validator with the form.</summary>
    /// <param name="validator">The validator.</param>
    /// <returns>
    /// The registration. Disposing it removes the validator: its pending validations are cancelled and the messages it
    /// reported are removed.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="validator"/> is <see langword="null"/>.</exception>
    /// <remarks>Validators are called, and their messages listed, in the order they were registered.</remarks>
    IDisposable AddValidator(IFormValidator validator);
}
