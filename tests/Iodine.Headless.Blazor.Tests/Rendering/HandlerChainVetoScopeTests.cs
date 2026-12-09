using Iodine.Headless.Blazor.Rendering;
using Microsoft.AspNetCore.Components;

namespace Iodine.Headless.Blazor.Tests.Rendering;

/// <summary>
/// The scope of a veto on the shared <see cref="EventArgs.Empty"/> instance (RND-EVT-04's note: the flag is visible to later
/// handlers of the same dispatch but not to a different dispatch; the infrastructure audit's F7, 2026-12-01). Blazor
/// delivers that one instance for every handler typed <see cref="EventArgs"/> on an argument-less event (<c>onsubmit</c>,
/// <c>onscroll</c>, <c>ontoggle</c>), while Base UI's flag lives on the per-dispatch event object
/// (<c>merge-props/mergeProps.ts:224-229</c>).
/// </summary>
public sealed class HandlerChainVetoScopeTests
{
    [Fact(DisplayName = "port: a veto on EventArgs.Empty does not reach a chain dispatched from inside the vetoing handler")]
    [Trait("Requirement", "RND-EVT-04")]
    public async Task A_veto_on_EventArgs_Empty_does_not_reach_a_chain_dispatched_from_inside_the_vetoing_handler()
    {
        List<string> log = [];
        AttributeValue innerFirst = Handler(_ => log.Add("inner first"));
        AttributeValue innerSecond = Handler(_ => log.Add("inner second"));
        AttributeValue outerFirst = Handler(e =>
        {
            e.PreventPartHandler();
            log.Add("outer first");
            _ = HandlerChain.InvokeAsync(EventArgs.Empty, innerFirst, innerSecond);
        });
        AttributeValue outerSecond = Handler(_ => log.Add("outer second"));

        await HandlerChain.InvokeAsync(EventArgs.Empty, outerFirst, outerSecond);

        // The inner dispatch is another dispatch: the outer veto does not skip its second handler, and the inner chain
        // does not clear the outer veto either.
        Assert.Equal(["outer first", "inner first", "inner second"], log);
    }

    [Fact(DisplayName = "port: a veto called on EventArgs.Empty after a handler's first await does not reach a later dispatch")]
    [Trait("Requirement", "RND-EVT-04")]
    public async Task A_veto_called_on_EventArgs_Empty_after_a_handlers_first_await_does_not_reach_a_later_dispatch()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        AttributeValue late = new(new EventCallback(null, new Func<EventArgs, Task>(async e =>
        {
            await pending.Task;
            e.PreventPartHandler();
        })));
        List<string> log = [];

        Task first = HandlerChain.InvokeAsync(EventArgs.Empty, late, Handler(_ => log.Add("first dispatch, second handler")));
        pending.SetResult();
        await first;
        await HandlerChain.InvokeAsync(EventArgs.Empty, Handler(_ => log.Add("later dispatch, first handler")), Handler(_ => log.Add("later dispatch, second handler")));

        Assert.Equal(["first dispatch, second handler", "later dispatch, first handler", "later dispatch, second handler"], log);
        Assert.False(EventArgs.Empty.PartHandlerPrevented());
    }

    [Fact(DisplayName = "port: a part chain on EventArgs.Empty vetoed while another is pending leaves the pending chain's part handler to run")]
    [Trait("Requirement", "RND-EVT-04")]
    public async Task A_part_chain_on_EventArgs_Empty_vetoed_while_another_is_pending_leaves_the_pending_chains_part_handler_to_run()
    {
        TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        List<string> log = [];
        AttributeValue waiting = new(new EventCallback(null, new Func<EventArgs, Task>(async _ =>
        {
            log.Add("A consumer");
            await pending.Task;
        })));

        Task chainA = HandlerChain.InvokeAsync(EventArgs.Empty, default, waiting, _ =>
        {
            log.Add("A part");
            return Task.CompletedTask;
        });
        await HandlerChain.InvokeAsync(EventArgs.Empty, default, Handler(e => e.PreventPartHandler()), _ =>
        {
            log.Add("B part");
            return Task.CompletedTask;
        });
        await HandlerChain.InvokeAsync(EventArgs.Empty, default, Handler(_ => log.Add("C consumer")), _ =>
        {
            log.Add("C part");
            return Task.CompletedTask;
        });
        pending.SetResult();
        await chainA;

        Assert.Equal(["A consumer", "A part", "C consumer", "C part"], log);
    }

    private static AttributeValue Handler(Action<EventArgs> handler) => new(new EventCallback(null, handler));
}
