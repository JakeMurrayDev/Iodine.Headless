using System.Text.Json.Serialization;

namespace Iodine.Headless.Blazor.Interop;

// The literal of a value request's reason (SLD-EVT-02), read as an enum, so a request allocates no string for it: the base
// revision F1 of the slider audit (2026-12-01) adds to each request costs a field, and the reason's string was the larger
// cost (ADR 16 rule 7).
/// <summary>Specifies the reason of a value request, as the module writes it.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SliderRequestReason>))]
internal enum SliderRequestReason
{
    /// <summary>A change of the thumb's native input by something other than the module's keys: <c>input-change</c>.</summary>
    [JsonStringEnumMemberName("input-change")]
    InputChange,

    /// <summary>A handled key on a thumb's input: <c>keyboard</c>.</summary>
    [JsonStringEnumMemberName("keyboard")]
    Keyboard,

    /// <summary>A press on the control that did not land on a thumb: <c>track-press</c>.</summary>
    [JsonStringEnumMemberName("track-press")]
    TrackPress,

    /// <summary>A tracked move of the pointer or the finger: <c>drag</c>.</summary>
    [JsonStringEnumMemberName("drag")]
    Drag,
}

// ADR 04 §3 (one message per state change, never per frame) and Amendments 2026-11-18 (the revision rule). The module
// computes the candidate (SLD §4.1), moves the thumb, writes the input's value and reports; nothing is reported for a move
// that leaves the candidate unchanged (SLD-STA-09, SLD-PTR-09). SLD-EVT-01..12.
/// <summary>The payload of a value request: the candidate the module computed and applied optimistically.</summary>
/// <param name="Reason">The reason, sent as its literal: <c>input-change</c>, <c>keyboard</c>, <c>track-press</c> or <c>drag</c>.</param>
/// <param name="ActiveThumbIndex">The index of the thumb whose value the candidate changes.</param>
/// <param name="Values">The candidate, one value per thumb: one element in single mode.</param>
/// <param name="Event">The snapshot of the event that caused the request.</param>
/// <param name="Revision">The module's revision of this act, which the answering update carries back.</param>
/// <param name="BaseRevision">
/// The revision of the last update whose values the module had applied when it computed the candidate (F1 of the slider
/// audit, 2026-12-01): a candidate computed before the module applied the rollback of an act C# refused was computed on that
/// act's optimistic value.
/// </param>
internal sealed record SliderValueRequest(SliderRequestReason Reason, int ActiveThumbIndex, IReadOnlyList<double> Values, EventSnapshot Event, int Revision, int BaseRevision = 0);

// F8 of the slider audit (2026-12-01): ADR 04 §3's handover before a decision point. The snapshot carries no coordinates, so
// on WebAssembly the module hands the press's own fields over before it asks the `press` point, and the Control's consumer
// `onpointerdown` receives them as Blazor's dispatch of the event would build them.
/// <summary>The fields of a control <c>pointerdown</c> that the module hands over before it asks the press decision point.</summary>
/// <param name="Detail">The event's <c>detail</c>.</param>
/// <param name="ScreenX">The <c>screenX</c> coordinate.</param>
/// <param name="ScreenY">The <c>screenY</c> coordinate.</param>
/// <param name="ClientX">The <c>clientX</c> coordinate.</param>
/// <param name="ClientY">The <c>clientY</c> coordinate.</param>
/// <param name="OffsetX">The <c>offsetX</c> coordinate.</param>
/// <param name="OffsetY">The <c>offsetY</c> coordinate.</param>
/// <param name="PageX">The <c>pageX</c> coordinate.</param>
/// <param name="PageY">The <c>pageY</c> coordinate.</param>
/// <param name="MovementX">The <c>movementX</c> distance.</param>
/// <param name="MovementY">The <c>movementY</c> distance.</param>
/// <param name="Button">The button that changed, <c>button</c>.</param>
/// <param name="PointerId">The pointer's <c>pointerId</c>.</param>
/// <param name="Width">The contact's <c>width</c>.</param>
/// <param name="Height">The contact's <c>height</c>.</param>
/// <param name="Pressure">The contact's <c>pressure</c>.</param>
/// <param name="TiltX">The pen's <c>tiltX</c>.</param>
/// <param name="TiltY">The pen's <c>tiltY</c>.</param>
/// <param name="IsPrimary">Whether the pointer is the primary pointer of its type, <c>isPrimary</c>.</param>
internal sealed record SliderPressHandover(
    long Detail,
    double ScreenX,
    double ScreenY,
    double ClientX,
    double ClientY,
    double OffsetX,
    double OffsetY,
    double PageX,
    double PageY,
    double MovementX,
    double MovementY,
    long Button,
    long PointerId,
    float Width,
    float Height,
    float Pressure,
    float TiltX,
    float TiltY,
    bool IsPrimary);

// SLD-STA-08, SLD-PTR-08/11/14/17: `data-dragging` is C#'s, rendered from this report (no mirrored field, ADR 04 §2's Slider
// row names styles only); the end of a gesture is C#'s cue to commit the last value it applied (SLD-EVT-05, SLD-EVT-12).
/// <summary>The payload of a change of the pointer or touch gesture.</summary>
/// <param name="Active">Whether a gesture is in progress.</param>
/// <param name="Dragging">Whether the gesture shows as a drag.</param>
/// <param name="Commit">Whether the gesture ended by a release, which commits the last applied value; <see langword="false"/> when it was dropped.</param>
/// <param name="Event">The snapshot of the release event, or <see langword="null"/> when the gesture did not end by one.</param>
internal sealed record SliderGestureReport(bool Active, bool Dragging, bool Commit, EventSnapshot? Event);

// SLD-STA-06/07, SLD-FOC-03/04, SLD-FRM-05(b)/06; ADR 04 Amendments 2026-10-20 (the blur classification): the module
// classifies each thumb blur by its related target once, and C# applies the focused flag, touched and the onBlur commit.
// The synthetic pair of SLD-KEY-11 is not reported.
/// <summary>The payload of a thumb input's focus or blur.</summary>
/// <param name="Index">The thumb's index.</param>
/// <param name="Focused">Whether the input received focus; <see langword="false"/> for a blur.</param>
/// <param name="Outside">For a blur, whether focus left every thumb of the slider.</param>
/// <param name="Event">The snapshot of the <c>focus</c> or <c>blur</c>.</param>
internal sealed record SliderFocusReport(int Index, bool Focused, bool Outside, EventSnapshot Event);

// SLD-API-22, SLD-EVT-09: where no C# chain ran inside the dispatch (Server), the consumer's C# `onkeydown` runs from this
// report, after the module handled the key (ADR 01's relaxation table, fallback run).
/// <summary>The payload of a key pressed on a thumb input that no C# chain saw inside the dispatch.</summary>
/// <param name="Index">The thumb's index.</param>
/// <param name="Event">The snapshot of the <c>keydown</c>.</param>
internal sealed record SliderKeyReport(int Index, EventSnapshot Event);
