using Microsoft.AspNetCore.Components;

namespace Iodine.Headless.Tests.Events;

/// <summary>
/// The scope that collects the rests of consumer callbacks belongs to the dispatcher that opened it (the review of the
/// infrastructure audit's fixes, 2026-12-01, item 1). A renderer's dispatcher runs work inline on the calling thread when it
/// is idle, so a handler of circuit A that pokes circuit B's dispatcher (a singleton notifier) runs B's work on A's thread,
/// inside A's scope; B's request must not hand its rest to A, or B's failure would end A's circuit.
/// </summary>
public sealed class ConsumerTasksScopeTests
{
    [Fact(DisplayName = "port: work another dispatcher runs inline inside a scope is outside that scope")]
    [Trait("Requirement", "EVD-ALG-03")]
    public async Task Work_another_dispatcher_runs_inline_inside_a_scope_is_outside_that_scope()
    {
        Dispatcher circuitA = Dispatcher.CreateDefault();
        Dispatcher circuitB = Dispatcher.CreateDefault();
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int threadA = -1;
        int threadB = -1;
        bool? inScopeInB = null;
        Task? restsOfA = null;

        await circuitA.InvokeAsync(() =>
        {
            threadA = Environment.CurrentManagedThreadId;
            ConsumerTasks.ScopeMark mark = ConsumerTasks.Open();
            _ = circuitB.InvokeAsync(() =>
            {
                threadB = Environment.CurrentManagedThreadId;
                inScopeInB = ConsumerTasks.InScope;
                ConsumerTasks.Defer(pending.Task);
            });
            restsOfA = ConsumerTasks.Close(mark);
        });

        // The probe's condition: B's work ran inline, on A's thread.
        Assert.Equal(threadA, threadB);
        Assert.False(inScopeInB);
        Assert.Null(restsOfA);
        pending.SetResult();
    }

    [Fact(DisplayName = "port: a scope opened by the dispatcher that runs inline is its own, and the outer scope resumes after it")]
    [Trait("Requirement", "EVD-ALG-03")]
    public async Task A_scope_opened_by_the_dispatcher_that_runs_inline_is_its_own()
    {
        Dispatcher circuitA = Dispatcher.CreateDefault();
        Dispatcher circuitB = Dispatcher.CreateDefault();
        TaskCompletionSource restOfA = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource restOfB = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task? collectedByA = null;
        Task? collectedByB = null;

        await circuitA.InvokeAsync(() =>
        {
            ConsumerTasks.ScopeMark mark = ConsumerTasks.Open();
            _ = circuitB.InvokeAsync(() =>
            {
                ConsumerTasks.ScopeMark inner = ConsumerTasks.Open();
                ConsumerTasks.Defer(restOfB.Task);
                collectedByB = ConsumerTasks.Close(inner);
            });
            Assert.True(ConsumerTasks.InScope);
            ConsumerTasks.Defer(restOfA.Task);
            collectedByA = ConsumerTasks.Close(mark);
        });

        Assert.Same(restOfB.Task, collectedByB);
        Assert.Same(restOfA.Task, collectedByA);
        restOfA.SetResult();
        restOfB.SetResult();
    }
}
