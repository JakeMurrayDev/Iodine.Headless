using Iodine.Headless.Blazor.Interop;
using Microsoft.AspNetCore.Components.Forms;

namespace Iodine.Headless.Blazor;

// FFI §2 (registration record `{ controlRef, id, name?, getValue?, value }`), FFI-ALG-12, FFI §6.1
// `registerFieldControl(controlRef, id, value, getValue?, enabled, name?)`. The control handle is the id of the element a
// form focuses (FFI-FOC-01); RefreshAsync asks the browser-side behavior for the control's current value and validity
// before an imperative validation (a commit no event started). ApplyState (FFI-FRM-04, FFI-EDGE-07; design point F2 of M2
// track 2, settled by the orchestrator 2026-10-23): a form validates from the state read in the submit task, as Base UI's submit handler
// reads the DOM. ResolveControlId (FFI-FOC-02/FOC-04; M2 track 6, settled by the orchestrator 2026-10-23): Base UI's controlRef getter.
// Identifier: ADR 19 decision 2.
/// <summary>The registration of a field's active control.</summary>
/// <param name="Id">The control id, which keys the field's entry in the form's registry, or <see langword="null"/>.</param>
/// <param name="Name">The control's own name, which the field uses when it has none, or <see langword="null"/>.</param>
/// <param name="Value">The control's raw value (the initial-value baseline and the validator's argument), or <see langword="null"/> when <paramref name="GetValue"/> supplies it.</param>
/// <param name="GetValue">Returns the control's value as the form's values carry it, or <see langword="null"/> to use <paramref name="Value"/>.</param>
/// <param name="ControlId">The id of the element focused when a form blocks a submission on this field, or <see langword="null"/>.</param>
/// <param name="RefreshAsync">Brings the control's value and validity up to date from the browser, or <see langword="null"/>.</param>
/// <param name="ApplyState">
/// Takes the value and native validity the browser-side behavior read from the control when its form submitted, before
/// the form validates; or <see langword="null"/>.
/// </param>
/// <param name="ResolveControlId">
/// Returns the id of the element a form focuses, read when the form blocks a submission, or <see langword="null"/> to use
/// <paramref name="ControlId"/>. A group resolves its representative member then.
/// </param>
/// <param name="Identifier">
/// The identifier of the member the control is bound to, built from its expression parameter, by which an external
/// validator's messages find the field; or <see langword="null"/> for a control without one.
/// </param>
internal sealed record FieldControlRegistration(
    string? Id,
    string? Name,
    object? Value,
    Func<object?>? GetValue,
    string? ControlId,
    Func<Task>? RefreshAsync,
    Action<string?, NativeValidity>? ApplyState = null,
    Func<string?>? ResolveControlId = null,
    FieldIdentifier? Identifier = null);
