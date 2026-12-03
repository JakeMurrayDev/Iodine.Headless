using Microsoft.AspNetCore.Components;

// Family tests use the project's root namespace.
namespace Iodine.Headless.Tests.Components;

// Audit finding F11 (2026-12-01): a checkbox's or a switch's change validation and its onBlur commit each wait for the
// hidden input's next report (DP6). Answered together, their continuations ran in the order the runtime picked: on
// WebAssembly the newest first, modelled here by a last-in first-out dispatcher (RefreshOrderHost). The commit then ran
// before the toggle's change, whose revalidate pass cleared the error the commit had just shown. CheckableFieldBehavior is
// the field half of both parts; the calls are those CheckboxRoot and SwitchRoot make.
/// <summary>The order in which a checkable control's validations run after one refresh answers them together.</summary>
public sealed class CheckableRefreshOrderTests : IDisposable
{
    private static readonly ElementReference s_root = new("root-1");
    private static readonly ElementReference s_input = new("input-1");

    private readonly RefreshOrderHost host = new();

    /// <inheritdoc />
    public void Dispose() => host.Dispose();

    [Theory(DisplayName = "port: a $part's toggle and its blur's commit that wait on one refresh keep the commit's verdict")]
    [InlineData("checkbox")]
    [InlineData("switch")]
    [Trait("Requirement", "CHK-FRM-11")]
    [Trait("Requirement", "SWT-FRM-11")]
    public void A_toggle_and_the_blur_commit_keep_the_commit_verdict(string part) => host.Dispatcher.Run(() =>
    {
        FieldRootContext field = host.Field(ValidationMode.OnBlur, value => value is true ? "not allowed" : null);
        CheckableFieldBehavior control = new("root-1", new DefaultFormScope(), host.JSRuntime, () => { }, RefreshOrderHost.Inline, _ => Task.CompletedTask);
        control.Initialize(field, null, itemDisablesControl: part == "checkbox");
        control.SetParameters(Parameters(false), null);
        _ = control.AfterRenderAsync(s_root, "root-1", "root-1", s_input, "input-1");
        host.ClearValidated();

        // The toggle checks the control; its root blurs before the hidden input reports again.
        control.SetValue(true, CheckableFieldBehavior.Box(true));
        _ = control.AfterRenderAsync(s_root, "root-1", "root-1", s_input, "input-1");
        host.Blur();
        host.Sync();

        Assert.Equal(false, field.State.Valid);
        Assert.Equal(["not allowed"], field.ValidityData.Errors);
    });

    // ADR 05 Amendments 2026-12-03 (the review of the follow-up): a toggle, its blur, and a toggle back before the render
    // that shows the first. Base UI: change(true), commit(true) (the error), change(false) revalidates: valid. A reaction
    // left to the after-render saw no change (false, then false) and kept the commit's error.
    [Fact(DisplayName = "port: a toggle, its blur and a toggle back before the render end on the toggle back's revalidation")]
    [Trait("Requirement", "CHK-FRM-11")]
    [Trait("Requirement", "CHK-STA-10")]
    public void A_toggle_its_blur_and_a_toggle_back_before_the_render_end_on_the_revalidation() => host.Dispatcher.Run(() =>
    {
        FieldRootContext field = host.Field(ValidationMode.OnBlur, value => value is true ? "not allowed" : null);
        CheckableFieldBehavior control = new("root-1", new DefaultFormScope(), host.JSRuntime, () => { }, RefreshOrderHost.Inline, _ => Task.CompletedTask);
        control.Initialize(field, null);
        control.SetParameters(Parameters(false), null);
        _ = control.AfterRenderAsync(s_root, "root-1", "root-1", s_input, "input-1");

        control.SetValue(true, CheckableFieldBehavior.Box(true));
        host.Blur();
        host.Sync();
        control.SetValue(false, CheckableFieldBehavior.Box(false));
        _ = control.AfterRenderAsync(s_root, "root-1", "root-1", s_input, "input-1");
        host.Sync();

        // Every refresh asked for by now is answered, so no validation is left waiting.
        host.Sync();

        Assert.NotEqual(false, field.State.Valid);
        Assert.Contains(true, host.Validated);
    });

    private static CheckableFieldParameters Parameters(bool isChecked) => new(
        Name: null,
        Disabled: false,
        Checked: isChecked,
        BlurValue: CheckableFieldBehavior.Box(isChecked),
        OwnsValue: true,
        ClaimsControlId: true,
        RegistersInput: false,
        EnterSubmit: false,
        LabelFallback: false,
        CheckedExpression: null,
        EditContext: null,
        AdditionalAttributes: null,
        Enabled: true);
}
