namespace Iodine.Headless.Blazor.Interop;

// FFI-ALG-02 (the eleven ValidityState flags), FFI-FRM-06/08 (willValidate), FFI-ALG-04 (eligibility), FFI-FRM-09 (the
// field's own message is read back out). One message per event carries the value and this state (M2 plan, settled).
/// <summary>
/// The native validity of a validation input as the <c>form</c> module reads it, with the field's own custom message
/// taken out: the flags of <c>ValidityState</c>, <c>validationMessage</c>, <c>willValidate</c> and the eligibility of
/// the input for the enclosing form.
/// </summary>
internal sealed record NativeValidity
{
    /// <summary>Gets the state of an input that has not reported: valid, no message, validating, eligible.</summary>
    /// <value>The default state.</value>
    public static NativeValidity Default { get; } = new() { Valid = true };

    /// <summary>Gets a value indicating whether the browser cannot convert the input.</summary>
    /// <value>The <c>badInput</c> flag.</value>
    public bool BadInput { get; init; }

    /// <summary>Gets a value indicating whether a custom message other than the field's own is set.</summary>
    /// <value>The <c>customError</c> flag.</value>
    public bool CustomError { get; init; }

    /// <summary>Gets a value indicating whether the value does not match the pattern.</summary>
    /// <value>The <c>patternMismatch</c> flag.</value>
    public bool PatternMismatch { get; init; }

    /// <summary>Gets a value indicating whether the value is above the maximum.</summary>
    /// <value>The <c>rangeOverflow</c> flag.</value>
    public bool RangeOverflow { get; init; }

    /// <summary>Gets a value indicating whether the value is below the minimum.</summary>
    /// <value>The <c>rangeUnderflow</c> flag.</value>
    public bool RangeUnderflow { get; init; }

    /// <summary>Gets a value indicating whether the value does not fit the step.</summary>
    /// <value>The <c>stepMismatch</c> flag.</value>
    public bool StepMismatch { get; init; }

    /// <summary>Gets a value indicating whether the value is too long.</summary>
    /// <value>The <c>tooLong</c> flag.</value>
    public bool TooLong { get; init; }

    /// <summary>Gets a value indicating whether the value is too short.</summary>
    /// <value>The <c>tooShort</c> flag.</value>
    public bool TooShort { get; init; }

    /// <summary>Gets a value indicating whether the value does not have the syntax of the type.</summary>
    /// <value>The <c>typeMismatch</c> flag.</value>
    public bool TypeMismatch { get; init; }

    /// <summary>Gets a value indicating whether the value is valid.</summary>
    /// <value>The <c>valid</c> flag.</value>
    public bool Valid { get; init; }

    /// <summary>Gets a value indicating whether a required value is missing.</summary>
    /// <value>The <c>valueMissing</c> flag.</value>
    public bool ValueMissing { get; init; }

    /// <summary>Gets the browser's message for the first failing constraint.</summary>
    /// <value>The <c>validationMessage</c>, empty when valid or barred.</value>
    public string ValidationMessage { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether the input takes part in constraint validation.</summary>
    /// <value>The <c>willValidate</c> flag; <see langword="false"/> for a disabled or read-only input.</value>
    public bool WillValidate { get; init; } = true;

    /// <summary>Gets a value indicating whether the input belongs to the enclosing form and is not disabled.</summary>
    /// <value>The eligibility of the input for the enclosing form.</value>
    public bool Eligible { get; init; } = true;

    /// <summary>Gets a value indicating whether the field's own custom message is still installed on the input.</summary>
    /// <value><see langword="false"/> once someone else replaced or withdrew it, or before the field installed one.</value>
    public bool OwnMessageInstalled { get; init; }
}

// FLD-EVT-01/02/07, FLD-FOC-02, FLD-KEY-01, FFI-ALG-16, FFI-STA-09 (the active-element read), the refresh of a commit no
// event started; one message per event (ADR 04 §3, ADR 16 rule 6).
/// <summary>The payload of a control report: one event of the control, with the element's value and native validity.</summary>
internal sealed record FormControlReport
{
    /// <summary>Gets what happened.</summary>
    /// <value>
    /// <c>input</c> (the value changed), <c>blur</c>, <c>keydown</c>, <c>enter</c> (the deferred Enter commit),
    /// <c>sync</c> (the answer to a refresh), <c>focus</c> (the element was already focused when attached or enabled) or
    /// <c>label</c> (the native label the module looks for changed).
    /// </value>
    public string Type { get; init; } = string.Empty;

    // A `label` report carries the label's id here, so the payload stays one record (ADR 16 rule 7: a field more would
    // cost every report of every control).
    /// <summary>Gets the element's value, or the id of the native label a <c>label</c> report found.</summary>
    /// <value>The live value, or <see langword="null"/> for an element without one; for a <c>label</c> report, the label's id, or <see langword="null"/> when there is none.</value>
    public string? Value { get; init; }

    /// <summary>Gets the element's native validity.</summary>
    /// <value>The validity, with the field's own custom message taken out.</value>
    public NativeValidity? Validity { get; init; }

    /// <summary>Gets the snapshot of the event.</summary>
    /// <value>The snapshot, or <see langword="null"/> for a report no event caused.</value>
    public EventSnapshot? Event { get; init; }

