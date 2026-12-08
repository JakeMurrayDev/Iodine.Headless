using Microsoft.AspNetCore.Components;

// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests.Components;

// Audit finding F11 (2026-12-01): a one-time code field's change validation and its onBlur commit each wait for the hidden
// input's next report (DP6). Answered together, their continuations ran in the order the runtime picked: on WebAssembly
// the newest first, modelled here by a last-in first-out dispatcher (RefreshOrderHost). The commit then ran before the
// edit's change, whose revalidate pass cleared the error the commit had just shown. The calls are those OtpFieldRoot makes
// of its field half.
/// <summary>The order in which a one-time code field's validations run after one refresh answers them together.</summary>
public sealed class OtpFieldRefreshOrderTests : IDisposable
{
    private static readonly ElementReference s_hidden = new("hidden-1");

    private readonly RefreshOrderHost host = new();

    /// <inheritdoc />
    public void Dispose() => host.Dispose();

    [Fact(DisplayName = "port: an edit and the focus leaving the field that wait on one refresh keep the commit's verdict")]
    [Trait("Requirement", "OTP-FRM-10")]
    public void An_edit_and_the_leave_commit_keep_the_commit_verdict() => host.Dispatcher.Run(() =>
    {
        FieldRootContext field = host.Field(ValidationMode.OnBlur, value => value is "1234" ? "expired" : null);
        OtpFieldField half = new(new DefaultFormScope(), host.JSRuntime, () => { }, RefreshOrderHost.Inline, _ => Task.CompletedTask);
        half.Initialize(field);
        half.SetParameters<string>(null, false, null, null, null);
        _ = half.AfterRenderAsync("slot-0", s_hidden, string.Empty, 0);
        host.Sync();
        host.ClearValidated();

        // The last slot's edit stores "1234"; focus leaves the field before the hidden input reports again.
        object slot = new();
        half.HandleFocus(slot);
        _ = half.AfterRenderAsync("slot-0", s_hidden, "1234", 1);
        _ = half.HandleLeaveAsync(slot, "1234");
        host.Sync();

        Assert.Equal(false, field.State.Valid);
        Assert.Equal(["expired"], field.ValidityData.Errors);
    });

    // FFI-FRM-04 (the review of the field and form audit, item 2, which covered FieldControlBehavior and
    // CheckableFieldBehavior): a validation that waits on the refresh of a field half disposed meanwhile goes on with the
    // state C# holds, where it waited forever (a form's submission for its 5 s bound).
    [Fact(DisplayName = "port: a validation waiting on the refresh of a one-time code field that is disposed goes on")]
    [Trait("Requirement", "FFI-FRM-04")]
    public void A_validation_waiting_on_a_disposed_one_time_code_field_goes_on() => host.Dispatcher.Run(() =>
    {
        FieldRootContext field = host.Field(ValidationMode.OnSubmit, _ => null);
        OtpFieldField half = new(new DefaultFormScope(), host.JSRuntime, () => { }, RefreshOrderHost.Inline, _ => Task.CompletedTask);
        half.Initialize(field);
        half.SetParameters<string>(null, false, null, null, null);
        _ = half.AfterRenderAsync("slot-0", s_hidden, string.Empty, 0);
        host.Sync();

        Task validating = field.ValidateAsync();
        Assert.False(validating.IsCompleted);
        half.Dispose();
        host.Dispatcher.RunPending();

        Assert.True(validating.IsCompletedSuccessfully);
    });
}
