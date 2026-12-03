using System.Text.Json;
using Bunit;
using Iodine.Headless.Interop;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

namespace Iodine.Headless.Tests.Components;

// ADR 05 Amendments 2026-12-03 (the follow-up of the field and form audit's F11, and the independent review of it): the
// order of a Field.Control's or an Input's validations when a commit (a blur, Enter) comes before the render of the value it
// follows, as it does on Server, where the after-render work runs a round trip after the event. Base UI validates a value's
// change in the commit that stores it and commits the value its input shows, which for a consumer-owned value is the
// consumer's. The behaviour is driven at its own surface on a last-in first-out dispatcher (RefreshOrderHost's model of
// WebAssembly's scheduler); a test sets the consumer's value as the part's parameter set does, sends the `form` module's
// reports, and runs the after-render work where Server would.
/// <summary>The order of a field control's change validations and commits when the commit precedes the value's render.</summary>
public sealed class FieldControlCommitOrderTests : IDisposable
{
    private static readonly ElementReference s_input = new("input-1");

    private readonly FieldTestContext host = new();
    private readonly LastInFirstOutDispatcher dispatcher = new();
    private readonly List<object?> validated = [];
    private readonly HeldUpdates runtime;

    /// <summary>Initializes a new instance of the <see cref="FieldControlCommitOrderTests"/> class.</summary>
    public FieldControlCommitOrderTests() => runtime = new HeldUpdates(host.Context.JSInterop.JSRuntime);

    /// <inheritdoc />
    public void Dispose() => host.Dispose();

    [Fact(DisplayName = "port: a controlled edit and a blur before its render keep the blur commit's error")]
    [Trait("Requirement", "FLD-EVT-06")]
    [Trait("Requirement", "FFI-FRM-03")]
    public void A_controlled_edit_and_a_blur_before_its_render_keep_the_blur_commit_error() => dispatcher.Run(() =>
    {
        FieldRootContext field = Field(ValidationMode.OnBlur, value => value is "bad" ? "no" : null);
        FieldControlBehavior control = Mount(field, string.Empty);

        // The user types "bad" and the consumer applies it; the blur comes before the render's after-render.
        SetValue(control, "bad");
        Report("input", "bad", 1);
        Report("blur", "bad");
        AfterRender(control);

        Assert.Equal(false, field.State.Valid);
        Assert.Equal(["no"], field.ValidityData.Errors);
    });

    [Fact(DisplayName = "port: a consumer reset to the initial value and a blur before its render validate the reset value")]
    [Trait("Requirement", "FLD-FRM-17")]
    public void A_consumer_reset_and_a_blur_before_its_render_validate_the_reset_value() => dispatcher.Run(() =>
    {
        FieldRootContext field = Field(ValidationMode.OnBlur, value => value is "bad" ? "no" : null);
        FieldControlBehavior control = Mount(field, string.Empty);
        SetValue(control, "bad");
        Report("input", "bad", 1);
        AfterRender(control);
        Report("blur", "bad");
        Assert.Equal(false, field.State.Valid);

        // The consumer resets the value to the initial "" from C# (an Escape handler); the user blurs again while the input
        // still shows "bad". Base UI's input shows "" by then, and the blur commits "": valid.
        SetValue(control, string.Empty);
        Report("blur", "bad");
        AfterRender(control);
        Report("sync", string.Empty, LastRevision());

        Assert.NotEqual(false, field.State.Valid);
        Assert.Equal(string.Empty, validated[^1]);
    });

    [Fact(DisplayName = "port: a blur, a refocus and an edit before the typed value's render end on the edit's revalidation")]
    [Trait("Requirement", "FLD-EVT-06")]
    [Trait("Requirement", "FFI-FRM-05")]
    [Trait("Coverage", "review-2026-12-03-F11-followup")]
    public void A_blur_a_refocus_and_an_edit_before_the_render_end_on_the_edit_revalidation() => dispatcher.Run(() =>
    {
        FieldRootContext field = Field(ValidationMode.OnBlur, value => value is string { Length: < 3 } ? "short" : null);
        FieldControlBehavior control = Mount(field, string.Empty);

        // Base UI: change("a"), commit("a") at the blur (short), then the edit's change("ab") revalidates: valid.
        Report("focus", string.Empty);
        SetValue(control, "a");
        Report("input", "a", 1);
        Report("blur", "a");
        Report("focus", "a");
        SetValue(control, "ab");
        Report("input", "ab", 2);
        AfterRender(control);

        Assert.NotEqual(false, field.State.Valid);
    });

