using Microsoft.AspNetCore.Components.Forms;

namespace Iodine.Headless.Blazor;

// ADR 19 decisions 1, 2 and 4. Messages find fields by FieldIdentifier or by name, never by path; a key that matches no
// registered field, and every form-level message, is shown by FormErrorSummary. The list is created on the first message,
// so a result that reports nothing allocates nothing more (ADR 16 rule 7).
/// <summary>Represents the messages an <see cref="IFormValidator"/> reports for one validation.</summary>
/// <remarks>
/// <para>
/// A message for a field is keyed by the field's <see cref="FieldIdentifier"/>, which matches a control bound to the same
/// member through its expression parameter (such as <c>@bind-Value</c>), or by the field's name. A key that matches
/// several fields applies to each. A message whose key matches no field, and a form-level message, is shown by
/// <see cref="FormErrorSummary"/>; as an error, it blocks the form's submission whether or not that part is rendered.
/// </para>
/// <para>
/// A validation started for one field raises messages only on that field. A complete result (<see cref="IsComplete"/>,
/// the default) also removes the validator's messages from other fields when it no longer reports them; form-level
/// messages are raised only by a validation of the whole form.
/// </para>
/// </remarks>
public sealed class FormValidationResult
{
    private static readonly FormValidationMessage[] s_none = [];

    private List<FormValidationMessage>? messages;

    /// <summary>Gets a value indicating whether the result holds every message the validator has for the whole form.</summary>
    /// <value>
    /// <see langword="true"/>, the default, when the validator checked the whole form: its messages that the result no
    /// longer reports are removed everywhere. <see langword="false"/> when it checked only what the request covers: only
    /// the messages there are replaced.
    /// </value>
    public bool IsComplete { get; init; } = true;

    /// <summary>Gets the messages added to the result, in the order they were added.</summary>
    /// <value>The messages.</value>
    internal IReadOnlyList<FormValidationMessage> Messages => messages is null ? s_none : messages;

    /// <summary>Adds a message for the fields whose control is bound to a member.</summary>
    /// <param name="field">The member's identifier, as <see cref="FieldIdentifier.Create{TField}(System.Linq.Expressions.Expression{Func{TField}})"/> builds it.</param>
    /// <param name="message">The message.</param>
    /// <param name="severity">The severity; <see cref="MessageSeverity.Error"/> by default.</param>
    /// <exception cref="ArgumentNullException"><paramref name="message"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="severity"/> is not a defined value.</exception>
    public void Add(in FieldIdentifier field, string message, MessageSeverity severity = MessageSeverity.Error)
    {
        ArgumentNullException.ThrowIfNull(message);
        Append(new FormValidationMessage(FormValidationMessageKind.Identifier, field, null, message, Checked(severity)));
    }

    /// <summary>Adds a message for the fields with a name.</summary>
    /// <param name="fieldName">The field's effective name, as <see cref="FieldRoot.Name"/> or its control's name gives it.</param>
    /// <param name="message">The message.</param>
    /// <param name="severity">The severity; <see cref="MessageSeverity.Error"/> by default.</param>
    /// <exception cref="ArgumentException"><paramref name="fieldName"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="message"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="severity"/> is not a defined value.</exception>
    public void Add(string fieldName, string message, MessageSeverity severity = MessageSeverity.Error)
    {
        ArgumentException.ThrowIfNullOrEmpty(fieldName);
        ArgumentNullException.ThrowIfNull(message);
        Append(new FormValidationMessage(FormValidationMessageKind.Name, default, fieldName, message, Checked(severity)));
    }

    /// <summary>Adds a message about the form as a whole, which <see cref="FormErrorSummary"/> shows.</summary>
    /// <param name="message">The message.</param>
    /// <param name="severity">The severity; <see cref="MessageSeverity.Error"/> by default.</param>
    /// <exception cref="ArgumentNullException"><paramref name="message"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="severity"/> is not a defined value.</exception>
    public void AddFormMessage(string message, MessageSeverity severity = MessageSeverity.Error)
    {
        ArgumentNullException.ThrowIfNull(message);
        Append(new FormValidationMessage(FormValidationMessageKind.Form, default, null, message, Checked(severity)));
    }

    private static MessageSeverity Checked(MessageSeverity severity) =>
        severity is MessageSeverity.Error or MessageSeverity.Warning ? severity : throw new ArgumentOutOfRangeException(nameof(severity), "Iodine: A message's severity is `MessageSeverity.Error` or `MessageSeverity.Warning`.");

    private void Append(FormValidationMessage message) => (messages ??= []).Add(message);
}

// ADR 19 decision 2: what a message's key is.
/// <summary>Specifies how a validator's message finds the fields it applies to.</summary>
internal enum FormValidationMessageKind
{
    /// <summary>By the identifier of the member a control is bound to.</summary>
    Identifier,

    /// <summary>By a field's effective name.</summary>
    Name,

    /// <summary>To the form as a whole.</summary>
    Form,
}

// Compared by value: a complete result retires the messages it no longer reports (ADR 19 decision 4). FieldIdentifier is
// IEquatable, so the comparison does not box.
/// <summary>One message a validator reported.</summary>
/// <param name="Kind">How the message finds its fields.</param>
/// <param name="Identifier">The member's identifier, for <see cref="FormValidationMessageKind.Identifier"/>.</param>
/// <param name="Name">The field name, for <see cref="FormValidationMessageKind.Name"/>.</param>
/// <param name="Text">The message.</param>
/// <param name="Severity">The severity.</param>
internal readonly record struct FormValidationMessage(FormValidationMessageKind Kind, FieldIdentifier Identifier, string? Name, string Text, MessageSeverity Severity);
