using Iodine.Headless.Blazor.Interop;

namespace Iodine.Headless.Blazor;

// FFI §2 (registry entry), FFI-FRM-04, FFI-FOC-02 and FFI-EVT-01: what a form asks of a registered field's active control. The
// field implements it over its current registration, so the entry a commit copies holds one reference for all of it (ADR 16
// rule 7), where it held the registration's ApplyState and ResolveControlId delegates before (audit F4).
/// <summary>A registered field's active control, as the form reads, focuses and refreshes it.</summary>
internal interface IFieldEntryControl
{
    /// <summary>Gets a value indicating whether the control's element may not show the value C# holds yet.</summary>
    /// <value><see langword="true"/> unless the control tells it is current (<see cref="IFieldControlSource.ElementBehind"/>).</value>
    bool MayBeBehind { get; }

    /// <summary>Gets a value indicating whether a change of the control's value still waits for its element's state.</summary>
    /// <value>
    /// <see langword="true"/> from a change's clear of the form's error until its validation runs (a C#-written control
    /// validates after its refresh answers), or while the control tells its element is behind; only for a control that
    /// can refresh.
    /// </value>
    bool NeedsRefresh { get; }

    // FFI-FRM-04, FFI-EDGE-07 (design point F2 of M2 track 2).
    /// <summary>Takes the value and native validity the module read from the control's element.</summary>
    /// <param name="value">The element's value, or <see langword="null"/>.</param>
    /// <param name="validity">The element's native validity.</param>
    /// <returns><see langword="false"/> when the control takes no such state, so the form tries the validation inputs it keys by id.</returns>
    bool ApplyState(string? value, NativeValidity validity);

    // FFI-FOC-02/FOC-04 (M2 track 6): a group resolves its representative member when the form blocks.
    /// <summary>Resolves the id of the element the form focuses when it blocks a submission on this field.</summary>
    /// <param name="controlId">The entry's control id.</param>
    /// <returns>The id, or <see langword="null"/> for none.</returns>
    string? ResolveControlId(string? controlId);

    /// <summary>Brings the control's value and validity up to date from the browser.</summary>
    /// <returns>A task that completes when the control's refresh answered.</returns>
    Task RefreshAsync();
}
