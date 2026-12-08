using System.Text.Json.Serialization;

namespace Iodine.Headless.Blazor.Interop;

// ADR 04 §1 and §3; UBT-API-01, UBT-ALG-01..07, UBT-EDGE-01..03 (button-behavior.md §6.1 and §6.3); the hidden-input
// bridge and the Enter suppression, UBT-EVT-09 and UBT-KEY-06 (ADR 12 Amendments 2026-10-22 item 4; ADR 04 Amendments
// 2026-10-18 item 4); the input item of Toolbar.Input, UBT-DOM-12 (ADR 04 Amendments 2026-10-26)
/// <summary>
/// The options of the <c>button</c> module: the mechanism's configuration, sent on <c>attach</c> and on every
/// <c>update</c>. The part renders the button attributes itself; the module owns keyboard activation, press
/// suppression and the press-and-hold repeater.
/// </summary>
/// <remarks>The module owns no style property, so a part leaves <see cref="TwinOptions.Style"/> unset.</remarks>
internal sealed record ButtonOptions : TwinOptions
{
    /// <summary>Gets a value indicating whether the element ignores presses and keyboard activation.</summary>
    /// <value><see langword="true"/> while the part is disabled; the default is <see langword="false"/>.</value>
    public bool Disabled { get; init; }

    /// <summary>Gets a value indicating whether a disabled element stays focusable and in the tab order.</summary>
    /// <value>
    /// <see langword="true"/> or <see langword="false"/> when the part specifies it; <see langword="null"/>, the default,
    /// when it does not, in which case a composite item counts as focusable.
    /// </value>
    public bool? FocusableWhenDisabled { get; init; }

    /// <summary>Gets a value indicating whether the element is declared a native <c>&lt;button&gt;</c>.</summary>
    /// <value><see langword="true"/>, the default, for native mode; <see langword="false"/> for an element that is not a button.</value>
    public bool Native { get; init; } = true;

    /// <summary>Gets a value indicating whether the element is an item of a composite widget.</summary>
    /// <value>
    /// <see langword="true"/> when Space activates on keydown, as in a toolbar or a menu: the part's explicit value, or
    /// whether it renders inside a composite root. The default is <see langword="false"/>.
    /// </value>
    public bool Composite { get; init; }

    /// <summary>Gets a value indicating whether the element's clicks are forwarded to the hidden input rendered after it.</summary>
    /// <value>
    /// <see langword="true"/> for a part that renders a visually hidden checkbox or radio input as its next sibling: a root
    /// click is default-prevented and dispatched on the input with its modifiers, the input's clicks do not propagate, and
    /// each toggle reaches <see cref="ButtonTwin.Toggled"/> or <see cref="ButtonTwin.ToggleDecider"/>. The default is
    /// <see langword="false"/>, which is not sent.
    /// </value>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool HiddenInput { get; init; }

    /// <summary>Gets a value indicating whether the bridged input refuses user toggles.</summary>
    /// <value>
    /// <see langword="true"/> to ignore root clicks and revert clicks that reach the input; the default is
    /// <see langword="false"/>, which is not sent. It has no effect unless <see cref="HiddenInput"/> is set.
    /// </value>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ReadOnly { get; init; }

    /// <summary>Gets a value indicating whether an <c>Enter</c> keydown is prevented and never activates the element.</summary>
    /// <value>
    /// <see langword="true"/> for a checkbox or a radio, in either mode and whatever the key's target; the default is
    /// <see langword="false"/>, which is not sent.
    /// </value>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool SuppressEnter { get; init; }

    // UBT-DOM-12, TLB-KEY-13, TLB-PTR-02; ADR 04 Amendments 2026-10-26 (the button row, chosen by the user 2026-10-26)
    /// <summary>Gets a value indicating whether the element is a toolbar input, which no key activates.</summary>
    /// <value>
    /// <see langword="true"/> for a toolbar input: Enter and Space never click it and its Space is typed, while a disabled,
    /// focusable input still has every key but Tab and its clicks and pointer presses prevented; the default is
    /// <see langword="false"/>, which is not sent.
    /// </value>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool InputItem { get; init; }

    /// <summary>Gets the press-and-hold repeater's timing, which turns the repeater on.</summary>
    /// <value>The timing, or <see langword="null"/>, the default, for no repeater.</value>
    public PressAndHoldOptions? PressAndHold { get; init; }

    /// <summary>Gets a value indicating whether the module reports how each press happened.</summary>
    /// <value><see langword="true"/> to receive <see cref="ButtonTwin.InteractionReported"/>; the default is <see langword="false"/>.</value>
    public bool ReportInteractionType { get; init; }

    /// <summary>Gets a value indicating whether the module checks that the element matches <see cref="Native"/>.</summary>
    /// <value>The state of the library's development warnings switch unless set.</value>
    public bool DevelopmentChecks { get; init; } = DevelopmentWarnings.IsEnabled;

    // MNU-EDGE-06 (MenuSubmenuTrigger.tsx:134-145; settled by the orchestrator 2026-11-10 as option (a)).
    /// <summary>Gets a value indicating whether the module checks for an element rendered disabled while the part is not.</summary>
    /// <value><see langword="true"/> for a part that warns about it; the default <see langword="false"/> is not sent.</value>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool DisabledElementCheck { get; init; }
}

// UBT-ALG-07; button-behavior.md §2 (timing constants)
/// <summary>The timing of the press-and-hold repeater.</summary>
internal sealed record PressAndHoldOptions
{
    /// <summary>Gets the interval between repeated ticks.</summary>
    /// <value>The interval in milliseconds; the default is 60.</value>
    public int TickDelay { get; init; } = 60;

    /// <summary>Gets the delay between the first tick and the first repeated tick.</summary>
    /// <value>The delay in milliseconds; the default is 400.</value>
    public int StartDelay { get; init; } = 400;

    /// <summary>Gets the touch movement that cancels the hold as a scroll.</summary>
    /// <value>The distance in CSS pixels; the default is 8.</value>
    public int ScrollDistance { get; init; } = 8;

    // UBT-PTR-20, NUM-PTR-02; issue 277 deliverable 3 (ii), decision 16 (a), chosen by the user 2026-11-18. In this nested
    // record, not in ButtonOptions, so the parts without a repeater allocate the same options as before.
    /// <summary>Gets the id of the element a mouse press focuses, with the caret at the end, before the first tick.</summary>
    /// <value>The id of NumberField's input, or <see langword="null"/>, the default, which is not sent; touch and pen presses never focus it.</value>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FocusTarget { get; init; }

    // NUM-PTR-03, UBT-PTR-06/07; issue 277 deliverable 3 (iii), decision 16 (a), chosen by the user 2026-11-18.
    /// <summary>Gets the counter that stops a running sequence when it changes, as a tick that applied nothing does.</summary>
    /// <value>The number of stops C# requested; the default 0 is not sent. The release is still reported after a stop.</value>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Stop { get; init; }
}