    [Fact(DisplayName = "port: a controlled edit and Enter before its render validate the edited value after its change")]
    [Trait("Requirement", "FLD-KEY-01")]
    [Trait("Requirement", "FLD-EVT-06")]
    public void A_controlled_edit_and_Enter_before_its_render_validate_after_its_change() => dispatcher.Run(() =>
    {
        FieldRootContext field = Field(ValidationMode.OnBlur, value => value is string { Length: < 3 } ? "short" : null);
        FieldControlBehavior control = Mount(field, "abcd");
        SetValue(control, "a");
        Report("input", "a", 1);
        AfterRender(control);
        Report("blur", "a");
        Assert.Equal(false, field.State.Valid);

        // The user types "ab", still short, and presses Enter outside a form before the render. Base UI: change("ab")
        // revalidates (valid), then Enter commits "ab": short.
        SetValue(control, "ab");
        Report("input", "ab", 2);
        Report(new FormControlReport
        {
            Type = "keydown",
            Value = "ab",
            Validity = NativeValidity.Default,
            Event = new EventSnapshot { Kind = EventKind.KeyboardEvent, Type = "keydown", Key = "Enter", Code = "Enter", Target = new EventTargetInfo { TagName = "INPUT" } },
        });
        AfterRender(control);

        Assert.Equal(false, field.State.Valid);
        Assert.Equal(["short"], field.ValidityData.Errors);
    });

    [Fact(DisplayName = "port: a consumer that rewrites an edit has its own value validated by a blur before the render")]
    [Trait("Requirement", "FLD-EVT-06")]
    [Trait("Requirement", "FLD-API-15")]
    public void A_consumer_that_rewrites_an_edit_has_its_own_value_validated_by_a_blur_before_the_render() => dispatcher.Run(() =>
    {
        FieldRootContext field = Field(ValidationMode.OnBlur, _ => null);
        FieldControlBehavior control = Mount(field, string.Empty);

        // The user types "a"; the consumer stores "A" (an uppercase rewrite); the blur comes while the input still shows "a".
        SetValue(control, "A");
        Report("input", "a", 1);
        Report("blur", "a");
        AfterRender(control);
        Report("sync", "A", LastRevision());

        Assert.DoesNotContain("a", validated);
        Assert.Equal("A", validated[^1]);
    });

    [Fact(DisplayName = "port: an asynchronous change callback does not hold an edit's validation behind a later blur")]
    [Trait("Requirement", "FLD-EVT-01")]
    [Trait("Requirement", "EVD-ALG-03")]
    public void An_asynchronous_change_callback_does_not_hold_the_edit_validation_behind_a_later_blur() => dispatcher.Run(() =>
    {
        TaskCompletionSource callback = new();
        FieldRootContext field = Field(ValidationMode.OnBlur, value => value is "bad" ? "no" : null);
        FieldControlBehavior control = new("Input", "own-1", new DefaultFormScope(), host.Context.JSInterop.JSRuntime, NullLogger.Instance, () => { }, RefreshOrderHost.Inline, _ => Task.CompletedTask);
        control.Initialize(field, null);
        EventCallback<ValueChangeEventArgs<string>> onValueChange = EventCallback.Factory.Create<ValueChangeEventArgs<string>>(new object(), _ => callback.Task);
        control.SetParameters(new FieldControlParameters(null, false, false, null, default, onValueChange, null, null, null, true), null);
        _ = control.AfterRenderAsync(s_input);
        dispatcher.RunPending();
        validated.Clear();

        // An uncontrolled edit whose OnValueChange awaits; the blur comes before the callback's rest. Base UI's callback is
        // synchronous: change("bad"), then commit("bad"): the error stands.
        Report("input", "bad", 1);
        Report("blur", "bad");
        callback.SetResult();
        dispatcher.RunPending();

        Assert.Equal(false, field.State.Valid);
        Assert.Equal(["no"], field.ValidityData.Errors);
    });

    // FLD-EVT-06 (the review of ADR 05 Amendments 2026-12-03, item 3): the after-render work held the field's batch open
    // across the module's update, so the parts heard of a consumer value's reaction (dirty, filled, a verdict) only once that
    // update's round trip ended: one round trip more on Server before it showed.
    [Fact(DisplayName = "port: a consumer value's reaction notifies the field before the module's update returns")]
    [Trait("Requirement", "FLD-EVT-06")]
    public void A_consumer_value_reaction_notifies_the_field_before_the_module_update_returns() => dispatcher.Run(() =>
    {
        FieldRootContext field = Field(ValidationMode.OnBlur, _ => null);
        FieldControlBehavior control = Mount(field, string.Empty);
        int notified = 0;
        field.AddListener(() => notified++);

        // The module's next update has not returned yet, as on Server until the round trip ends.
        runtime.Held = new TaskCompletionSource();
        SetValue(control, "bad");
        Report("input", "bad", 1);
        Assert.Equal(0, notified);
        AfterRender(control);

        Assert.True(field.State.Dirty && field.State.Filled);
        Assert.NotEqual(0, notified);
        runtime.Held.SetResult();
        dispatcher.RunPending();
    });

