using System.Text.Json.Serialization;

namespace Iodine.Headless.Blazor.Interop;

// ADR 04 §1 (the `drawer` component module) and Amendments 2026-11-18 (the `dismiss` and `snap-point` points; decision
// 21 (a)); M6 track 8b, issue 279. Slice 1: the Viewport handle of the mouse and pen dismiss gesture. AnsweredDismiss
// is the revision rule of design point 10 (a) (chosen by the user 2026-11-19): the module rolls a dismissal back when
// an update answers it while the drawer is still open.
/// <summary>
/// The options of the <c>drawer</c> module, sent on <c>attach</c> and on every <c>update</c>: the state a drawer's
/// viewport needs to run the swipe gesture on its popup.
/// </summary>
internal sealed record DrawerOptions : TwinOptions
{
    /// <summary>Gets the part the handle serves.</summary>
    /// <value><see cref="DrawerTwin.ViewportRole"/>, the default.</value>
    public string Role { get; init; } = DrawerTwin.ViewportRole;

    /// <summary>Gets a value indicating whether the drawer is open.</summary>
    /// <value><see langword="true"/> while open; the default is <see langword="false"/>.</value>
    public bool Open { get; init; }

    /// <summary>Gets a value indicating whether the drawer's popup is mounted.</summary>
    /// <value><see langword="true"/> while mounted; the default is <see langword="false"/>.</value>
    public bool Mounted { get; init; }

    /// <summary>Gets a value indicating whether the drawer is nested in another dialog.</summary>
    /// <value><see langword="true"/> while nested; the default is <see langword="false"/>.</value>
    public bool Nested { get; init; }

    /// <summary>Gets how many drawers nested in this one are open; a gesture starts only while none is.</summary>
    /// <value>The count; the default is 0.</value>
    public int NestedOpenDrawerCount { get; init; }

    /// <summary>Gets the direction the drawer is swiped to dismiss it.</summary>
    /// <value><c>down</c>, the default, <c>up</c>, <c>left</c> or <c>right</c>.</value>
    public string SwipeDirection { get; init; } = "down";

    /// <summary>Gets the number of the last dismiss request the drawer has answered.</summary>
    /// <value>The number; the default is 0, for none.</value>
    public int AnsweredDismiss { get; init; }

    // DRW-API-02: the snap points travel as the consumer wrote them; the module resolves them against its measurements.
    /// <summary>Gets the snap points as the consumer wrote them, or <see langword="null"/> for none.</summary>
    [JsonConverter(typeof(SnapPointListJsonConverter))]
    public IReadOnlyList<SnapPointValue>? SnapPoints { get; init; }

    /// <summary>Gets the active snap point, or <see langword="null"/> for none.</summary>
    [JsonConverter(typeof(SnapPointJsonConverter))]
    public SnapPointValue? ActiveSnapPoint { get; init; }

    /// <summary>Gets a value indicating whether a release moves at most one snap point at a time.</summary>
    public bool SnapToSequentialPoints { get; init; }

    /// <summary>Gets the number of the last snap point request C# has answered.</summary>
    public int AnsweredSnap { get; init; }

    /// <summary>Gets the number of the last request for no snap point that a consumer canceled, whose dismissal C# dropped.</summary>
    public int CanceledSnap { get; init; }

    // Slice 3 (2026-11-21): DRW-PTR-16's Provider and parent halves, PTR-17, and the popup and indent roles.
    /// <summary>Gets the token of the provider the drawer or the indent is under, or <see langword="null"/> without one.</summary>
    public string? Provider { get; init; }

    /// <summary>Gets the root's frontmost height in pixels; 0 before any measurement.</summary>
    public double FrontmostHeight { get; init; }

    /// <summary>Gets a value indicating whether the drawer is nested in another drawer.</summary>
    public bool HasParent { get; init; }

    /// <summary>Gets the indexes among the references of the enclosing drawers' popups, the nearest first, or <see langword="null"/> for none.</summary>
    public IReadOnlyList<int>? AncestorPopups { get; init; }

    /// <summary>Gets a value indicating whether a nested drawer is open or animating out; read by the popup role.</summary>
    public bool HasNestedDrawer { get; init; }

    /// <summary>Gets a value indicating whether the popup is animating out; read by the popup role.</summary>
    public bool Ending { get; init; }

    // DRW-DOM-11 without a Viewport (the audit of 2026-12-01, F9).
    /// <summary>
    /// Gets a value indicating whether no viewport renders the popup, so the popup role declares the snap point offset
    /// from <see cref="SnapPoints"/>, <see cref="ActiveSnapPoint"/> and <see cref="SwipeDirection"/>; read by the popup role.
    /// </summary>
    /// <value>The default is <see langword="false"/>, which is not sent.</value>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool OutsideViewport { get; init; }

    // Slice 4 (2026-11-21): the swipe-area role.
    /// <summary>Gets a value indicating whether swiping to open is disabled; read by the swipe-area role.</summary>
    public bool Disabled { get; init; }

    /// <summary>Gets the token of the root's interactions session, whose outside-press gate the swipe area closes, or <see langword="null"/>.</summary>
    public string? SessionToken { get; init; }

    /// <summary>Gets the id the popup renders with, or <see langword="null"/>; read by the swipe-area role.</summary>
    public string? PopupId { get; init; }

    /// <summary>Gets the number of the last open request of the swipe area C# has answered.</summary>
    public int AnsweredOpen { get; init; }

    // M6 track 8c (issue 279): DRW-API-11, STR-09, FOC-03, FOC-07, FOC-09; the keyboard role on the Viewport handle.
    /// <summary>Gets a value indicating whether a VirtualKeyboardProvider is under the root; the keyboard role acts only then.</summary>
    public bool Keyboard { get; init; }

    /// <summary>Gets a value indicating whether the root is modal: <see langword="true"/> only for <c>Modal=true</c>, not for trap-focus.</summary>
    public bool Modal { get; init; }

    /// <summary>Gets the number of dialogs and drawers open inside the drawer.</summary>
    public int NestedOpenDialogCount { get; init; }

    /// <summary>Gets the index of the popup element among the references sent with the options.</summary>
    /// <value>The index, or <see langword="null"/>, the default, while no popup is rendered.</value>
    public int? Popup { get; init; }

    /// <summary>Gets the index of the backdrop element among the references sent with the options.</summary>
    /// <value>The index, or <see langword="null"/>, the default, while no backdrop is rendered.</value>
    public int? Backdrop { get; init; }
}
