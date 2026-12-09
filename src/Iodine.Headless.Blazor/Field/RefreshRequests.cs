namespace Iodine.Headless.Blazor;

// DP6 (settled by the orchestrator 2026-10-22 under ADR 04 §3's one-way contract): a commit, or a change validation, reads
// the control's native state from a fresh `sync` report, asked for by an `update` with a new revision. Audit finding F11 of
// the field and form audit (2026-12-01): every behaviour kept one TaskCompletionSource for all the requests made before a
// report reached the newest revision, and its waiters resumed in no guaranteed order. On WebAssembly they resumed newest first
// (issue 309's recorded validations, "o one on" for typed "one"), so the validation of an earlier request ran last and the
// field showed the verdict of a value it no longer held (a NumberField autofill, then a keystroke). Each request now has a
// task of its own, answered by the first report whose revision reaches the request's (the revision rule of ADR 04
// Amendments 2026-11-18, decision 6), and the requests are answered in the order they were made.
//
// The tasks run their continuations inline, the one exception to the library's RunContinuationsAsynchronously: the report
// answers them on the renderer's dispatcher, so each waiter resumes and runs to its next await before the next request is
// answered. Queued asynchronously, the order would again be the runtime's (WebAssembly runs the work one thread queued last
// in, first out). A request costs the one task the shared source cost while requests did not overlap.
/// <summary>The refreshes a control owes its waiters, each answered in request order by the report that reaches its revision.</summary>
internal sealed class RefreshRequests
{
    private Queue<(int Revision, TaskCompletionSource Source, bool Shared)>? pending;

    /// <summary>Adds a request of the control's own, answered by the first report whose revision reaches <paramref name="revision"/>.</summary>
    /// <param name="revision">The revision of the update that asks for the report.</param>
    /// <returns>A task that completes when the request is answered, after every request made before it.</returns>
    public Task Add(int revision) => Enqueue(revision, shared: false);

    /// <summary>
    /// Adds a request someone outside the control waits on (a form's submission, <c>FieldRoot.ValidateAsync</c>, a group's
    /// commit), answered as <see cref="Add"/>'s.
    /// </summary>
    /// <param name="revision">The revision of the update that asks for the report.</param>
    /// <returns>A task that completes when the request is answered, after every request made before it.</returns>
    public Task AddShared(int revision) => Enqueue(revision, shared: true);

    /// <summary>Answers, in request order, every request a report of <paramref name="revision"/> reaches.</summary>
    /// <param name="revision">The revision the report carries.</param>
    /// <remarks>A waiter that resumes here may add a request; the report does not answer it unless it reaches it.</remarks>
    public void Answer(int revision)
    {
        while (pending is not null && pending.TryPeek(out (int Revision, TaskCompletionSource Source, bool Shared) head) && head.Revision <= revision)
        {
            pending.Dequeue();
            head.Source.TrySetResult();
        }
    }

    // The review of the field and form audit, item 2: a request whose element can no longer answer (the part is disposed, or
    // its handle released) ends with the state C# holds, so the commit or the form's submission waiting on it goes on. The
    // waiters resume after the work that released the element, as they did before F11: a disposal can run inside a render
    // batch, where a form's validation must not run.
    /// <summary>Answers every request made so far, in request order and without a report, once the current work has run.</summary>
    public void AnswerAll()
    {
        if (pending is not { Count: > 0 } requests)
        {
            return;
        }

        pending = null;
        _ = AnswerLaterAsync(requests);
    }

    // The integrator's L2 failure of 2026-12-03: a disposal posted the answer of every request, the control's own included, to
    // the dispatcher, and that work held the dispatcher when the next event came (under load, after a test's assertion). The
    // control's own waiters stop at a disposed control, so they are answered in the disposal: nothing of the control runs
    // after it. Only a waiter outside it resumes after the disposal's work, as AnswerAll's, on the dispatcher that disposed
    // it (the disposal runs on the renderer's dispatcher, whose synchronization context the yield posts to; WebAssembly has
    // the one thread).
    /// <summary>
    /// Answers every request made so far for a disposed control: its own now, in request order; those someone outside it
    /// waits on once the current work has run, in request order.
    /// </summary>
    public void Release()
    {
        if (pending is not { Count: > 0 } requests)
        {
            return;
        }

        pending = null;
        Queue<(int Revision, TaskCompletionSource Source, bool Shared)>? shared = null;
        while (requests.TryDequeue(out (int Revision, TaskCompletionSource Source, bool Shared) head))
        {
            if (head.Shared)
            {
                (shared ??= new()).Enqueue(head);
            }
            else
            {
                head.Source.TrySetResult();
            }
        }

        if (shared is not null)
        {
            _ = AnswerLaterAsync(shared);
        }
    }

    private Task Enqueue(int revision, bool shared)
    {
        // Inline continuations (see the type's comment): no TaskCreationOptions.RunContinuationsAsynchronously.
        TaskCompletionSource source = new();
        (pending ??= new()).Enqueue((revision, source, shared));
        return source.Task;
    }

    private static async Task AnswerLaterAsync(Queue<(int Revision, TaskCompletionSource Source, bool Shared)> requests)
    {
        await Task.Yield();
        while (requests.TryDequeue(out (int Revision, TaskCompletionSource Source, bool Shared) head))
        {
            head.Source.TrySetResult();
        }
    }
}