    private FieldRootContext Field(ValidationMode mode, Func<object?, FieldValidationResult?> verdict)
    {
        FieldRootContext field = new("base-ui-1", new DefaultFormScope(), TimeProvider.System, RefreshOrderHost.Inline, _ => Task.CompletedTask);
        field.SetParameters("field", false, false, null, null, args =>
        {
            validated.Add(args.Value);
            return ValueTask.FromResult(verdict(args.Value));
        }, mode, 0);
        return field;
    }

    private FieldControlBehavior Mount(FieldRootContext field, string value)
    {
        FieldControlBehavior control = new("Input", "own-1", new DefaultFormScope(), runtime, NullLogger.Instance, () => { }, RefreshOrderHost.Inline, _ => Task.CompletedTask);
        SetValue(control, value);
        control.Initialize(field, null);
        control.SetParameters(new FieldControlParameters(null, false, false, null, default, default, null, null, null, true), null);
        AfterRender(control);
        validated.Clear();
        return control;
    }

    // The consumer's value as a parameter set brings it.
    private static void SetValue(FieldControlBehavior control, string? value) =>
        control.SetParameters(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Value"] = value }));

    // The after-render work of the render that shows the consumer's value.
    private void AfterRender(FieldControlBehavior control)
    {
        _ = control.AfterRenderAsync(s_input);
        dispatcher.RunPending();
    }

    private int LastRevision()
    {
        int revision = 0;
        foreach (string json in host.AttachOptions().Concat(host.UpdateOptions()))
        {
            revision = Math.Max(revision, FieldTestContext.Parse(json).Control?.Revision ?? 0);
        }

        return revision;
    }

    private void Report(string type, string? value, int revision = 0) => Report(new FormControlReport
    {
        Type = type,
        Value = value,
        Validity = NativeValidity.Default,
        Revision = revision,
        Event = type switch
        {
            "blur" => new EventSnapshot { Kind = EventKind.FocusEvent, Type = "blur", Target = new EventTargetInfo { TagName = "INPUT" } },
            "input" => new EventSnapshot { Kind = EventKind.InputEvent, Type = "input", Target = new EventTargetInfo { TagName = "INPUT" } },
            _ => null,
        },
    });

    private void Report(FormControlReport report)
    {
        FormTwin twin = ((DotNetObjectReference<FormTwin>)host.FormModule.Invocations["attach"][^1].Arguments[2]!).Value;
        twin.OnControlReport(JsonSerializer.Serialize(report, IodineJsonContext.Default.FormControlReport));
        dispatcher.RunPending();
    }

    // A test double, not interop: the analyzer reads its members as JS interop calls.
#pragma warning disable BL0016

    // bUnit's runtime, whose module handles' `update` waits on Held while it is set: Server's round trip, held.
    private sealed class HeldUpdates(IJSRuntime inner) : IJSRuntime
    {
        public TaskCompletionSource? Held { get; set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => Wrap(inner.InvokeAsync<TValue>(identifier, args));

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            Wrap(inner.InvokeAsync<TValue>(identifier, cancellationToken, args));

        internal async ValueTask<TValue> Wrap<TValue>(ValueTask<TValue> call)
        {
            TValue result = await call;
            return result is IJSObjectReference reference ? (TValue)(object)new HeldReference(reference, this) : result;
        }
    }

    private sealed class HeldReference(IJSObjectReference inner, HeldUpdates owner) : IJSObjectReference
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => Call<TValue>(identifier, inner.InvokeAsync<TValue>(identifier, args));

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            Call<TValue>(identifier, inner.InvokeAsync<TValue>(identifier, cancellationToken, args));

        public ValueTask DisposeAsync() => inner.DisposeAsync();

        private ValueTask<TValue> Call<TValue>(string identifier, ValueTask<TValue> call) =>
            identifier == "update" && owner.Held is { } held ? AfterHeldAsync(call, held.Task) : owner.Wrap(call);

        private static async ValueTask<TValue> AfterHeldAsync<TValue>(ValueTask<TValue> call, Task held)
        {
            TValue result = await call;
            await held;
            return result;
        }
    }
#pragma warning restore BL0016
}
