using Microsoft.AspNetCore.Components;

// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests.Components;

// Audit finding F11 (2026-12-01): a select's change validation and its onBlur commit each wait for the hidden input's next
// report (DP6). Answered together, their continuations ran in the order the runtime picked: on WebAssembly the newest
// first, modelled here by a last-in first-out dispatcher (RefreshOrderHost). The commit then ran before the selection's
// change, whose revalidate pass cleared the error the commit had just shown. The calls are those SelectRoot makes of its
// field half.
/// <summary>The order in which a select's validations run after one refresh answers them together.</summary>
public sealed class SelectRefreshOrderTests : IDisposable
{
    private static readonly ElementReference s_hidden = new("hidden-1");

    private readonly RefreshOrderHost host = new();

    /// <inheritdoc />
    public void Dispose() => host.Dispose();

    [Fact(DisplayName = "port: a selection and the trigger's blur commit that wait on one refresh keep the commit's verdict")]
    [Trait("Requirement", "SEL-FRM-07")]
    [Trait("Requirement", "SEL-EVT-13")]
    public void A_selection_and_the_blur_commit_keep_the_commit_verdict() => host.Dispatcher.Run(() =>
    {
        FieldRootContext field = host.Field(ValidationMode.OnBlur, value => value is "a" ? "not a" : null);
        SelectField half = new(new DefaultFormScope(), host.JSRuntime, () => { }, RefreshOrderHost.Inline, _ => Task.CompletedTask);
        half.Initialize(field);
        half.SetParameters<string?>(null, false, null, null, null);
        _ = half.AfterRenderAsync("trigger-1", "root-1", s_hidden, "hidden-1", null, () => null, 0, string.Empty, false, () => false);
        host.Sync();
        host.ClearValidated();

        // The selection stores "a"; the trigger blurs before the hidden input reports again.
        _ = half.AfterRenderAsync("trigger-1", "root-1", s_hidden, "hidden-1", "a", () => "a", 1, "a", true, () => true);
        _ = half.HandleBlurAsync(false, "a");
        host.Sync();

        Assert.Equal(false, field.State.Valid);
        Assert.Equal(["not a"], field.ValidityData.Errors);
    });

    // FFI-FRM-04 (the review of the field and form audit, item 2, which covered FieldControlBehavior and
    // CheckableFieldBehavior): a validation that waits on the refresh of a field half disposed meanwhile goes on with the
    // state C# holds, where it waited forever (a form's submission for its 5 s bound).
    [Fact(DisplayName = "port: a validation waiting on the refresh of a select that is disposed goes on")]
    [Trait("Requirement", "FFI-FRM-04")]
    public void A_validation_waiting_on_a_disposed_select_goes_on() => host.Dispatcher.Run(() =>
    {
        FieldRootContext field = host.Field(ValidationMode.OnSubmit, _ => null);
        SelectField half = new(new DefaultFormScope(), host.JSRuntime, () => { }, RefreshOrderHost.Inline, _ => Task.CompletedTask);
        half.Initialize(field);
        half.SetParameters<string?>(null, false, null, null, null);
        _ = half.AfterRenderAsync("trigger-1", "root-1", s_hidden, "hidden-1", null, () => null, 0, string.Empty, false, () => false);
        host.Sync();

        Task validating = field.ValidateAsync();
        Assert.False(validating.IsCompleted);
        half.Dispose();
        host.Dispatcher.RunPending();

        Assert.True(validating.IsCompletedSuccessfully);
    });
}
