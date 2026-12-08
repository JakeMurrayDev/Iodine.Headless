using Iodine.Headless.Blazor.Interop;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Iodine.Headless.Blazor;

// UTL §4.8 through ScrollLockTwin (ADR 04 Amendments 2026-10-27, the scroll-lock bullet): Dialog's useScrollLock(open &&
// modal === true, popupElement) and, through PSH's anchored decision, Popover's. The anchored decision (PSH-PTR-07,
// PSH-ALG-17) is track 5's; this behavior takes the decided Enabled and the reference element (tracks 5 and 8).
/// <summary>Holds a popup's page scroll lock while enabled, on the document of its reference element.</summary>
internal sealed class PopupScrollLockBehavior : IAsyncDisposable
{
    private readonly ScrollLockTwin twin;
    private TwinHandle<ScrollLockOptions>? handle;
    private Task? attaching;
    private bool sentEnabled;
    private bool desiredEnabled;
    private bool disposed;

    /// <summary>Initializes a new instance of the <see cref="PopupScrollLockBehavior"/> class.</summary>
    /// <param name="jsRuntime">The runtime of the part's circuit or WebAssembly application.</param>
    public PopupScrollLockBehavior(IJSRuntime jsRuntime)
    {
        twin = new ScrollLockTwin(jsRuntime);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        // The twin disposes its live handles. Disposing it first, rather than awaiting a handle whose attach is still in
        // flight, marks it disposed with the part, so an attach the close overtook drops its missing element (issue 134's
        // class; a render during the pending attach receives that pending handle).
        disposed = true;
        handle = null;
        await twin.DisposeAsync();
    }

    /// <summary>Attaches to the reference element once the lock is enabled, and sends a change of <paramref name="enabled"/>.</summary>
    /// <param name="referenceElement">The element whose document is locked, or <see langword="null"/> before it renders.</param>
    /// <param name="enabled">Whether the popup locks page scroll now.</param>
    /// <param name="attachWhileDisabled">
    /// Whether to attach while the lock is off, so the next enable is an update rather than an attach: a kept-mounted popup's
    /// first open then locks in its opening batch, as its later opens do.
    /// </param>
    /// <returns>
    /// A task that completes when the module has the new state; a disable applied while the attach is in flight completes at
    /// once, and the attach's answer sends it.
    /// </returns>
    /// <remarks>Call it from the owning part's <c>OnAfterRenderAsync</c>.</remarks>
    public async Task ApplyAsync(ElementReference? referenceElement, bool enabled, bool attachWhileDisabled = false)
    {
        desiredEnabled = enabled;
        if (handle is not null)
        {
            await SendDesiredAsync();
            return;
        }

        // DLG-DOM-27 (audit 2026-12-01, dialog F5): a render while the attach is in flight (a close a round trip after the
        // open, on Server) leaves its state for the attach's answer, which sends it (issue 213's pattern).
        if (attaching is not null)
        {
            if (enabled)
            {
                await attaching;
            }

            return;
        }

        if ((!enabled && !attachWhileDisabled) || referenceElement is not { } element)
        {
            return;
        }

        attaching = AttachAsync(element, enabled);
        await attaching;
    }

    /// <summary>Sends a change of <paramref name="enabled"/> from the owning part's commit path, when the lock is attached.</summary>
    /// <param name="enabled">Whether the popup locks page scroll now.</param>
    /// <remarks>An unattached lock keeps the state for its attach, which the part's next <see cref="ApplyAsync"/> starts.</remarks>
    public void Commit(bool enabled)
    {
        desiredEnabled = enabled;
        if (handle is not null && sentEnabled != enabled)
        {
            _ = SendDesiredAsync();
        }
    }

    private async Task AttachAsync(ElementReference element, bool enabled)
    {
        TwinHandle<ScrollLockOptions> attached;
        try
        {
            attached = await twin.AttachAsync(element, new ScrollLockOptions { Enabled = enabled });
        }
        catch
        {
            // A failed attach is tried again by the next render that attaches, as before.
            attaching = null;
            throw;
        }

        if (disposed)
        {
            return;
        }

        handle = attached;
        sentEnabled = enabled;
        await SendDesiredAsync();
    }

    private async Task SendDesiredAsync()
    {
        if (handle is { } current && sentEnabled != desiredEnabled)
        {
            sentEnabled = desiredEnabled;
            await current.UpdateAsync(new ScrollLockOptions { Enabled = desiredEnabled });
        }
    }
}
