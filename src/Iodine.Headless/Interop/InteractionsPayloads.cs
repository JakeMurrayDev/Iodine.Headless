namespace Iodine.Headless.Interop;

// ADR 04 Amendments 2026-10-27 (decision 3: every request a handle makes; the decision point press; chosen by the user
// 2026-10-27); the payload names are design point 6 of M4 track 3 (accepted by the orchestrator 2026-10-27).
/// <summary>The payload of an open-change request the module made: a hover, focus, outside press, reference press, Escape or group close.</summary>
/// <param name="Open">The open state requested.</param>
/// <param name="Reason">The reason's literal, for example <c>trigger-hover</c> or <c>outside-press</c>.</param>
/// <param name="Event">The snapshot of the event that caused the request, or <see langword="null"/> when none did.</param>
/// <param name="TriggerId">The id of the trigger that opens the popup, or <see langword="null"/> for a close.</param>
/// <param name="Instant">
/// <see langword="true"/> when the request belongs to a tooltip group's instant phase, so the popup renders its instant
/// state in the same render as its open state; the default is <see langword="false"/>.
/// </param>
/// <param name="Request">
/// The number a trigger's handle gave the request, which the session answers in <see cref="InteractionsSessionOptions.Ran"/>
/// once the popup's store ran it, committed or not (ADR 04 Amendments 2026-12-01); 0, the default, for a request of another
/// handle.
/// </param>
internal sealed record InteractionsRequest(bool Open, string Reason, EventSnapshot? Event, string? TriggerId, bool Instant = false, int Request = 0);

// Deferred: M5 track 2, the consumer's declined onmousedown (ADR 01 Amendments 2026-11-04).
/// <summary>The payload of a press reported after its dispatch: the open state it computed and how it happened.</summary>
/// <param name="Open">The open state the press requests.</param>
/// <param name="Reason">The reason's literal: <c>trigger-press</c> or <c>input-press</c>.</param>
/// <param name="TriggerId">The id of the pressed trigger.</param>
/// <param name="InteractionType"><c>mouse</c>, <c>touch</c>, <c>pen</c>, <c>keyboard</c>, or the empty string when unknown.</param>
/// <param name="Event">The snapshot of the click or mousedown.</param>
/// <param name="Deferred">
/// <see langword="true"/> when the press fired after a frame or a touch delay, so Blazor already dispatched its event to
/// the trigger; the default is <see langword="false"/>.
/// </param>
/// <param name="Request">
/// The number the trigger's handle gave the press, which the session answers in
/// <see cref="InteractionsSessionOptions.Ran"/> once the press ran, committed, canceled or vetoed (ADR 04 Amendments 2026-12-01).
/// </param>
internal sealed record InteractionsPress(bool Open, string Reason, string? TriggerId, string InteractionType, EventSnapshot Event, bool Deferred = false, int Request = 0);

// Deferred: M5 track 2, the consumer's declined onmousedown (ADR 01 Amendments 2026-11-04).
/// <summary>The press handed over inside the dispatch just before the press decision point asks about it.</summary>
/// <param name="Open">The open state the press requests.</param>
/// <param name="Reason">The reason's literal: <c>trigger-press</c> or <c>input-press</c>.</param>
/// <param name="TriggerId">The id of the pressed trigger.</param>
/// <param name="InteractionType"><c>mouse</c>, <c>touch</c>, <c>pen</c>, <c>keyboard</c>, or the empty string when unknown.</param>
/// <param name="Deferred">
/// <see langword="true"/> when the press fired after a frame or a touch delay, so Blazor already dispatched its event to
/// the trigger; the default is <see langword="false"/>.
/// </param>
/// <param name="Request">
/// The number the trigger's handle gave the press, which the session answers in
/// <see cref="InteractionsSessionOptions.Ran"/> once the press ran, committed, canceled or vetoed (ADR 04 Amendments 2026-12-01).
/// </param>
internal sealed record InteractionsPressing(bool Open, string Reason, string? TriggerId, string InteractionType, bool Deferred = false, int Request = 0);

// FLT-EVT-01: the reasons the module requests with. Events/ has no parser (it is not this track's to edit), so the
// mapping of the module's literals lives here.
/// <summary>Conversions of the literals the <c>interactions</c> module reports.</summary>
internal static class InteractionsLiterals
{
    /// <summary>Parses the literal of a reason the module requests with.</summary>
    /// <param name="literal">The literal, for example <c>escape-key</c>.</param>
    /// <returns>The reason.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="literal"/> is not a reason the module reports.</exception>
    public static EventReason ParseReason(string literal)
    {
        return literal switch
        {
            "none" => EventReason.None,
            "trigger-press" => EventReason.TriggerPress,
            "trigger-hover" => EventReason.TriggerHover,
            "trigger-focus" => EventReason.TriggerFocus,
            "outside-press" => EventReason.OutsidePress,
            "input-press" => EventReason.InputPress,
            "focus-out" => EventReason.FocusOut,
            "escape-key" => EventReason.EscapeKey,
            // Menu's sibling close and drag-release cancel (M5 track 6).
            "sibling-open" => EventReason.SiblingOpen,
            "cancel-open" => EventReason.CancelOpen,
            _ => throw new ArgumentOutOfRangeException(nameof(literal), $"Iodine: `{literal}` is not a reason the `interactions` module reports."),
        };
    }
}

// ADR 04 Amendments 2026-11-04 (design point 4): the `interactions` module's readPlatformFlags. `Ios`: NUM-STA-19, issue 277,
// granted by the orchestrator 2026-11-18.
/// <summary>The platform hints the <c>interactions</c> module reports.</summary>
/// <param name="VoiceOver">Whether VoiceOver may be running.</param>
/// <param name="Mac">Whether the platform is macOS.</param>
/// <param name="Ios">
/// Whether the platform is iOS, where NumberField's input renders <c>inputmode</c> <c>decimal</c> or <c>text</c> instead of
/// <c>numeric</c>; <see langword="false"/> when the module does not send it.
/// </param>
internal sealed record PlatformFlagsPayload(bool VoiceOver, bool Mac, bool Ios = false);
