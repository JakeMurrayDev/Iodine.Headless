using Iodine.Headless.Interop;
using Microsoft.JSInterop;

namespace Iodine.Headless.Tests.Components.Interop;

// The runtime here is a test double, not interop: the analyzer reads its members as JS interop calls.
#pragma warning disable BL0016

/// <summary>
/// Issue 179 (design point 10-179a (a), chosen by the user 2026-11-28): a module is imported once per runtime (one circuit's
/// on Server, the page's on WebAssembly), not once per twin; the import belongs to the runtime, so disposing a twin leaves
/// it for the next twin; a failed import is not kept.
/// </summary>
public sealed class TwinModuleCacheTests
{
    [Fact(DisplayName = "port: two twins of one module on one runtime import it once, and a second runtime imports it once more")]
    [Trait("Requirement", "ADR04-import-per-runtime")]
    public async Task Twins_of_one_module_import_it_once_per_runtime()
    {
        RecordingRuntime first = new();
        RecordingRuntime second = new();
        await using TestTwin a = new(first);
        await using TestTwin b = new(first);
        await using TestTwin c = new(second);

        await a.AttachAsync("base-ui-1", new TestTwinOptions());
        await b.AttachAsync("base-ui-2", new TestTwinOptions());
        await c.AttachAsync("base-ui-1", new TestTwinOptions());

        Assert.Equal(["import", "attach", "attach"], first.Calls);
        Assert.Equal(["import", "attach"], second.Calls);
    }

    [Fact(DisplayName = "port: disposing a twin keeps the runtime's import, so the next twin of the module attaches without importing")]
    [Trait("Requirement", "ADR04-import-per-runtime")]
    public async Task Disposing_a_twin_keeps_the_runtime_import()
    {
        RecordingRuntime runtime = new();
        TestTwin a = new(runtime);
        await a.AttachAsync("base-ui-1", new TestTwinOptions());
        await a.DisposeAsync();

        await using TestTwin b = new(runtime);
        await b.PrepareAsync();
        await b.AttachAsync("base-ui-2", new TestTwinOptions());

        Assert.Equal(["import", "attach", "dispose", "attach"], runtime.Calls);
        Assert.Equal(0, runtime.ModuleDisposals);
    }

    [Fact(DisplayName = "port: a failed import fails its twin's attach, and the runtime's next twin imports again, once for the twins after it")]
    [Trait("Requirement", "ADR04-import-per-runtime")]
    public async Task A_failed_import_is_not_kept()
    {
        RecordingRuntime runtime = new() { FailedImports = 1 };
        await using TestTwin a = new(runtime);
        await using TestTwin b = new(runtime);
        await using TestTwin c = new(runtime);

        await Assert.ThrowsAsync<JSException>(async () => await a.AttachAsync("base-ui-1", new TestTwinOptions()));
        await b.AttachAsync("base-ui-2", new TestTwinOptions());
        await c.AttachAsync("base-ui-3", new TestTwinOptions());

        Assert.Equal(["import", "import", "attach", "attach"], runtime.Calls);
    }

