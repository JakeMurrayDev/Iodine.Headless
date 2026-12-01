using Iodine.Headless.Interop;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Iodine.Headless.Tests.Components.Interop;

// The runtime here is a test double, not interop: the analyzer reads its members as JS interop calls.
#pragma warning disable BL0016

/// <summary>
/// The <c>select</c> attachment follows its part's element and recovers from a failed attach, as the popup attachment does
/// (the Select audit's F2, 2026-12-01; the infrastructure audit's F11 for <c>PopupModuleAttachment</c>). Base UI reads the
/// elements live, so a part whose element is re-created (a <c>Render</c> substitute that switches tag, a keyed re-creation)
/// drives the new one; a failed attach is reported to the render that started it, and the next render attaches again.
/// </summary>
public sealed class SelectModuleReattachTests
{
    [Fact(DisplayName = "port: a select part whose element is replaced attaches the select module to the new element and disposes the old handle")]
    [Trait("Requirement", "ADR04-attach-after-render")]
    [Trait("Requirement", "SEL-POS-07")]
    public async Task A_select_part_whose_element_is_replaced_attaches_to_the_new_element_and_disposes_the_old_handle()
    {
        RecordingRuntime runtime = new();
        await using SelectModuleAttachment attachment = new(runtime);

        await attachment.SyncAsync(new ElementReference("div-1"), new SelectOptions());
        await attachment.SyncAsync(new ElementReference("div-1"), new SelectOptions());
        await attachment.SyncAsync(new ElementReference("section-2"), new SelectOptions());

        Assert.Equal(["attach div-1", "dispose div-1", "attach section-2"], runtime.Calls);
    }

    [Fact(DisplayName = "port: a render after a failed select attach attaches again instead of rethrowing the old failure")]
    [Trait("Requirement", "ADR04-attach-after-render")]
    [Trait("Requirement", "SEL-POS-07")]
    public async Task A_render_after_a_failed_attach_attaches_again_instead_of_rethrowing_the_old_failure()
    {
        RecordingRuntime runtime = new() { FailNextAttach = new JSException("Iodine: no element for the reference") };
        await using SelectModuleAttachment attachment = new(runtime);

        await Assert.ThrowsAsync<JSException>(() => attachment.SyncAsync(new ElementReference("positioner"), new SelectOptions()));
        await attachment.SyncAsync(new ElementReference("positioner"), new SelectOptions());

        Assert.Equal(["attach positioner", "attach positioner"], runtime.Calls);
        Assert.True(attachment.Attached.IsCompletedSuccessfully);
    }

    // The import and every attach complete at once; each attach answers a handle that records its `dispose`.
    private sealed class RecordingRuntime : IJSRuntime, IJSObjectReference
    {
        public List<string> Calls { get; } = [];

        public Exception? FailNextAttach { get; set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (identifier == "import")
            {
                return ValueTask.FromResult((TValue)(object)this);
            }

            if (identifier != "attach")
            {
                return ValueTask.FromResult(default(TValue)!);
            }

            string id = ((ElementReference)args![0]!).Id;
            Calls.Add("attach " + id);
            if (FailNextAttach is { } failure)
            {
                FailNextAttach = null;
                return ValueTask.FromException<TValue>(failure);
            }

            return ValueTask.FromResult((TValue)(object)new Handle(this, id));
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private sealed class Handle(RecordingRuntime runtime, string id) : IJSObjectReference
        {
            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            {
                if (identifier == "dispose")
                {
                    runtime.Calls.Add("dispose " + id);
                }

                return ValueTask.FromResult(default(TValue)!);
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}

#pragma warning restore BL0016
