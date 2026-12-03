namespace Iodine.Headless.Interop;

// NAV-PTR-18, NAV-STA-06; design point 4 of M5 track 5 (a report with no veto, sent 2026-11-04, the user's): a Trigger's
// mouseenter, click or open key. Reason is the request's literal (`trigger-hover`, `trigger-press`, `list-navigation`),
// or null when the activation requests nothing (the menu is closed); Direction is the literal of the new activation
// direction (`left`, `right`, `up`, `down`), or null to keep the current one. On WebAssembly the module invokes the same
// method synchronously, so the request renders inside the dispatch (Base UI's flushSync).
/// <summary>Represents the activation a trigger reported.</summary>
/// <param name="Reason">The literal of the request's reason, or <see langword="null"/> when nothing is requested.</param>
/// <param name="Direction">The literal of the new activation direction, or <see langword="null"/> to keep the current one.</param>
/// <param name="Event">The event the activation came from.</param>
/// <param name="Dispatching">
/// <see langword="true"/> when the activation was invoked inside its click's dispatch (WebAssembly), so a later
/// <c>OnDispatchEnd</c> reports the dispatch's end; otherwise <see langword="null"/>.
/// </param>
internal sealed record NavigationMenuActivation(string? Reason, string? Direction, EventSnapshot? Event, bool? Dispatching = null);

// NAV-FOC-10, NAV-FOC-11, NAV-KEY-11, NAV-KEY-13: a blur or a guard that leaves the menu, a `focus-out` close request; the
// module sends one at a time until the Root's Answered moves (ADR 04 Amendments 2026-10-28, widened 2026-10-29).
/// <summary>Represents a focus-out close a trigger, a link or a guard reported.</summary>
/// <param name="Event">The focus event.</param>
internal sealed record NavigationMenuFocusOut(EventSnapshot? Event);

// NAV-STA-09, NAV-FOC-07, NAV-KEY-12: a change the module made to the Root's viewportInert, which C# renders as the inline
// Viewport's `inert`.
/// <summary>Represents a change of the viewport's inert flag the module reported.</summary>
/// <param name="Inert">The new value.</param>
internal sealed record NavigationMenuViewportInertChange(bool Inert);

// NavigationMenuRoot.tsx:160-170; ADR 04 Amendments 2026-12-03 (the pre-release audit's popup F3).
/// <summary>Represents the end of the inline Viewport target's exit.</summary>
/// <param name="Revision">The menu's count of open changes the exit belongs to, as the module stamped it.</param>
internal sealed record NavigationMenuExitCompletion(int Revision = 0);

// NAV-EVT-02: the reasons an activation requests with. The `interactions` literals have no `list-navigation`, so the
// module's three are mapped here (the InteractionsLiterals precedent).
/// <summary>Conversions of the literals the <c>navigation-menu</c> module reports.</summary>
internal static class NavigationMenuLiterals
{
    /// <summary>Parses the literal of a reason an activation requests with.</summary>
    /// <param name="literal">The literal: <c>trigger-hover</c>, <c>trigger-press</c> or <c>list-navigation</c>.</param>
    /// <returns>The reason.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="literal"/> is not a reason the module reports.</exception>
    public static EventReason ParseReason(string literal)
    {
        return literal switch
        {
            "trigger-hover" => EventReason.TriggerHover,
            "trigger-press" => EventReason.TriggerPress,
            "list-navigation" => EventReason.ListNavigation,
            _ => throw new ArgumentOutOfRangeException(nameof(literal), $"Iodine: `{literal}` is not a reason the `navigation-menu` module reports."),
        };
    }
}
