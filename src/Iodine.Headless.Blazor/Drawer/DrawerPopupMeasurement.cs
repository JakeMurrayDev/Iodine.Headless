using Iodine.Headless.Blazor.Interop;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Iodine.Headless.Blazor;

// M6 track 8b slice 3 (issue 279), added 2026-11-21. The Popup's own `drawer` handle (role `popup`): the module measures the
// Popup and reports the height, which the Root records as its popup height (DRW-STA-10), and writes the Popup's
// `--drawer-height` (DOM-09) and nested `--drawer-swipe-progress` (DOM-14). Base UI's Popup measures itself whether or not a
// Viewport renders it, so the handle is the Popup's, not the Viewport's. The Popup also reports to its parent drawer: its
// Root's frontmost height while open, 0 once closed or gone (STA-11), and its presence, open or animating out (STA-12),
// after each render (Base UI's layout effects, DrawerPopup.tsx:271-294). Without a Viewport the handle also declares
// `--drawer-snap-point-offset` (DOM-11) from the root's snap settings, which the Viewport's handle declares otherwise (the
// audit of 2026-12-01, F9).
/// <summary>The Popup's drawer handle and its reports to the enclosing drawer.</summary>
internal sealed class DrawerPopupMeasurement : IAsyncDisposable
{
    private readonly DrawerTwin twin;
    private readonly IDialogRootContext root;
    private readonly DrawerRootContext drawer;
    private readonly IDisposable rootSubscription;
    private readonly IDisposable drawerSubscription;
    private readonly Func<Func<Task>, Task> invokeAsync;
    private readonly Func<Exception, Task> dispatchException;
    private readonly bool outsideViewport;
    private TwinHandle<DrawerOptions>? handle;
    private Task<TwinHandle<DrawerOptions>>? attaching;
    private DrawerOptions? sent;
    private ElementReference? element;
    private double reportedFrontmost;
    private bool reportedPresence;
    private bool disposed;

    /// <summary>Initializes a new instance of the <see cref="DrawerPopupMeasurement"/> class.</summary>
    /// <param name="jsRuntime">The runtime of the part's circuit or WebAssembly application.</param>
    /// <param name="root">The drawer's dialog store.</param>
    /// <param name="drawer">The drawer's own state.</param>
    /// <param name="invokeAsync">The part's dispatcher.</param>
    /// <param name="dispatchException">Routes an exception of a close-watcher request to the part.</param>
    /// <param name="outsideViewport">
    /// Whether no viewport renders the popup, so its handle declares the snap point offset from the root's snap settings.
    /// </param>
    public DrawerPopupMeasurement(
        IJSRuntime jsRuntime,
        IDialogRootContext root,
        DrawerRootContext drawer,
        Func<Func<Task>, Task> invokeAsync,
        Func<Exception, Task> dispatchException,
        bool outsideViewport)
    {
        this.root = root;
        this.drawer = drawer;
        this.invokeAsync = invokeAsync;
        this.dispatchException = dispatchException;
        this.outsideViewport = outsideViewport;
        twin = new DrawerTwin(jsRuntime);
        twin.PopupHeightChanged += height => _ = invokeAsync(() =>
        {
            drawer.ReportPopupHeight(height);
            return Task.CompletedTask;
        });
        // The audit of 2026-12-01 (F4): an exception of the consumer's callbacks reaches the part's error boundary.
        twin.CloseWatcherRequested += request => _ = invokeAsync(() => ObserveAsync(CloseFromWatcherAsync(request)));
        twin.CloseWatcherDecider = DecideCloseWatcher;
        rootSubscription = root.Subscribe(
            DialogFields.Open | DialogFields.Mounted | DialogFields.TransitionStatus | DialogFields.NestedOpenDrawerCount | DialogFields.NestedOpenDialogCount,
            SyncLater);
        // DRW-DOM-11: without a viewport the handle also needs the snap settings; inside one, the viewport's handle declares
        // the offset, and a snap point change sends nothing here (ADR 16).
        drawerSubscription = drawer.Subscribe(
            DrawerFields.HasNestedDrawer | DrawerFields.FrontmostHeight | (outsideViewport ? DrawerFields.Settings : DrawerFields.None),
            SyncLater);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        rootSubscription.Dispose();
        drawerSubscription.Dispose();
        if (reportedFrontmost != 0)
        {
            drawer.Parent?.ReportNestedFrontmostHeight(0);
        }

        if (reportedPresence)
        {
            drawer.Parent?.ReportNestedPresence(false);
        }

        await twin.DisposeAsync();
    }

    /// <summary>Attaches the handle to the rendered Popup, or sends what changed, and makes the reports to the parent.</summary>
    /// <param name="rendered">The Popup's element.</param>
    /// <returns>A task that completes when the handle has the options.</returns>
    public async Task SyncAsync(ElementReference rendered)
    {
        element = rendered;
        await SyncAsync();
    }

