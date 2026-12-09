using System.Text.Json.Serialization;

namespace Iodine.Headless.Blazor.Interop;

// ADR 04 §1 (transitions row), §2 (every animated part: data-starting-style, data-ending-style; the convergent write)
// and Amendments 2026-10-18 (handover at attach); TRN-ALG-01, TRN §6.1 (machine options per consumer), TRN-API-01..03,
// TRN-DOM-06..09, TRN-ALG-04 (completion watchers), TRN-ALG-07 (reveal). AnimateInitialOpen has no field: C# renders
// the initial status (TRN-STA-02/12/13) and sends it as Status, so the module starts from what was rendered.
// ExternalExit: COL-STA-05, COL-DOM-03/06 (the Root and Trigger stay 'ending' until the Panel's exit ends; ADR 01
// Amendments 2026-10-21, no new row for parts whose exit another part completes).
// OpenSelector: ADR 04 Amendments 2026-10-21, the open input read from the applied batch (ADR 01 decision 4,
// "post-commit, pre-paint, DOM-only work").
/// <summary>
/// The options of the <c>transitions</c> module, sent on <c>attach</c> and on every <c>update</c>. From
/// <c>attach</c> on, the module writes the element's <c>data-starting-style</c> and <c>data-ending-style</c> and
/// reports the status back; the part keeps rendering every other attribute.
/// </summary>
/// <remarks>
/// <see cref="TwinOptions.Style"/> is applied only when it is set: a part whose style the module does not own leaves
/// it <see langword="null"/> and keeps rendering its style.
/// </remarks>
internal sealed record TransitionsOptions : TwinOptions
{
    /// <summary>Gets a value indicating whether the part is open, which is the input of the transition machine.</summary>
    /// <value><see langword="true"/> while open; the default is <see langword="false"/>.</value>
    public bool Open { get; init; }

    /// <summary>Gets a value indicating whether the part was mounted when its element was rendered.</summary>
    /// <value>The mounted flag of the render the element was attached in; read on <c>attach</c> only.</value>
    public bool Mounted { get; init; }

    /// <summary>Gets the transition status the element was rendered with.</summary>
    /// <value>The status of the render the element was attached in, or <see langword="null"/> for the unset status; read on <c>attach</c> only.</value>
    [JsonConverter(typeof(TransitionStatusJsonConverter))]
    public TransitionStatus? Status { get; init; }

    /// <summary>Gets a value indicating whether a settled open part reports <see cref="TransitionStatus.Idle"/> instead of the unset status.</summary>
    /// <value>
    /// <see langword="true"/> also makes a reopen during the exit pass through <see cref="TransitionStatus.Starting"/>;
    /// the default is <see langword="false"/>.
    /// </value>
    public bool EnableIdleState { get; init; }

    /// <summary>Gets a value indicating whether <see cref="TransitionStatus.Ending"/> is applied one frame after the closing render instead of in it.</summary>
    /// <value><see langword="true"/> to keep the open styles for one frame, during which the part can be measured; the default is <see langword="false"/>.</value>
    public bool DeferEndingState { get; init; }

    /// <summary>Gets a value indicating whether the element stays in the document while the part is not mounted.</summary>
    /// <value><see langword="false"/>, the default, when the part removes the element once its exit has finished.</value>
    public bool KeepMounted { get; init; }

    /// <summary>Gets a value indicating whether the closed, unmounted element is hidden with <c>hidden="until-found"</c> so that find-in-page can reveal it.</summary>
    /// <value><see langword="true"/> to write the literal and keep <c>data-starting-style</c> while hidden; the default is <see langword="false"/>.</value>
    public bool HiddenUntilFound { get; init; }

    /// <summary>Gets a value indicating whether a kept element carries <c>hidden</c> while the part is not mounted.</summary>
    /// <value>
    /// <see langword="true"/> for a container, which the module hides as soon as its exit finishes, ahead of the render
    /// that hides it; <see langword="false"/>, the default, for an indicator-style element that stays visible.
    /// </value>
    public bool HiddenWhenUnmounted { get; init; }

