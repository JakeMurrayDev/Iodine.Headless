namespace Iodine.Headless.Blazor;

// TST-API-03 (ToastProvider.tsx:34-57), TST-EVT-06, TST-EDGE-05; ADR 05 Amendments 2026-11-18 item 3 (chosen by the user
// 2026-11-18) and 2026-12-01 (audit F9): one Provider's subscription to one manager. `invoke` is the Provider's InvokeAsync,
// which runs the work at once when called on the renderer's context, so a call made there reaches the store
// synchronously and an exception it throws reaches the caller, and otherwise posts it there; the fault of a posted add,
// update or close, which no caller can observe, goes to `fault` (the Provider's DispatchExceptionAsync). A promise handled
// on the context returns the store's handled task, and a posted one a task that waits for it, which carries the fault.
// The manager's Changed event is raised after each change of this store's list.
internal sealed class ToastProviderLink<TData> : IToastManagerListener<TData>, IDisposable
{
    private readonly ToastStore<TData> store;
    private readonly Func<Action, Task> invoke;
    private readonly Func<Exception, Task>? fault;
    private readonly IDisposable subscription;
    private readonly IDisposable observation;

    public ToastProviderLink(ToastManager<TData> manager, ToastStore<TData> store, Func<Action, Task> invoke, Func<Exception, Task>? fault = null)
    {
        this.store = store;
        this.invoke = invoke;
        this.fault = fault;
        observation = store.Observe(ToastSelectors<TData>.Toasts, (current, previous, _) =>
        {
            if (!ReferenceEquals(current, previous))
            {
                manager.RaiseChanged();
            }
        });
        subscription = manager.Subscribe(this);
    }

    /// <inheritdoc />
    public IReadOnlyList<ToastObject<TData>> Toasts => store.State.Toasts;

    /// <inheritdoc />
    public void Dispose()
    {
        subscription.Dispose();
        observation.Dispose();
    }

    /// <inheritdoc />
    public void Add(ToastObject<TData> toast) => Observe(invoke(() => store.AddToast(toast)));

    /// <inheritdoc />
    public void Update(string id, Func<ToastObject<TData>, ToastObject<TData>> update) => Observe(invoke(() => store.UpdateToast(id, update)));

    /// <inheritdoc />
    public void Close(string? id) => Observe(invoke(() => store.CloseToast(id)));

    /// <inheritdoc />
    public Task<TValue> Promise<TValue>(Task<TValue> task, ToastPromiseOptions<TValue, TData> options)
    {
        Task<TValue>? handled = null;
        Task invoked = invoke(() => handled = store.PromiseToast(task, options));
        return handled ?? Posted(invoked, () => handled!);
    }

    /// <inheritdoc />
    public Task Promise(Task task, ToastPromiseOptions<NoPayload, TData> options)
    {
        Task? handled = null;
        Task invoked = invoke(() => handled = store.PromiseToast(task, options));
        return handled ?? Posted(invoked, () => handled!);
    }

    // Audit F9: routes a posted task's fault, which nothing else observes, to the renderer's exception dispatch, from the
    // thread pool (as NavigationMenuRoot.Unmount does), so the error boundary's render is not run inside the renderer's
    // completion of the faulted work item; DispatchExceptionAsync marshals itself to the renderer.
    internal static void ObserveFault(Task task, Func<Exception, Task> fault) =>
        task.ContinueWith(
            static (faulted, state) => ((Func<Exception, Task>)state!)(faulted.Exception!.GetBaseException()),
            fault,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);

    // A posted call's fault; the steady state, a call on the context, allocates nothing.
    private void Observe(Task invoked)
    {
        if (!invoked.IsCompletedSuccessfully && fault is not null)
        {
            ObserveFault(invoked, fault);
        }
    }

    private static async Task<TValue> Posted<TValue>(Task invoked, Func<Task<TValue>> handled)
    {
        await invoked.ConfigureAwait(false);
        return await handled().ConfigureAwait(false);
    }

    private static async Task Posted(Task invoked, Func<Task> handled)
    {
        await invoked.ConfigureAwait(false);
        await handled().ConfigureAwait(false);
    }
}
