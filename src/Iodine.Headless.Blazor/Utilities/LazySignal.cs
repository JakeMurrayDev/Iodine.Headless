namespace Iodine.Headless.Blazor.Utilities;

/// <summary>
/// A lightweight completion signal that allocates a <see cref="TaskCompletionSource"/> only when awaited before completion.
/// </summary>
internal struct LazySignal
{
    private TaskCompletionSource? source;
    private bool completed;

    /// <summary>Gets a value indicating whether <see cref="Complete"/> has been called.</summary>
    public readonly bool IsCompleted => completed;

    /// <summary>Gets a task that completes when <see cref="Complete"/> is called.</summary>
    public Task Task
    {
        get
        {
            if (completed)
            {
                return Task.CompletedTask;
            }

            return (source ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
        }
    }

    /// <summary>Marks the signal as completed and releases any waiters.</summary>
    public void Complete()
    {
        completed = true;
        source?.TrySetResult();
    }

    /// <summary>Resets the signal to an uncompleted state.</summary>
    public void Reset()
    {
        completed = false;
        source = null;
    }
}
