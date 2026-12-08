using Microsoft.AspNetCore.Components;

// The namespace is the project's root: a namespace named after the family would hide the parts' types.
namespace Iodine.Headless.Blazor.Tests.Components;

// Audit finding F11 (2026-12-01): the field half's change validation, the autofill's own validation and the onBlur commit
// each wait for the hidden input's next report (DP6). The requests made before that report arrives were answered together,
// and their continuations ran in the order the runtime picked: on WebAssembly the newest first, which these titles model with
// a last-in first-out dispatcher (RefreshOrderHost). The part's own calls are made at the behaviour's surface: the root
// stores a value and its after-render work reports it with a new version; an autofill also asks for its own validation; a
// blur in onBlur mode commits.
/// <summary>The order in which a number field's validations run after one refresh answers them together.</summary>
public sealed class NumberFieldRefreshOrderTests : IDisposable
{
    private static readonly ElementReference s_hidden = new("hidden-1");

    private readonly RefreshOrderHost host = new();

    /// <inheritdoc />
    public void Dispose() => host.Dispose();

    [Fact(DisplayName = "port: an autofill's validation and a later keystroke's validation that wait on one refresh validate the typed value last")]
    [Trait("Requirement", "NUM-FRM-05")]
    [Trait("Requirement", "NUM-FRM-08")]
    public void An_autofill_and_a_later_keystroke_validate_the_typed_value_last() => host.Dispatcher.Run(() =>
    {
        FieldRootContext field = host.Field(ValidationMode.OnChange, value => value is 7d ? "autofilled" : null);
        NumberFieldField half = Mount(field);

        // The autofill stores 7 and validates it; a keystroke stores 8 before the hidden input reports again.
        _ = half.AfterRenderAsync("input-1", true, s_hidden, 7d, 1, "7", true);
        half.ValidateChange(7d);
        _ = half.AfterRenderAsync("input-1", true, s_hidden, 8d, 2, "8", true);
        host.Sync();

        Assert.Equal(8d, host.Validated[^1]);
        Assert.Equal(true, field.State.Valid);
    });

    [Fact(DisplayName = "port: a keystroke's validation and the blur's commit that wait on one refresh keep the commit's verdict")]
    [Trait("Requirement", "NUM-FRM-09")]
    [Trait("Requirement", "NUM-FRM-08")]
    public void A_keystroke_and_the_blur_commit_keep_the_commit_verdict() => host.Dispatcher.Run(() =>
    {
        FieldRootContext field = host.Field(ValidationMode.OnBlur, value => value is 5d ? "too small" : null);
        NumberFieldField half = Mount(field);

        // A keystroke stores 5; the blur commits 5 before the hidden input reports again.
        _ = half.AfterRenderAsync("input-1", true, s_hidden, 5d, 1, "5", true);
        half.HandleBlur();
        _ = half.CommitAsync(5d);
        host.Sync();

        Assert.Equal(false, field.State.Valid);
        Assert.Equal(["too small"], field.ValidityData.Errors);
    });

    // FFI-FRM-04 (the review of the field and form audit, item 2, which covered FieldControlBehavior and
    // CheckableFieldBehavior): a validation that waits on the refresh of a field half disposed meanwhile goes on with the
    // state C# holds, where it waited forever (a form's submission for its 5 s bound).
    [Fact(DisplayName = "port: a validation waiting on the refresh of a number field that is disposed goes on")]
    [Trait("Requirement", "FFI-FRM-04")]
    public void A_validation_waiting_on_a_disposed_number_field_goes_on() => host.Dispatcher.Run(() =>
    {
        FieldRootContext field = host.Field(ValidationMode.OnSubmit, _ => null);
        NumberFieldField half = Mount(field);

        Task validating = field.ValidateAsync();
        Assert.False(validating.IsCompleted);
        half.Dispose();
        host.Dispatcher.RunPending();

        Assert.True(validating.IsCompletedSuccessfully);
    });

    // The integrator's L2 failure of 2026-12-03 (FieldNumberFieldTests "clears dirty after an empty text control returns to
    // empty following a null-valued control", 3 of 3 full Release runs): the disposal posted the answer of the half's own
    // attach refresh to the renderer's dispatcher, and under load that work held the dispatcher when the swapped-in control's
    // input came, so the input ran after the title's assertion. The half's own waiters stop at a disposed half, so they are
    // answered in the disposal; only a waiter outside the half (a form's submission, FieldRoot.ValidateAsync) resumes later.
    [Fact(DisplayName = "port: a number field disposed with its own refresh pending leaves no work on the dispatcher")]
    [Trait("Requirement", "FFI-FRM-04")]
    public void A_number_field_disposed_with_its_own_refresh_pending_leaves_no_work_on_the_dispatcher() => host.Dispatcher.Run(() =>
    {
        FieldRootContext field = host.Field(ValidationMode.OnSubmit, _ => null);
        NumberFieldField half = new(new DefaultFormScope(), host.JSRuntime, () => { }, RefreshOrderHost.Inline, _ => Task.CompletedTask);
        half.Initialize(field);
        half.SetParameters<double?>(null, false, null, null, null);
        _ = half.AfterRenderAsync("input-1", true, s_hidden, null, 0, string.Empty, false);

        half.Dispose();

        Assert.Equal(0, host.Dispatcher.Pending);
    });

    private NumberFieldField Mount(FieldRootContext field)
    {
        NumberFieldField half = new(new DefaultFormScope(), host.JSRuntime, () => { }, RefreshOrderHost.Inline, _ => Task.CompletedTask);
        half.Initialize(field);
        half.SetParameters<double?>(null, false, null, null, null);
        _ = half.AfterRenderAsync("input-1", true, s_hidden, null, 0, string.Empty, false);
        host.Sync();
        host.ClearValidated();
        return half;
    }
}
