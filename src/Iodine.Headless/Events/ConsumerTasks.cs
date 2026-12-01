using System.Runtime.ExceptionServices;

namespace Iodine.Headless;

// ADR 04 §3 applied to consumer change callbacks (orchestrator decision under the owner's delegation, 2026-12-01; ADR 05
// Amendments 2026-12-01): Base UI's onValueChange and onOpenChange are synchronous, so the library reads cancel() after
// the synchronous part of the consumer's callback, commits at once, and only observes the rest.
/// <summary>
/// Collects the asynchronous rests of consumer callbacks the library does not wait for, so their failures still reach the
/// renderer through the dispatch that started them.
/// </summary>
/// <remarks>
/// <para>
/// A scope is opened with <see cref="Open"/> and closed with <see cref="Close"/> around a synchronous call, on one thread:
/// a part's event dispatch (<c>PartBase</c>), a popup store's open change started outside one, or <see cref="Run{TArg}"/>.
/// <see cref="Defer"/> hands a pending task to the innermost open scope; <see cref="Close"/> returns the tasks handed to
/// that scope as one task, which the opener awaits after its own work, so a failure surfaces in its dispatch.
/// </para>
/// <para>
/// A task deferred while no scope is open is observed on its own: its failure is posted to the synchronization context
/// that was current at the call (on Server the circuit's, whose unhandled-exception path ends the circuit as an
/// unhandled event failure does), and with none it is left to <see cref="TaskScheduler.UnobservedTaskException"/>. An
/// entry point that starts requests outside a part's dispatch, such as a module's report, routes them through
/// <see cref="Run{TArg}"/> so the failure reaches the part instead.
/// </para>
/// <para>The scopes cost nothing until a task is deferred: the list is allocated once per thread, at the first deferral.</para>
/// </remarks>
internal static class ConsumerTasks
{
    [ThreadStatic]
    private static List<Task>? s_deferred;

    [ThreadStatic]
    private static int s_depth;

    /// <summary>Gets a value indicating whether a scope is open on this thread.</summary>
    /// <value><see langword="true"/> while a scope is open; otherwise, <see langword="false"/>.</value>
    public static bool InScope => s_depth > 0;

    /// <summary>Opens a scope.</summary>
    /// <returns>The mark to pass to <see cref="Close"/>.</returns>
    public static int Open()
    {
        s_depth++;
        return s_deferred?.Count ?? 0;
    }

    /// <summary>Closes the scope <see cref="Open"/> returned <paramref name="mark"/> for.</summary>
    /// <param name="mark">The mark <see cref="Open"/> returned.</param>
    /// <returns>
    /// <see langword="null"/> when no task was deferred in the scope; otherwise, a task that completes when every deferred
    /// task has, surfacing the first failure in the order they were deferred.
    /// </returns>
    public static Task? Close(int mark)
    {
        s_depth--;
        List<Task>? deferred = s_deferred;
        if (deferred is null || deferred.Count == mark)
        {
            return null;
        }

        int count = deferred.Count - mark;
        Task joined = count == 1 ? deferred[mark] : JoinAsync(deferred.GetRange(mark, count));
        deferred.RemoveRange(mark, count);
        return joined;
    }

    /// <summary>Hands the rest of a consumer callback to the innermost open scope.</summary>
    /// <param name="rest">The task the consumer's callback returned, still running.</param>
    /// <remarks>A task that completed successfully is dropped; with no scope open, the task is observed on its own.</remarks>
    public static void Defer(Task rest)
    {
        if (rest.IsCompletedSuccessfully)
        {
            return;
        }

        if (s_depth > 0)
        {
            (s_deferred ??= []).Add(rest);
            return;
        }

        _ = ObserveUnscopedAsync(rest, SynchronizationContext.Current);
    }

    /// <summary>Runs <paramref name="start"/> inside a scope.</summary>
    /// <typeparam name="TArg">The type of the argument.</typeparam>
    /// <param name="start">The call that may run consumer callbacks, such as a popup store's open change for a request.</param>
    /// <param name="arg">The argument passed to <paramref name="start"/>.</param>
    /// <returns>
    /// A task that completes when the task <paramref name="start"/> returned and every rest deferred during the call have
    /// completed, surfacing the first failure; the caller observes it as it observed the task before.
    /// </returns>
    public static Task Run<TArg>(Func<TArg, Task> start, TArg arg)
    {
        int mark = Open();
        Task task;
        Task? rests;
        try
        {
            task = start(arg);
        }
        catch (Exception exception)
        {
            task = Task.FromException(exception);
        }
        finally
        {
            rests = Close(mark);
        }

        return rests is null ? task : JoinAsync(new[] { task, rests });
    }

    /// <summary>Observes a task the caller does not await, dispatching its failure to the part.</summary>
    /// <param name="task">The task to observe.</param>
    /// <param name="dispatchException">The part's <c>DispatchExceptionAsync</c>, which routes a failure to its error boundary or the renderer.</param>
    /// <remarks>
    /// The shared form of the <c>Observe</c> helpers parts and behaviors write for a call they start and do not await: a task
    /// that already failed is dispatched at once, a running one when it fails; a canceled task is ignored.
    /// </remarks>
    public static void Observe(Task task, Func<Exception, Task> dispatchException)
    {
        if (task.IsCompletedSuccessfully || task.IsCanceled)
        {
            return;
        }

        if (task.IsFaulted)
        {
            _ = dispatchException(task.Exception!.GetBaseException());
            return;
        }

        _ = ObserveAsync(task, dispatchException);
    }

    private static async Task ObserveAsync(Task task, Func<Exception, Task> dispatchException)
    {
        try
        {
            await task;
        }
        catch (Exception exception) when (!task.IsCanceled)
        {
            await dispatchException(exception);
        }
    }

    private static async Task ObserveUnscopedAsync(Task rest, SynchronizationContext? context)
    {
        try
        {
            await rest;
        }
        catch (Exception exception) when (!rest.IsCanceled && context is not null)
        {
            ExceptionDispatchInfo failure = ExceptionDispatchInfo.Capture(exception);
            context.Post(static state => ((ExceptionDispatchInfo)state!).Throw(), failure);
        }
    }

    private static async Task JoinAsync(IReadOnlyList<Task> tasks)
    {
        ExceptionDispatchInfo? failure = null;
        for (int index = 0; index < tasks.Count; index++)
        {
            try
            {
                await tasks[index];
            }
            catch (Exception exception)
            {
                failure ??= ExceptionDispatchInfo.Capture(exception);
            }
        }

        failure?.Throw();
    }
}