    private void SyncLater() => _ = invokeAsync(SyncAsync);

    private async Task SyncAsync()
    {
        if (disposed)
        {
            return;
        }

        ReportToParent();
        if (element is not { } target)
        {
            return;
        }

        bool ending = root.TransitionStatus == TransitionStatus.Ending;
        string direction = outsideViewport ? SwipeDirectionLiterals.ToLiteral(drawer.SwipeDirection) : "down";
        if (sent is { } last && last.Open == root.Open && last.Mounted == root.Mounted && last.HasNestedDrawer == drawer.HasNestedDrawer
            && last.Ending == ending && last.FrontmostHeight == drawer.FrontmostHeight && last.NestedOpenDrawerCount == root.NestedOpenDrawerCount
            && last.NestedOpenDialogCount == root.NestedOpenDialogCount
            && (!outsideViewport
                || (ReferenceEquals(last.SnapPoints, drawer.SnapPoints) && Nullable.Equals(last.ActiveSnapPoint, drawer.ActiveSnapPoint)
                    && string.Equals(last.SwipeDirection, direction, StringComparison.Ordinal))))
        {
            // ADR 16: an unchanged render sends nothing and allocates nothing here.
            return;
        }

        DrawerOptions options = new()
        {
            Role = DrawerTwin.PopupRole,
            Open = root.Open,
            Mounted = root.Mounted,
            HasNestedDrawer = drawer.HasNestedDrawer,
            Ending = ending,
            FrontmostHeight = drawer.FrontmostHeight,
            NestedOpenDrawerCount = root.NestedOpenDrawerCount,
            NestedOpenDialogCount = root.NestedOpenDialogCount,
            OutsideViewport = outsideViewport,
            SnapPoints = outsideViewport ? drawer.SnapPoints : null,
            ActiveSnapPoint = outsideViewport ? drawer.ActiveSnapPoint : null,
            SwipeDirection = direction,
        };
        sent = options;
        if (handle is null)
        {
            if (attaching is not null)
            {
                return;
            }

            attaching = twin.AttachAsync(target, options).AsTask();
            handle = await attaching;

            // A change made while the attach was in flight.
            if (!ReferenceEquals(sent, options))
            {
                await handle.UpdateAsync(sent);
            }

            return;
        }

        await handle.UpdateAsync(options);
    }

    // DRW-DIS-01 on Server (design point D1 (a), chosen by the user 2026-11-21): the module kept the watcher by preventing
    // the cancelable event, and the close runs a round trip later; the handle destroys the watcher once the drawer closes.
    // A request the browser did not let be prevented cannot be canceled (EVD-EVT-10; design point D2 (a), chosen by the user
    // 2026-11-21): the browser has destroyed the watcher, and the close always proceeds.
    private Task CloseFromWatcherAsync(DrawerCloseWatcherRequest request)
    {
        if (!root.Open)
        {
            return Task.CompletedTask;
        }

        OpenChangeEventDetails details = new(EventReason.CloseWatcher, request.Event);
        if (!request.Cancelable)
        {
            details.IgnoreCancel();
        }

        return root.RequestOpenAsync(false, details);
    }

    // DRW-DIS-01 on WebAssembly: the close-watcher point, inside the `cancel` event; a canceled close keeps the watcher.
    private DecisionPolicy DecideCloseWatcher(EventSnapshot snapshot)
    {
        if (!root.Open)
        {
            return DecisionPolicy.Run;
        }

        OpenChangeEventDetails details = new(EventReason.CloseWatcher, snapshot);
        Task request = root.RequestOpenAsync(false, details);
        if (!request.IsCompletedSuccessfully)
        {
            _ = invokeAsync(() => ObserveAsync(request));
        }

        return details.IsCanceled ? DecisionPolicy.Prevent : DecisionPolicy.Run;
    }

    private async Task ObserveAsync(Task request)
    {
        try
        {
            await request;
        }
        catch (Exception exception) when (!request.IsCanceled)
        {
            await dispatchException(exception);
        }
    }

    private void ReportToParent()
    {
        if (drawer.Parent is not { } parent)
        {
            return;
        }

        double frontmost = root.Open ? drawer.FrontmostHeight : 0;
        if (frontmost != reportedFrontmost)
        {
            reportedFrontmost = frontmost;
            parent.ReportNestedFrontmostHeight(frontmost);
        }

        bool present = root.Open || root.TransitionStatus == TransitionStatus.Ending;
        if (present != reportedPresence)
        {
            reportedPresence = present;
            parent.ReportNestedPresence(present);
        }
    }
}
