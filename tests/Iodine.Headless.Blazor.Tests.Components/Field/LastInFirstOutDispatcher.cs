namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// The dispatcher of a title that models WebAssembly's ordering of continuations: work posted to it waits until
/// <see cref="RunPending"/>, which runs it last in, first out. On WebAssembly the continuations one completed refresh task
/// queued ran so (issue 309's recorded validations, "o one on" for typed "one"), where bUnit's dispatcher runs them in order.
/// A title runs its whole scenario on the test thread inside <see cref="Run"/>, so every continuation the parts capture
/// posts here.
/// </summary>
internal sealed class LastInFirstOutDispatcher : SynchronizationContext
{
    private readonly Stack<(SendOrPostCallback Callback, object? State)> pending = new();

    /// <summary>Gets the number of work items waiting.</summary>
    public int Pending => pending.Count;

    /// <inheritdoc />
    public override void Post(SendOrPostCallback d, object? state) => pending.Push((d, state));

    /// <inheritdoc />
    public override void Send(SendOrPostCallback d, object? state) => d(state);

    /// <summary>Runs an action with this dispatcher as the thread's synchronization context, then restores the previous one.</summary>
    /// <param name="action">The scenario.</param>
    public void Run(Action action)
    {
        SynchronizationContext? previous = Current;
        SetSynchronizationContext(this);
        try
        {
            action();
        }
        finally
        {
            SetSynchronizationContext(previous);
        }
    }

    /// <summary>Runs the waiting work, the newest first, until none is left.</summary>
    public void RunPending()
    {
        while (pending.TryPop(out (SendOrPostCallback Callback, object? State) item))
        {
            item.Callback(item.State);
        }
    }
}