    /// <summary>Gets a value indicating whether the element's form owner is the enclosing form.</summary>
    /// <value>For <c>keydown</c> and <c>enter</c>: whether the input belongs to the form whose id the options carry.</value>
    public bool SameForm { get; init; }

    // The input revision: ADR 04 Amendments 2026-12-01 (the revision rule widened to the `form` module's controlled value).
    /// <summary>Gets the refresh the report answers, or the input revision of an <c>input</c> report.</summary>
    /// <value>
    /// For <c>sync</c>: the revision of the options that asked for it. For <c>input</c>: the module's input revision, one
    /// more than the last, which <see cref="FormControlOptions.ValueRevision"/> echoes.
    /// </value>
    public int Revision { get; init; }
}

// FFI-EDGE-02, FLD-EDGE-02 (the development mismatch report, once per nativeLabel value).
/// <summary>The payload of the label mismatch report: the rendered element contradicts the declared mode.</summary>
/// <param name="ExpectedNative"><see langword="true"/> when the label is declared native but its element is not a <c>label</c>.</param>
internal sealed record LabelMismatch(bool ExpectedNative);

// FRM-EVT-01, FFI-ALG-05, FFI-FRM-04, FFI-EDGE-07 (M2 track 2; design points F1 and F2).
/// <summary>The state the module read from one control enrolled on a form, when the form submitted.</summary>
internal sealed record FormControlState
{
    /// <summary>Gets the control element's id.</summary>
    /// <value>The id the control's field registered under.</value>
    public string Id { get; init; } = string.Empty;

    /// <summary>Gets the control's value.</summary>
    /// <value>The live value, or <see langword="null"/> for an element without one.</value>
    public string? Value { get; init; }

    /// <summary>Gets the control's native validity.</summary>
    /// <value>The validity, with the field's own custom message taken out.</value>
    public NativeValidity Validity { get; init; } = NativeValidity.Default;
}

/// <summary>One native submission of a form, which the module prevented.</summary>
internal sealed record FormSubmitRequest
{
    /// <summary>Gets the snapshot of the <c>submit</c> event.</summary>
    /// <value>The snapshot, taken after the module prevented the event's default.</value>
    public EventSnapshot Event { get; init; } = EventSnapshot.CreatePlaceholder();

    /// <summary>Gets the id of the element that submitted the form.</summary>
    /// <value>The submitter's id, or <see langword="null"/> when there is none or it has no id.</value>
    public string? SubmitterId { get; init; }

    /// <summary>Gets the state of every control enrolled on the form.</summary>
    /// <value>The states, in the order the controls attached.</value>
    public IReadOnlyList<FormControlState> Controls { get; init; } = [];
}

// FRM-API-05, FFI-FRM-04 (audit F2): a form element handle's `read`, the state of every enrolled control as a submission reads
// it, for a validation no submission started.
/// <summary>The state the module read from every control enrolled on a form, answering the form handle's <c>read</c>.</summary>
internal sealed record FormControlStates
{
    /// <summary>Gets the state of every control enrolled on the form.</summary>
    /// <value>The states, in the order the controls attached.</value>
    public IReadOnlyList<FormControlState> Controls { get; init; } = [];
}

/// <summary>C#'s answer to a submission's request or commit.</summary>
internal sealed record FormSubmitAnswer
{
    /// <summary>Represents the verdict that re-issues the submission.</summary>
    public const string SubmitVerdict = "submit";

    // FRM-EVT-01, FRM-EVT-02 (the review of the field and form audit, item 1).
    /// <summary>
    /// Represents the verdict of a request that passed validation on a runtime that is not in-process: no callback has run,
    /// and the module sends the commit when no control changed since its read, or the request again.
    /// </summary>
    public const string ProceedVerdict = "proceed";

    /// <summary>Represents the verdict of a submission that validation blocked.</summary>
    public const string BlockedVerdict = "blocked";

    /// <summary>Represents the verdict of a submission C# handled itself.</summary>
    public const string HandledVerdict = "handled";

    /// <summary>Gets the verdict.</summary>
    /// <value>
    /// <see cref="SubmitVerdict"/>, <see cref="BlockedVerdict"/>, <see cref="HandledVerdict"/> or, for a request,
    /// <see cref="ProceedVerdict"/>.
    /// </value>
    public string Verdict { get; init; } = HandledVerdict;

    /// <summary>Gets the ids of the invalid fields' controls, in registration order.</summary>
    /// <value>For <see cref="BlockedVerdict"/>: the controls the module focuses the first of; otherwise <see langword="null"/>.</value>
    public IReadOnlyList<string>? Focus { get; init; }
}

// M5 track 4, design point 4 (a)+(i) (settled by the orchestrator 2026-11-04): one message per autofilled `change` of a list
// root's form-participation input (ADR 16 rule 6); the root matches the text to an item after the force-mount batch.
/// <summary>The payload of an autofill report: the text the browser filled in a list root's hidden input.</summary>
internal sealed record FormAutofillReport
{
    /// <summary>Gets the text the input held when its <c>change</c> was dispatched.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether a handler had prevented the <c>change</c> when the module read it.</summary>
    public bool DefaultPrevented { get; init; }

    /// <summary>Gets the <c>change</c> event, as JavaScript saw it.</summary>
    public EventSnapshot Event { get; init; } = EventSnapshot.CreatePlaceholder();
}