    /// <summary>Gets a value indicating whether the module never writes <c>data-ending-style</c> and reports the ending phase as the unset status.</summary>
    /// <value><see langword="true"/> for a kept element that should not play an exit transition; its exit is still awaited. The default is <see langword="false"/>.</value>
    public bool SuppressEndingStyle { get; init; }

    /// <summary>Gets a value indicating whether the module also reports when the enter animations of an open have finished.</summary>
    /// <value><see langword="true"/> to receive <see cref="TransitionsTwin.TransitionCompleted"/> for the open side; the default is <see langword="false"/>.</value>
    public bool ReportOpenComplete { get; init; }

    /// <summary>Gets a value indicating whether the module listens for the browser's <c>beforematch</c> event on the element.</summary>
    /// <value><see langword="true"/> to receive the reveal decision (<see cref="TransitionsTwin.RevealDecider"/>) and the reveal request (<see cref="TransitionsTwin.RevealRequestHandler"/>); the default is <see langword="false"/>.</value>
    public bool RevealOnBeforeMatch { get; init; }

    /// <summary>Gets the number of times the part has asked the module to unmount the element.</summary>
    /// <value>
    /// A count that the part increases to end the exit itself, for example when another part's exit has finished; an
    /// increase while the part is open is dropped. The default is 0.
    /// </value>
    public int UnmountRequests { get; init; }

    /// <summary>Gets a value indicating whether another part's exit ends this element's.</summary>
    /// <value>
    /// <see langword="true"/> when the module does not wait for the element's own exit animations and the exit ends only
    /// when <see cref="UnmountRequests"/> increases, as for a collapsible's root and trigger, whose ending phase lasts
    /// until the panel's has finished; the default is <see langword="false"/>.
    /// </value>
    public bool ExternalExit { get; init; }

    /// <summary>Gets the CSS selector that the element matches while the part renders it open.</summary>
    /// <value>
    /// A selector over attributes the part renders, such as <c>[data-open]</c>. When set, the module reads the open
    /// state from the element after every render, before paint, and no longer reads <see cref="Open"/> after
    /// <c>attach</c>; <see langword="null"/>, the default, takes the open state from <see cref="Open"/>.
    /// </value>
    public string? OpenSelector { get; init; }

    // TRN-DOM-05; ADR 04 Amendments 2026-10-28 (gap 13 of M4 track 5, option (b), settled by the orchestrator): written only
    // when set, so the record of a part that does not ask is unchanged.
    /// <summary>Gets a value indicating whether the element carries <c>transition: none</c> while its status is starting.</summary>
    /// <value>
    /// <see langword="true"/> for the parts whose popup or positioner drops its transition for the starting frame, under the
    /// consumer's style, so a consumer <c>transition</c> wins; the default is <see langword="false"/>.
    /// </value>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool DisableTransitionWhileStarting { get; init; }

    // TRN-ANI-23; ADR 04 Amendments 2026-10-29 (issue 147, settled by the orchestrator, option (B)): a popup part sends it
    // from the store notification that records the opt-out, ahead of the close's batch; written only when set.
    /// <summary>Gets a value indicating whether the current close keeps its ending phase until an unmount is requested.</summary>
    /// <value>
    /// <see langword="true"/> while the popup's store holds an opt-out of the automatic unmount: no exit watcher completes the
    /// close, which ends only when <see cref="UnmountRequests"/> increases; the default is <see langword="false"/>.
    /// </value>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RetainExit { get; init; }

    // ADR 04 Amendments 2026-12-03 (the pre-release audit's popup F3): written only when set, so the record of a part that
    // counts nothing is unchanged.
    /// <summary>Gets the number of times the part's open input has changed, as the part counts it when it builds the options.</summary>
    /// <value>
    /// The count <see cref="TransitionsTwin.OpenRevision"/> returns. The module stamps each completion with the last count it
    /// received plus the open changes it applied since, and the twin drops a completion whose count is not the part's current
    /// one. The default is 0.
    /// </value>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int OpenRevision { get; init; }
}
