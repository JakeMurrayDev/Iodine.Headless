using Iodine.Headless.Blazor.Interop;

namespace Iodine.Headless.Blazor;

// FFI §2 (validation input(s)): `validation.inputRef` for a control with one native input, `registeredInputs` for a group
// (tracks 6 and 8). The browser's ValidityState is the form module's: the input holds the state its last report carried
// (FFI-ALG-02, with the field's own message read out, FFI-FRM-09), and the custom message the field wants installed, which
// its owner sends to the module (the module writes it, FFI-FRM-09/10).
/// <summary>One native input whose validity a field reads: the state the browser last reported for it and the field's own message for it.</summary>
internal sealed class FieldValidationInput
{
    private readonly Action<FieldValidationInput> ownMessageChanged;
    private string? flushedMessage;
    private bool replaced;

    /// <summary>Initializes a new instance of the <see cref="FieldValidationInput"/> class.</summary>
    /// <param name="ownMessageChanged">Sends the field's own message to the browser-side behavior after a commit changed it.</param>
    public FieldValidationInput(Action<FieldValidationInput> ownMessageChanged)
    {
        this.ownMessageChanged = ownMessageChanged;
    }

    /// <summary>Gets the native validity the input last reported.</summary>
    /// <value>The state with the field's own message taken out; <see cref="NativeValidity.Default"/> before the first report.</value>
    public NativeValidity State { get; private set; } = NativeValidity.Default;

    /// <summary>Gets or sets the id of the element focused when a form blocks a submission on this input's field.</summary>
    /// <value>The control element's id, or <see langword="null"/>.</value>
    public string? ControlId { get; set; }

    // FFI-FRM-09/10 (audit F15): a message someone else replaced or withdrew since the last flush is installed again by the
    // next flush, even when the field's message is unchanged, so its owner sends it even if its options are equal.
    /// <summary>Gets a value indicating whether the flush in progress installs again a message someone else replaced.</summary>
    /// <value><see langword="true"/> inside the owner's callback of such a flush; otherwise <see langword="false"/>.</value>
    public bool Reinstalling { get; private set; }

    /// <summary>Gets the custom message the field wants installed on the input.</summary>
    /// <value>The message, or <see langword="null"/> when the field has none installed.</value>
    public string? OwnMessage { get; private set; }

    // findRepresentativeInput reads `input.validity.valid` before the field clears its own message.
    /// <summary>Gets a value indicating whether the input is valid with the field's own message counted.</summary>
    /// <value><see langword="true"/> when the native state is valid and the field installed no message.</value>
    public bool IsCurrentlyValid => State.Valid && string.IsNullOrEmpty(OwnMessage);

    // FFI-FRM-09: a message someone else replaced or withdrew is the field's no longer, so a commit that wants it installed
    // installs it again, as Base UI's commit re-installs over a foreign message.
    /// <summary>Records the native validity an input reported.</summary>
    /// <param name="state">The state with the field's own message taken out.</param>
    public void Report(NativeValidity state)
    {
        State = state;
        if (!state.OwnMessageInstalled)
        {
            replaced |= flushedMessage is not null;
            flushedMessage = null;
        }
    }

    /// <summary>Records the custom message the field wants installed.</summary>
    /// <param name="message">The message, or <see langword="null"/> to withdraw it.</param>
    public void SetOwnMessage(string? message) => OwnMessage = message;

    // The second review of ADR 05 Amendments 2026-12-03, item 1b: a commit that runs after its element moved on reads the
    // native state its event reported; nothing about the field's own message changes, so none of Report's bookkeeping runs.
    /// <summary>Replaces the native state without a report, for a commit that reads the state its event reported.</summary>
    /// <param name="state">The state to read.</param>
    /// <returns>The state it replaced.</returns>
    public NativeValidity Swap(NativeValidity state)
    {
        NativeValidity previous = State;
        State = state;
        return previous;
    }

    /// <summary>Sends the field's own message when it changed since the last flush.</summary>
    public void Flush()
    {
        if (string.Equals(OwnMessage, flushedMessage, StringComparison.Ordinal))
        {
            return;
        }

        flushedMessage = OwnMessage;
        Reinstalling = replaced && OwnMessage is not null;
        replaced = false;
        try
        {
            ownMessageChanged(this);
        }
        finally
        {
            Reinstalling = false;
        }
    }
}
