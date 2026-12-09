namespace Iodine.Headless.Blazor;

// The control a field's registration comes from (the `source` of FieldRootContext.RegisterControl) may tell the field what the
// registration record cannot carry without growing it on every control's re-registration (ADR 16 rule 7). A control that
// implements none of it keeps the defaults.
/// <summary>The optional capabilities of a control that registers with its field.</summary>
internal interface IFieldControlSource
{
    // FFI-STA-04, FFI-FRM-21 (useFieldControlRegistration.ts:48-50; audit F3): Base UI's `value !== undefined`. C# has one null,
    // so a control whose raw value is legitimately null (a Select or a single Combobox with nothing chosen) says so, and the
    // field validates and captures that null rather than the control's projection.
    /// <summary>Gets a value indicating whether the registration's value is the control's raw value even when it is <see langword="null"/>.</summary>
    /// <value>
    /// <see langword="true"/> for a control whose raw value may be <see langword="null"/>; by default <see langword="false"/>, so
    /// a <see langword="null"/> value means no value and the field reads the registration's projection.
    /// </value>
    bool RegistersRawValue => false;

    // FFI-FRM-04, FFI-EVT-01 (audit F4): on Server a value C# writes reaches the element a render batch, or an update, after C#
    // holds it, so a submission's read can find the element behind. A control that can tell says whether it is; one that
    // cannot (the default) is treated as possibly behind.
    /// <summary>Gets a value indicating whether C# holds a value the control's element may not show yet.</summary>
    /// <value>
    /// <see langword="true"/> while a value C# wrote is on its way to the element; <see langword="false"/> while the element
    /// shows C#'s value (or the user owns it); <see langword="null"/>, the default, when the control cannot tell.
    /// </value>
    bool? ElementBehind => null;
}
