using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Iodine.Headless.Blazor.Interop;

// ADR 04 §1 (transitions row), §2 (mirrored transitionStatus, the convergent hidden), §3 (one message per state
// change; the reveal decision point, fallback run, and its Server answer: Amendments 2026-10-21); ADR 01 relaxation table
// (TRN-ANI-03/09/10, RND-STA-01 for mirrored fields, TRN-STA-04/05/07/09 met on both modes). One twin per part.
/// <summary>
/// The C# half of the <c>transitions</c> module: the enter and exit transition of one animated part's element. The
/// module writes the element's <c>data-starting-style</c> and <c>data-ending-style</c>, reports the status the part's
/// state mirrors, and reports when an exit (or, if asked, an enter) has finished.
/// </summary>
/// <param name="jsRuntime">The runtime of the part's circuit or WebAssembly application.</param>
internal sealed class TransitionsTwin(IJSRuntime jsRuntime)
    : TwinBase<TransitionsTwin, TransitionsOptions>(jsRuntime, LibraryModule("transitions"), IodineJsonContext.Default.TransitionsOptions)
{
    /// <summary>Represents the name of the decision point the module asks about when <c>beforematch</c> reveals the element.</summary>
    public const string RevealPoint = "reveal";

    /// <summary>Occurs when the element's transition status or mounted flag changed, once per change.</summary>
    public event Action<TransitionStatusChange>? StatusChanged;

    /// <summary>Occurs when the animations of one side of the cycle have finished.</summary>
    /// <remarks>
    /// The argument is <see langword="false"/> for an exit: the element is no longer mounted, its status is unset, and
    /// the module has already hidden it if it is about to be removed or hidden. It is <see langword="true"/> for an
    /// enter, reported only when <see cref="TransitionsOptions.ReportOpenComplete"/> is set.
    /// </remarks>
    public event Action<bool>? TransitionCompleted;

    // ADR 04 Amendments 2026-12-03 (the pre-release audit's popup F3; TRN-ANI-18): Base UI aborts the completion wait per open
    // change and runs the callback with the commit, so a completion never answers an open state the part has left. On Server
    // a completion can reach C# after a reopen and a close it never saw, which the open state alone does not reveal.
    /// <summary>Gets or sets the part's count of the changes of its open input, against which each completion is judged.</summary>
    /// <value>
    /// A function that returns the count the part sends as <see cref="TransitionsOptions.OpenRevision"/>, read when a
    /// completion arrives: one whose revision differs is dropped, and the module is asked to report it again under the current
    /// count if nothing changed since. <see langword="null"/>, the default, judges no completion.
    /// </value>
    public Func<int>? OpenRevision { get; set; }

    /// <summary>Gets or sets the C# handler chain of the reveal decision point.</summary>
    /// <value>
    /// A function that receives the <c>beforematch</c> event, requests the open, and returns
    /// <see cref="DecisionPolicy.Run"/> to let the reveal proceed or <see cref="DecisionPolicy.Stop"/> when a consumer
    /// canceled the request; <see langword="null"/> always lets it proceed. It runs only on WebAssembly, synchronously
    /// inside the dispatch, and must not await.
    /// </value>
    public Func<EventSnapshot, DecisionPolicy>? RevealDecider { get; set; }

    /// <summary>Gets or sets the C# handler of a reveal that no C# handler could decide inside the dispatch.</summary>
    /// <value>
    /// A function that receives the <c>beforematch</c> event, requests the open it stands for, and returns whether the
    /// part is open once the request has run; <see langword="null"/> answers that it is not. The module has already
    /// shown the element; when the answer is <see langword="false"/> and no open has arrived, it puts the element back
    /// under <c>hidden="until-found"</c> on the next frame.
    /// </value>
    public Func<EventSnapshot, ValueTask<bool>>? RevealRequestHandler { get; set; }

    /// <summary>Receives a change of the element's transition status or mounted flag.</summary>
    /// <param name="payloadJson">The JSON of a <see cref="TransitionStatusChange"/>.</param>
    /// <exception cref="System.Text.Json.JsonException">The payload is not valid.</exception>
    [JSInvokable]
    public void OnStatusChange(string payloadJson)
    {
        TransitionStatusChange change = Deserialize(payloadJson, IodineJsonContext.Default.TransitionStatusChange);
        StatusChanged?.Invoke(change);
    }

    // TRN-ANI-03, TRN-ALG-04/05 (the completion notification); the revision: ADR 04 Amendments 2026-12-03
    /// <summary>Receives the completion of one side of the cycle.</summary>
    /// <param name="payloadJson">
    /// The JSON <c>{"open": bool, "revision": int}</c>: <c>open</c> is <see langword="false"/> when the exit finished, after
    /// which the element is not mounted and its status is unset, and <see langword="true"/> when the enter finished;
    /// <c>revision</c> is the part's count of open changes that the finished side belongs to, the last
    /// <see cref="TransitionsOptions.OpenRevision"/> the module received plus the open changes it applied since. It is read in
    /// place, with no record per report.
    /// </param>
    /// <remarks>
    /// A completion whose revision is not the part's current <see cref="OpenRevision"/> answers an open state the part has
    /// left: it is dropped, and each of the twin's handles is sent the current count (<c>resync</c>), which costs a message only
    /// then. The one exception is an enter completion exactly one change behind the count: the module finished the open
    /// before it applied the close that followed it, and the completion is raised with nothing sent.
    /// </remarks>
    /// <exception cref="System.Text.Json.JsonException">The payload is not valid.</exception>
    [JSInvokable]
    public void OnTransitionComplete(string payloadJson)
    {
        int revision = ReadCompletion(payloadJson, out bool open);

        // PR 502's CI (2026-12-04; ADR 04 Amendments 2026-12-03, the completion revision): on Server a close can reach C#
        // before the completion of the open it ends. Base UI completes the open in its commit when nothing animates, or once
        // its animations finish before the close commits, so the open's completion comes first. Only the open side: an exit
        // a reopen overtook would end a popup C# shows open. Every consumer but a popup ignores an enter completion.
        if (open && OpenRevision is { } live && revision == live() - 1)
        {
            TransitionCompleted?.Invoke(true);
            return;
        }

        if (!DropsCompletion(OpenRevision, revision))
        {
            TransitionCompleted?.Invoke(open);
        }
    }

    /// <summary>Receives a reveal that no C# handler saw inside the dispatch and answers whether the part is open after it.</summary>
    /// <param name="payloadJson">The JSON of a <see cref="RevealRequest"/>.</param>
    /// <returns>The answer of <see cref="RevealRequestHandler"/>, or <see langword="false"/> without one.</returns>
    /// <exception cref="System.Text.Json.JsonException">The payload is not valid.</exception>
    [JSInvokable]
    public async Task<bool> OnRevealRequest(string payloadJson)
    {
        RevealRequest request = Deserialize(payloadJson, IodineJsonContext.Default.RevealRequest);
        return RevealRequestHandler is { } handler && await handler(request.Event);
    }

    // Issue 147 ((B1) with issue 148, chosen by the user 2026-10-29, ADR 04 Amendments 2026-10-29): a popup part announces a
    // retained close at the PreventUnmountOnClose() call, through the module's export, addressed by the element, so it
    // reaches the element's handle even while that handle's attach is in flight.
    /// <summary>Announces whether the current close of a popup part's element keeps its ending phase until the unmount is requested.</summary>
    /// <param name="element">The element the part's handle is attached to.</param>
    /// <param name="retain"><see langword="true"/> for a retained close; <see langword="false"/> for the reset of a canceled one.</param>
    /// <returns>A task that completes when the module has the announcement.</returns>
    public ValueTask RetainExitAsync(ElementReference element, bool retain) => InvokeModuleVoidAsync("retainExit", element, retain, element.Id);

    /// <inheritdoc />
    /// <remarks>The module has one decision point, <see cref="RevealPoint"/>; any other point answers <see cref="DecisionPolicy.Run"/>.</remarks>
    protected override DecisionPolicy OnDecide(string point, EventSnapshot snapshot)
    {
        return point == RevealPoint && RevealDecider is { } decider ? decider(snapshot) : DecisionPolicy.Run;
    }
}
