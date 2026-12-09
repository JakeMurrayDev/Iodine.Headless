using Bunit;
using Iodine.Headless.Blazor.Interop;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Iodine.Headless.Blazor.Tests.Components.Interop;

// The runtime here is a test double, not interop: the analyzer reads its members as JS interop calls.
#pragma warning disable BL0016

/// <summary>
/// The twin keeps the renderer's context across its own awaits (the infrastructure audit's F9, 2026-12-01). On Server the
/// framework's interop happens to complete on the circuit's context, so a <c>ConfigureAwait(false)</c> inside the twin
/// was inlined back onto the dispatcher by accident; a call that completes off it (a continuation queued to the pool,
/// as .NET does when the stack is deep) left the twin's handle bookkeeping and its ordered <c>update</c> sends on a pool
/// thread. Here the double completes <c>attach</c> on the thread pool, as issue 389's test double first did.
/// </summary>
public sealed class TwinContextTests : IDisposable
{
    private static readonly TimeSpan s_bound = TimeSpan.FromSeconds(5);

    private readonly BunitContext context = new();

    /// <inheritdoc />
    public void Dispose() => context.Dispose();

    [Fact(DisplayName = "port: a re-attach that waited for an attach completed off the renderer sends its update on the renderer")]
    [Trait("Requirement", "ADR04-reattach-in-flight")]
    public async Task A_reattach_that_waited_for_an_attach_completed_off_the_renderer_sends_its_update_on_the_renderer()
    {
        PoolAttachRuntime runtime = new();
        await using TestTwin twin = new(runtime);
        using IDisposable unblock = runtime.UnblockOnExit();
        SynchronizationContext? renderer = null;
        Task<TwinHandle<TestTwinOptions>>? reattach = null;

        await context.Renderer.Dispatcher.InvokeAsync(() =>
        {
            renderer = SynchronizationContext.Current;
            _ = twin.AttachAsync("base-ui-1", new TestTwinOptions { Threshold = 1 }).AsTask();
            reattach = twin.AttachAsync("base-ui-1", new TestTwinOptions { Threshold = 2 }).AsTask();
        });
        runtime.ReleaseAttach();
        await reattach!.WaitAsync(s_bound, Xunit.TestContext.Current.CancellationToken);

        Assert.NotNull(renderer);
        Assert.Equal(["""{"threshold":2}"""], runtime.Updates);
        Assert.Same(renderer, Assert.Single(runtime.UpdateContexts));
    }

    [Fact(DisplayName = "port: a twin disposed while its attach is in flight disposes the handle on the renderer once the attach completes off it")]
    [Trait("Requirement", "ADR04-reattach-in-flight")]
    public async Task A_twin_disposed_while_its_attach_is_in_flight_disposes_the_handle_on_the_renderer()
    {
        PoolAttachRuntime runtime = new();
        TestTwin twin = new(runtime);
        using IDisposable unblock = runtime.UnblockOnExit();
        SynchronizationContext? renderer = null;
        Task? disposal = null;

        await context.Renderer.Dispatcher.InvokeAsync(() =>
        {
            renderer = SynchronizationContext.Current;
            _ = twin.AttachAsync("base-ui-1", new TestTwinOptions { Threshold = 1 }).AsTask();
            disposal = twin.DisposeAsync().AsTask();
        });
        runtime.ReleaseAttach();
        await disposal!.WaitAsync(s_bound, Xunit.TestContext.Current.CancellationToken);

        Assert.NotNull(renderer);
        Assert.Same(renderer, Assert.Single(runtime.DisposeContexts));
    }

    // Completes `attach` on the thread pool, and records the synchronization context current at every `update` and `dispose`.
    private sealed class PoolAttachRuntime : IJSRuntime
    {
        private readonly TaskCompletionSource<IJSObjectReference> attach = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly ModuleHandle handle;

        public PoolAttachRuntime()
        {
            handle = new ModuleHandle(this);
        }

        public List<string> Updates { get; } = [];

        public List<SynchronizationContext?> UpdateContexts { get; } = [];

        public List<SynchronizationContext?> DisposeContexts { get; } = [];

        public void ReleaseAttach() => attach.SetResult(handle);

        public IDisposable UnblockOnExit() => new Unblock(attach);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            return identifier switch
            {
                "import" => ValueTask.FromResult((TValue)(object)new Module(this)),
                _ => ValueTask.FromResult(default(TValue)!),
            };
        }

        private sealed class Unblock(TaskCompletionSource<IJSObjectReference> attach) : IDisposable
        {
            public void Dispose() => attach.TrySetException(new JSDisconnectedException("The test ended with the attach held."));
        }

        private sealed class Module(PoolAttachRuntime runtime) : IJSObjectReference
        {
            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            {
                return identifier == "attach"
                    ? new ValueTask<TValue>(runtime.attach.Task.ContinueWith(task => (TValue)task.GetAwaiter().GetResult(), TaskScheduler.Default))
                    : ValueTask.FromResult(default(TValue)!);
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }

        private sealed class ModuleHandle(PoolAttachRuntime runtime) : IJSObjectReference
        {
            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            {
                if (identifier == "update")
                {
                    runtime.Updates.Add((string)args![0]!);
                    runtime.UpdateContexts.Add(SynchronizationContext.Current);
                }
                else if (identifier == "dispose")
                {
                    runtime.DisposeContexts.Add(SynchronizationContext.Current);
                }

                return ValueTask.FromResult(default(TValue)!);
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}

#pragma warning restore BL0016
