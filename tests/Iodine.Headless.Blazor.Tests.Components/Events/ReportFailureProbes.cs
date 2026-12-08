using Bunit;
using Iodine.Headless.Blazor.Interop;
using Microsoft.JSInterop;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// Shared pieces of the sweep's titles (2026-12-02, ADR 05 Amendments 2026-12-02): a consumer callback that fails after an
/// await, and the <c>transitions</c> module's completion report, so a title can show that a failure reached by a module's
/// report or an imperative call lands in the error boundary instead of a discarded task.
/// </summary>
internal static class ReportFailureProbes
{
    /// <summary>The <c>transitions</c> module's import path.</summary>
    public const string TransitionsPath = "./_content/Iodine.Headless.Blazor/js/transitions.js";

    /// <summary>Plans the <c>transitions</c> module so its attaches are recorded with their twins.</summary>
    /// <param name="interop">The context's JS interop.</param>
    /// <returns>The module, whose <c>attach</c> invocations carry the twins.</returns>
    public static BunitJSModuleInterop RecordTransitions(BunitJSInterop interop)
    {
        BunitJSModuleInterop transitions = interop.SetupModule(TransitionsPath);
        transitions.SetupModule("attach", _ => true);
        return transitions;
    }

    /// <summary>Gets the twin of the last <c>transitions</c> handle that reports its open completion: a popup's.</summary>
    /// <param name="transitions">The module <see cref="RecordTransitions"/> returned.</param>
    /// <returns>The twin.</returns>
    public static TransitionsTwin PopupTransitions(BunitJSModuleInterop transitions)
    {
        IReadOnlyList<JSRuntimeInvocation> attaches = transitions.Invocations["attach"];
        for (int i = attaches.Count - 1; i >= 0; i--)
        {
            if (attaches[i].Arguments[1] is string options && options.Contains("\"reportOpenComplete\":true", StringComparison.Ordinal))
            {
                return ((DotNetObjectReference<TransitionsTwin>)attaches[i].Arguments[2]!).Value;
            }
        }

        throw new InvalidOperationException("No transitions handle attached that reports its open completion.");
    }

    /// <summary>A consumer callback whose synchronous part succeeds and whose rest fails.</summary>
    /// <param name="message">The failure's message.</param>
    /// <returns>A task that fails after an await.</returns>
    public static async Task FailAfterAwait(string message)
    {
        await Task.Yield();
        throw new InvalidOperationException(message);
    }
}