    // Coverage (PR 434's verifier, 2026-11-29): passes on the base, whose twins each await an import of their own; it pins
    // design point 10-179b (a)'s per-waiter shape against a shared task.
    [Fact(DisplayName = "port: twins that ask while the import is pending each get a completion of their own, resumed inline in the order they asked")]
    [Trait("Requirement", "ADR04-import-per-runtime")]
    [Trait("Coverage", "issue-179")]
    public async Task Waiting_twins_resume_inline_in_the_order_they_asked()
    {
        HeldImportRuntime runtime = new();
        await using TestTwin a = new(runtime);
        await using TestTwin b = new(runtime);
        await using TestTwin c = new(runtime);

        // Declared after the twins, so it runs first on exit: a failed assertion must not leave their disposal awaiting the
        // held import.
        using IDisposable releaseOnExit = runtime.ReleaseOnExit();

        Task[] attaches =
        [
            a.AttachAsync("base-ui-1", new TestTwinOptions()).AsTask(),
            b.AttachAsync("base-ui-2", new TestTwinOptions()).AsTask(),
            c.AttachAsync("base-ui-3", new TestTwinOptions()).AsTask(),
        ];
        Task<IJSObjectReference?> first = TwinModuleCache.ImportAsync(runtime, TestTwin.ModulePath);
        Task<IJSObjectReference?> second = TwinModuleCache.ImportAsync(runtime, TestTwin.ModulePath);

        Assert.Equal(["import"], runtime.Calls);
        Assert.NotSame(first, second);

        runtime.ReleaseImport();

        // Inline: every twin's attach was sent before the release returned, in the order the twins asked.
        Assert.Equal(["import", "attach:base-ui-1", "attach:base-ui-2", "attach:base-ui-3"], runtime.Calls);
        Assert.True(first.IsCompletedSuccessfully);
        Assert.True(second.IsCompletedSuccessfully);
        await Task.WhenAll(attaches).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    // Coverage (PR 434's verifier, 2026-11-29): passes on the base, where every twin imports for itself; it pins design point
    // 10-179c (a), the IsShared guard in TwinModuleCache.ImportAsync and TwinBase.DisposeAsync.
    [Fact(DisplayName = "port: on an in-process runtime (WebAssembly) every twin imports the module for itself and disposes its own reference")]
    [Trait("Requirement", "ADR04-import-per-runtime")]
    [Trait("Coverage", "issue-179")]
    public async Task In_process_twins_import_and_dispose_their_own_module()
    {
        InProcessRuntime runtime = new();
        TestTwin a = new(runtime);
        await using TestTwin b = new(runtime);

        await a.AttachAsync("base-ui-1", new TestTwinOptions());
        await b.AttachAsync("base-ui-2", new TestTwinOptions());

        Assert.Equal(["import", "attach", "import", "attach"], runtime.Calls);
        Assert.Equal(2, runtime.Modules.Count);

        await a.DisposeAsync();

        Assert.True(runtime.Modules[0].Disposed);
        Assert.False(runtime.Modules[1].Disposed);
    }

    // An import held until ReleaseImport, completed synchronously there; the module records each attach with its element.
    private sealed class HeldImportRuntime : IJSRuntime, IJSObjectReference
    {
        private readonly TaskCompletionSource<IJSObjectReference> import = new();

        public List<string> Calls { get; } = [];

        public void ReleaseImport() => import.TrySetResult(this);

        public IDisposable ReleaseOnExit() => new Release(this);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            switch (identifier)
            {
                case "import":
                    Calls.Add(identifier);
                    return new ValueTask<TValue>((Task<TValue>)(object)import.Task);
                case "attach":
                    Calls.Add($"attach:{args?[0]}");
                    return ValueTask.FromResult((TValue)(object)new ScriptHeldHandle());
                default:
                    return ValueTask.FromResult(default(TValue)!);
            }
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private sealed class Release(HeldImportRuntime runtime) : IDisposable
        {
            public void Dispose() => runtime.ReleaseImport();
        }
    }

    // WebAssembly's shape: an in-process runtime whose every import returns a module reference of its own.
    private sealed class InProcessRuntime : IJSInProcessRuntime
    {
        public List<string> Calls { get; } = [];

        public List<Module> Modules { get; } = [];

        public TResult Invoke<TResult>(string identifier, params object?[]? args) => throw new NotSupportedException();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            Calls.Add(identifier);
            Module module = new(this);
            Modules.Add(module);
            return ValueTask.FromResult((TValue)(object)module);
        }

        public sealed class Module(InProcessRuntime runtime) : IJSObjectReference
        {
            public bool Disposed { get; private set; }

            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            {
                runtime.Calls.Add(identifier);
                return ValueTask.FromResult((TValue)(object)new ScriptHeldHandle());
            }

            public ValueTask DisposeAsync()
            {
                Disposed = true;
                return ValueTask.CompletedTask;
            }
        }
    }

    // An attach's handle that accepts every call and records none.
    private sealed class ScriptHeldHandle : IJSObjectReference
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => ValueTask.FromResult(default(TValue)!);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    // Imports and attaches complete at once; the module counts its disposals and its handles record `dispose`. The first
    // `FailedImports` imports fail.
    private sealed class RecordingRuntime : IJSRuntime, IJSObjectReference
    {
        private readonly ModuleHandle handle;

        public RecordingRuntime()
        {
            handle = new ModuleHandle(this);
        }

        public List<string> Calls { get; } = [];

        public int FailedImports { get; set; }

        public int ModuleDisposals { get; private set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            Calls.Add(identifier);
            if (identifier == "import" && FailedImports > 0)
            {
                FailedImports--;
                return ValueTask.FromException<TValue>(new JSException("Iodine: the module failed to load."));
            }

            return identifier switch
            {
                "import" => ValueTask.FromResult((TValue)(object)this),
                "attach" => ValueTask.FromResult((TValue)(object)handle),
                _ => ValueTask.FromResult(default(TValue)!),
            };
        }

        public ValueTask DisposeAsync()
        {
            ModuleDisposals++;
            return ValueTask.CompletedTask;
        }

        private sealed class ModuleHandle(RecordingRuntime runtime) : IJSObjectReference
        {
            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            {
                runtime.Calls.Add(identifier);
                return ValueTask.FromResult(default(TValue)!);
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}

#pragma warning restore BL0016
