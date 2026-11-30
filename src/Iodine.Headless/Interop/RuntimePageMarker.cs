using System.Runtime.CompilerServices;
using Microsoft.JSInterop;

namespace Iodine.Headless.Interop;

// Issue 90 (design point 10-90a (a), refined as (a2), chosen by the user 2026-11-30, with a development warning): a page
// whose Server and WebAssembly islands both draw `base-ui-<n>` collides in its ids and in the page-wide maps the modules key
// by token. Only the page sees both runtimes, so each runtime reports itself and its PartIdScope prefix to the `twin`
// module's `markRuntime`, which every module shares (re-exported by the `dom` entry, since `twin` is a shared chunk
// rather than an entry), and the module warns once when two runtimes share a prefix. A runtime reports at its
// first module import and again when a scope sets its prefix later; only while development warnings are on, and only from
// a Blazor runtime (a circuit, or the browser's WebAssembly), so a test runtime never sees the call. The mode test stays in
// Interop/.
/// <summary>Reports each runtime and its <see cref="PartIdScope"/> prefix to the page, for the two-runtime development warning.</summary>
internal static class RuntimePageMarker
{
    private const string ServerRuntimeType = "Microsoft.AspNetCore.Components.Server.Circuits.RemoteJSRuntime";
    private const string Server = "server";
    private const string WebAssembly = "webassembly";

    private static readonly ConditionalWeakTable<IJSRuntime, Mark> s_marks = new();

    /// <summary>Reports the runtime once, at its first module import, with the prefix its scope set so far.</summary>
    /// <param name="jsRuntime">The runtime of the circuit or the WebAssembly application.</param>
    public static void MarkOnce(IJSRuntime jsRuntime)
    {
        if (!DevelopmentWarnings.IsEnabled || KindOf(jsRuntime) is not { } kind)
        {
            return;
        }

        Mark mark = s_marks.GetValue(jsRuntime, static _ => new Mark());
        if (mark.Sent)
        {
            return;
        }

        mark.Sent = true;
        _ = SendAsync(jsRuntime, kind, mark.Scope);
    }

    /// <summary>Records the prefix a <see cref="PartIdScope"/> set for the runtime, and reports it when the runtime was already reported.</summary>
    /// <param name="jsRuntime">The runtime of the circuit or the WebAssembly application.</param>
    /// <param name="scope">The prefix.</param>
    public static void SetScope(IJSRuntime jsRuntime, string scope)
    {
        if (!DevelopmentWarnings.IsEnabled || KindOf(jsRuntime) is not { } kind)
        {
            return;
        }

        Mark mark = s_marks.GetValue(jsRuntime, static _ => new Mark());
        mark.Scope = scope;
        if (mark.Sent)
        {
            _ = SendAsync(jsRuntime, kind, scope);
        }
    }

    private static string? KindOf(IJSRuntime jsRuntime)
    {
        if (OperatingSystem.IsBrowser())
        {
            return WebAssembly;
        }

        return string.Equals(jsRuntime.GetType().FullName, ServerRuntimeType, StringComparison.Ordinal) ? Server : null;
    }

    private static async Task SendAsync(IJSRuntime jsRuntime, string kind, string? scope)
    {
        try
        {
            IJSObjectReference twin = await jsRuntime.InvokeAsync<IJSObjectReference>("import", "./_content/Iodine.Headless/js/dom.js").ConfigureAwait(false);
            await twin.InvokeVoidAsync("markRuntime", kind, scope).ConfigureAwait(false);
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone; nothing to report.
        }
        catch (JSException)
        {
            // A development aid only: a page that cannot load the module gets no warning.
        }
    }

    // One runtime's report: whether it was sent, and the prefix its scope set.
    private sealed class Mark
    {
        public bool Sent { get; set; }

        public string? Scope { get; set; }
    }
}
