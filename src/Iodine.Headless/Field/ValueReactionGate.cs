namespace Iodine.Headless;

// ADR 05 Amendments 2026-12-03 (the follow-up of the field and form audit's F11): Base UI validates a value's change in the
// commit that stores it (useValueChanged, post-commit, pre-paint), so a blur that follows commits after it. The port reacts to
// a value after the render that shows it (ADR 01, the "post-commit, pre-paint — C# state work" row), which on Server runs a
// round trip after the event, once the browser acknowledges the render; a blur inside that round trip committed first, and
// the late change's revalidate pass cleared the commit's error. A commit that finds the value reaction still to run for the
// value C# holds waits here until it has run, so its own refresh request follows the change's (RefreshRequests answers
// them in that order). A commit with no reaction pending does not wait, and nothing is allocated unless one waits.
/// <summary>Lets a commit wait until a control's value reaction has run for the value the control holds.</summary>
internal sealed class ValueReactionGate
{
    private TaskCompletionSource? waiting;

    /// <summary>Returns a task that completes the next time the value reaction runs, or the control is disposed.</summary>
    /// <returns>The task; a caller asks only while a reaction is pending.</returns>
    public Task NextRunAsync() => (waiting ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;

    /// <summary>Records that the value reaction ran (or will not run, the control being disabled or disposed); a waiting commit goes on.</summary>
    public void Ran()
    {
        if (waiting is { } source)
        {
            waiting = null;
            source.TrySetResult();
        }
    }
}
