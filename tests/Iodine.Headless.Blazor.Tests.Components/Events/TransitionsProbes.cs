using Bunit;
using Iodine.Headless.Blazor.Interop;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// The twin of a <c>transitions</c> handle that a part attached, found among the attaches <see cref="ReportFailureProbes.RecordTransitions"/>
/// records, so a title can report what the module reports for that part (the pre-release audit's popup F3, ADR 04 Amendments
/// 2026-12-03).
/// </summary>
internal static class TransitionsProbes
{
    /// <summary>Gets the twin of the last handle whose options match.</summary>
    /// <param name="transitions">The recorded module.</param>
    /// <param name="options">The test over the options JSON the attach sent.</param>
    /// <returns>The twin.</returns>
    public static TransitionsTwin TwinWhere(BunitJSModuleInterop transitions, Func<string, bool> options) =>
        ((DotNetObjectReference<TransitionsTwin>)transitions.Invocations["attach"]
            .Last(attach => attach.Arguments[1] is string json && options(json))
            .Arguments[2]!).Value;

    /// <summary>Gets the twin of the last handle attached to an element.</summary>
    /// <param name="transitions">The recorded module.</param>
    /// <param name="element">The part's element.</param>
    /// <returns>The twin.</returns>
    public static TransitionsTwin TwinOf(BunitJSModuleInterop transitions, ElementReference element) =>
        ((DotNetObjectReference<TransitionsTwin>)transitions.Invocations["attach"]
            .Last(attach => attach.Arguments[0] is ElementReference attached && string.Equals(attached.Id, element.Id, StringComparison.Ordinal))
            .Arguments[2]!).Value;
}

/// <summary>
/// The <c>transitions</c> module's completion report as the module sends it when it is in step with C#: under the part's
/// current open revision (ADR 04 Amendments 2026-12-03).
/// </summary>
internal static class TransitionsReports
{
    /// <summary>Reports that one side of the cycle finished, under the part's current open revision.</summary>
    /// <param name="twin">The part's twin.</param>
    /// <param name="open"><see langword="true"/> for the enter; <see langword="false"/> for the exit.</param>
    public static void ReportCompletion(this TransitionsTwin twin, bool open)
    {
        int revision = twin.OpenRevision?.Invoke() ?? 0;
        twin.OnTransitionComplete(open ? $$"""{"open":true,"revision":{{revision}}}""" : $$"""{"open":false,"revision":{{revision}}}""");
    }

    /// <summary>Reports that the panel's exit finished, as the <c>collapsible</c> module does, under the root's current open revision.</summary>
    /// <param name="twin">The panel's twin.</param>
    /// <param name="open">Always <see langword="false"/> from the module, which reports only the exit.</param>
    public static void ReportCompletion(this CollapsibleTwin twin, bool open)
    {
        int revision = twin.OpenRevision?.Invoke() ?? 0;
        twin.OnTransitionComplete(open ? $$"""{"open":true,"revision":{{revision}}}""" : $$"""{"open":false,"revision":{{revision}}}""");
    }
}
