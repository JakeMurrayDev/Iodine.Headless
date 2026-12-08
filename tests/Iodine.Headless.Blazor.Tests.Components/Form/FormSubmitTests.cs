using Iodine.Headless.Blazor.Interop;
using Bunit;
using Microsoft.AspNetCore.Components;
using Scenario = Iodine.Headless.Blazor.Tests.Components.FormSubmitScenarios.SubmitScenario;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// The submission pipeline at L2 (FRM-EVT-01, FFI-ALG-05): the <c>Form.test.tsx</c> titles that render only Form, Fieldset
/// and Field.Control (issue 78's landing rule), and the twin contract of the submit half. A native submission is the
/// stand-in module's report: the submitter and the state it reads from every enrolled control, answered by C#.
/// </summary>
public sealed class FormSubmitTests : IDisposable
{
    private readonly FieldTestContext host = new();

    private BunitContext Context => host.Context;

    /// <inheritdoc />
    public void Dispose() => host.Dispose();

    [Fact(DisplayName = "submits when a valid async validator is pending")]
    [Trait("Requirement", "FRM-FRM-02")]
    [Trait("Requirement", "FRM-EVT-02")]
    [Trait("Requirement", "FRM-API-04")]
    public void Submits_when_a_valid_async_validator_is_pending()
    {
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.Pending);

        FormSubmitAnswer answer = Submit(cut, Read(cut, "control", string.Empty));

        Assert.Equal(1, cut.Instance.PendingCalls);
        Assert.Single(cut.Instance.Submits);
        Assert.Equal("submit", answer.Verdict);
    }

    [Fact(DisplayName = "unmounted fields should be removed from the form")]
    [Trait("Requirement", "FRM-FRM-04")]
    [Trait("Requirement", "FRM-STA-05")]
    [Trait("Requirement", "FRM-EVT-02")]
    public void Unmounted_fields_should_be_removed_from_the_form()
    {
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.Unmount);

        Submit(cut, Read(cut, "name", "Alice"), Read(cut, "email", string.Empty, Native.ValueMissing));
        Assert.Empty(cut.Instance.Submits);
        Assert.Equal("true", cut.Find("[data-testid=email]").GetAttribute("aria-invalid"));

        cut.Render(p => p.Add(x => x.Checked, false));
        Submit(cut, Read(cut, "name", "Alice"));
        Assert.Single(cut.Instance.Submits);
    }

    [Fact(DisplayName = "excludes disabled fieldset fields from validation and onFormSubmit values")]
    [Trait("Requirement", "FRM-FRM-04")]
    [Trait("Requirement", "FRM-EVT-04")]
    [Trait("Requirement", "FST-FRM-01")]
    public void Excludes_disabled_fieldset_fields_from_validation_and_values()
    {
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.Fieldset, p => p.Add(x => x.Disabled, true));

        Submit(cut, Read(cut, "disabled", string.Empty, Native.ValueMissing), Read(cut, "enabled", "sent"));

        FormSubmitEventArgs args = Assert.Single(cut.Instance.FormSubmits);
        Assert.Equal(["enabled"], args.Values.Keys);
        Assert.Equal("sent", args.Values["enabled"]);
        Assert.False(cut.Find("[data-testid=disabled]").HasAttribute("aria-invalid"));
    }

    [Fact(DisplayName = "clears invalid attributes when a field control becomes disabled")]
    [Trait("Requirement", "FRM-FRM-04")]
    [Trait("Requirement", "FRM-EVT-04")]
    [Trait("Requirement", "FRM-EDGE-04")]
    public void Clears_invalid_attributes_when_a_field_control_becomes_disabled()
    {
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.ControlDisabled);

        Submit(cut, Read(cut, "control", string.Empty, Native.ValueMissing));
        Assert.Equal("true", cut.Find("[data-testid=control]").GetAttribute("aria-invalid"));

        cut.Render(p => p.Add(x => x.Disabled, true));
        Assert.True(cut.Find("[data-testid=control]").HasAttribute("disabled"));
        Assert.False(cut.Find("[data-testid=control]").HasAttribute("aria-invalid"));

        Submit(cut, Read(cut, "control", string.Empty, Native.ValueMissing));
        FormSubmitEventArgs args = Assert.Single(cut.Instance.FormSubmits);
        Assert.Empty(args.Values);
    }

    [Fact(DisplayName = "re-registers field controls when they become enabled again")]
    [Trait("Requirement", "FRM-FRM-04")]
    [Trait("Requirement", "FRM-EVT-04")]
    public void Re_registers_field_controls_when_they_become_enabled_again()
    {
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.ControlDisabled);

        Submit(cut, Read(cut, "control", string.Empty, Native.ValueMissing));
        Assert.Empty(cut.Instance.FormSubmits);
        Assert.Equal("true", cut.Find("[data-testid=control]").GetAttribute("aria-invalid"));

        cut.Render(p => p.Add(x => x.Disabled, true));
        Submit(cut, Read(cut, "control", string.Empty, Native.ValueMissing));
        Assert.Empty(Assert.Single(cut.Instance.FormSubmits).Values);

        cut.Render(p => p.Add(x => x.Disabled, false));
        Submit(cut, Read(cut, "control", string.Empty, Native.ValueMissing));
        Assert.Single(cut.Instance.FormSubmits);
        Assert.Equal("true", cut.Find("[data-testid=control]").GetAttribute("aria-invalid"));

        host.Module.Control.Input(cut, "sent", Native.Valid);
        Submit(cut, Read(cut, "control", "sent"));
        Assert.Equal(2, cut.Instance.FormSubmits.Count);
        Assert.Equal("sent", cut.Instance.FormSubmits[^1].Values["control"]);
    }

    // The focus itself is the module's (L3, L4); here the answer names the invalid controls in registration order.
    [Fact(DisplayName = "blocks submit and focuses the first invalid field across custom and native validation")]
    [Trait("Requirement", "FRM-FRM-01")]
    [Trait("Requirement", "FRM-EVT-05")]
    [Trait("Requirement", "FRM-FOC-01")]
    public void Blocks_submit_across_custom_and_native_validation()
    {
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.CustomAndNative);

        FormSubmitAnswer answer = Submit(cut, Read(cut, "custom", string.Empty), Read(cut, "native", string.Empty, Native.ValueMissing));

        Assert.Empty(cut.Instance.FormSubmits);
        Assert.Equal("blocked", answer.Verdict);
        Assert.Equal([IdOf(cut, "custom"), IdOf(cut, "native")], answer.Focus);
    }

    // FRM-API-03 and FRM-EVT-03 re-cited (ADR 13 Amendments 2026-10-22): Base UI's title adds a NumberField (`quantity: 5`),
    // which arrives in M6; the port's title keeps its Field.Control half and adds an unnamed field, which submits nothing.
    [Fact(DisplayName = "runs OnFormSubmit with the named fields' values and a prevented submit event")]
    [Trait("Requirement", "FRM-API-03")]
    [Trait("Requirement", "FRM-EVT-01")]
    [Trait("Requirement", "FRM-EVT-03")]
    [Trait("Requirement", "FRM-EVT-04")]
    public void Runs_OnFormSubmit_with_the_named_fields_values()
    {
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.Values);

        FormSubmitAnswer answer = Submit(cut, Read(cut, "username", "alice132"), Read(cut, "unnamed", "unnamed"));

        FormSubmitEventArgs args = Assert.Single(cut.Instance.FormSubmits);
        Assert.Equal(["username"], args.Values.Keys);
        Assert.Equal("alice132", args.Values["username"]);
        Assert.Equal(EventReason.None, args.Details.Reason);
        Assert.True(args.Details.Event.DefaultPrevented);
        Assert.Equal("submit", args.Details.Event.Type);
        Assert.Equal("handled", answer.Verdict);
    }

    [Fact(DisplayName = "attaches the form module to the form element with the submit options")]
    [Trait("Verifies", "ADR06-3")]
    [Trait("Requirement", "FRM-EVT-01")]
    [Trait("Requirement", "FRM-DOM-02")]
    [Trait("Requirement", "FRM-DOM-03")]
    public void Attaches_the_form_module_to_the_form_element()
    {
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.Values);

        FormSubmitOptions options = Assert.IsType<FormSubmitOptions>(host.Module.FormElement.SubmitOptions);
        Assert.Equal(0, options.FocusRevision);

        // Design point F6 (settled by the orchestrator 2026-10-23): the form's token, never rendered, names it to its controls.
        Assert.False(string.IsNullOrEmpty(options.Token));
        Assert.All(host.Module.Controls, control => Assert.Equal(options.Token, control.Options!.FormId));
        Assert.False(cut.Find("form").HasAttribute("id"));
    }

    [Fact(DisplayName = "answers submit, handled or blocked, and counts every submission")]
    [Trait("Verifies", "ADR06-3")]
    [Trait("Requirement", "FRM-EVT-01")]
    [Trait("Requirement", "FRM-EVT-02")]
    [Trait("Requirement", "FRM-STA-03")]
    public void Answers_submit_handled_or_blocked_and_counts_every_submission()
    {
        List<string> order = [];
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.Callbacks, p => p
            .Add(x => x.OnSubmit, EventCallback.Factory.Create<FormSubmitEventArgs>(this, _ => order.Add("submit")))
            .Add(x => x.Validator, args => new((string?)args.Value == "bad" ? "error" : null)));

        Assert.Equal("submit", Submit(cut, Read(cut, "email", "good")).Verdict);
        Assert.Equal(["submit"], order);

        Assert.Equal("blocked", Submit(cut, Read(cut, "email", "bad")).Verdict);
        Assert.Equal(["submit"], order);
        Assert.Equal(2, cut.Instance.Form.SubmitCount);

        cut.Render(p => p.Add(x => x.OnFormSubmit, EventCallback.Factory.Create<FormSubmitEventArgs>(this, _ => order.Add("form submit"))));
        Assert.Equal("handled", Submit(cut, Read(cut, "email", "good")).Verdict);
        Assert.Equal(["submit", "submit", "form submit"], order);
        Assert.Equal(3, cut.Instance.Form.SubmitCount);
    }

    [Fact(DisplayName = "does not re-issue the submission when OnSubmit prevents it")]
    [Trait("Requirement", "FRM-EVT-02")]
    [Trait("Requirement", "FRM-API-04")]
    public void Does_not_re_issue_the_submission_when_OnSubmit_prevents_it()
    {
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.Callbacks, p => p
            .Add(x => x.OnSubmit, EventCallback.Factory.Create<FormSubmitEventArgs>(this, args => args.PreventNativeSubmit())));

        Assert.Equal("handled", Submit(cut, Read(cut, "email", "good")).Verdict);
    }

    // Design point F2 (raised with the orchestrator): the module reads every enrolled control in the submit task, so a value
    // a script wrote without an event is the one validated (FFI-EDGE-07, FFI-FRM-04).
    [Fact(DisplayName = "validates the value a script wrote without an event when the form submits")]
    [Trait("Requirement", "FFI-FRM-04")]
    [Trait("Requirement", "FFI-EDGE-07")]
    [Trait("Requirement", "FRM-FRM-01")]
    public void Validates_the_value_a_script_wrote_without_an_event()
    {
        List<object?> validated = [];
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.Callbacks, p => p
            .Add(x => x.Validator, args => { validated.Add(args.Value); return new((string?)args.Value == "bad" ? "error" : null); }));

        FormSubmitAnswer answer = Submit(cut, Read(cut, "email", "bad"));

        Assert.Equal(["bad"], validated);
        Assert.Equal("blocked", answer.Verdict);
    }

    [Fact(DisplayName = "asks the module to focus the first invalid field on the first change of the errors after a passed submission")]
    [Trait("Requirement", "FRM-FOC-02")]
    [Trait("Requirement", "FRM-STA-04")]
    [Trait("Requirement", "FFI-FOC-03")]
    public void Asks_the_module_to_focus_after_a_passed_submission()
    {
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.Callbacks);
        Attachment form = new(host);

        // A change of the errors before any passed submission focuses nothing.
        cut.Render(p => p.Add(x => x.Errors, new FormErrors()));
        Assert.Equal(0, form.FocusRevision);

        Assert.Equal("submit", Submit(cut, Read(cut, "email", "a"), Read(cut, "name", "b")).Verdict);
        cut.Render(p => p.Add(x => x.Errors, new FormErrors { ["email"] = "Email is taken" }));
        Assert.Equal(1, form.FocusRevision);
        Assert.Equal([IdOf(cut, "email")], form.Focus);

        cut.Render(p => p.Add(x => x.Errors, new FormErrors { ["name"] = "Name is taken" }));
        Assert.Equal(1, form.FocusRevision);
    }

    // SliderRoot.test.tsx "submits clamped range slider values to onFormSubmit", FRM-EVT-03's Slider clause (M6 track 4,
    // issue 275): the Slider's own context stands in for the `slider` and `form` modules (SliderTestContext), and its
    // submit request reads every thumb input as a valid control. The field's value is the normalized list, clamped to
    // [20, 40], and the reason is `none`. The Slider family's copy is in SliderFormTests.
    [Fact(DisplayName = "submits clamped range slider values to onFormSubmit")]
    [Trait("Requirement", "FRM-EVT-03")]
    [Trait("Requirement", "FRM-EVT-04")]
    public async Task Submits_clamped_range_slider_values_to_onFormSubmit()
    {
        using SliderTestContext slider = new();
        List<FormSubmitEventArgs> submits = [];
        IRenderedComponent<SliderHost> cut = slider.Context.Render<SliderHost>(p => p.AddChildContent(SliderTestContext.Part<Form>(f => f
            .Add(x => x.OnFormSubmit, EventCallback.Factory.Create<FormSubmitEventArgs>(this, submits.Add))
            .AddChildContent(SliderTestContext.Part<FieldRoot>(r => r
                .Add(x => x.Name, "slider")
                .AddChildContent(SliderTestContext.Part<SliderRoot>(s => s
                    .Add(x => x.DefaultValues, new double[] { 19, 41 })
                    .Add(x => x.Min, 20)
                    .Add(x => x.Max, 40)
                    .AddChildContent(SliderTestContext.Part<SliderControl>(c => c.AddChildContent(SliderTestContext.Fragments(
                        SliderTestContext.Thumb(0),
                        SliderTestContext.Thumb(1))))))))))));

        await slider.SubmitAsync(cut);

        FormSubmitEventArgs submit = Assert.Single(submits);
        KeyValuePair<string, object?> value = Assert.Single(submit.Values);
        Assert.Equal("slider", value.Key);
        Assert.Equal([20, 40], Assert.IsAssignableFrom<IReadOnlyList<double>>(value.Value));
        Assert.Equal(EventReason.None, submit.Details.Reason);
        Assert.True(submit.Details.Event.DefaultPrevented);
    }

    // FRM-EVT-02, FRM-EVT-03 (the field and form audit's F8): Base UI's handlers run inside the submit event, so a throw
    // surfaces as an uncaught error. The consumer's callbacks ran inside the module's invocation, whose rejection the
    // module discarded; they now reach the form's error boundary, as a validator's do (ADR 16 rule 8), and the module is
    // answered "handled".
    [Theory(DisplayName = "port: an exception thrown by OnSubmit or OnFormSubmit reaches the error boundary")]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Requirement", "FRM-EVT-02")]
    [Trait("Requirement", "FRM-EVT-03")]
    public void An_exception_thrown_by_OnSubmit_or_OnFormSubmit_reaches_the_error_boundary(bool formSubmit)
    {
        EventCallback<FormSubmitEventArgs> throwing = EventCallback.Factory.Create<FormSubmitEventArgs>(this, (Action<FormSubmitEventArgs>)(_ => throw new InvalidOperationException("submit failed")));
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.Boundary, p =>
        {
            if (formSubmit)
            {
                p.Add(x => x.OnFormSubmit, throwing);
            }
            else
            {
                p.Add(x => x.OnSubmit, throwing);
            }
        });

        FormSubmitAnswer answer = Submit(cut, Read(cut, "name", "Alice"));

        Assert.Equal(FormSubmitAnswer.HandledVerdict, answer.Verdict);
        Assert.Equal("submit failed", cut.Find("[data-testid=caught]").TextContent);
    }

    // FRM-EVT-01, FRM-EVT-02 (the review of the field and form audit, item 1): Base UI runs onSubmit once per submission.
    // On Server the module may ask again when a control changed during the round trip, so the request validates and runs
    // no callback, answering "proceed"; the commit, sent when nothing changed since the read, runs OnSubmit once.
    [Fact(DisplayName = "port: on Server a request runs no callback and its commit runs OnSubmit once")]
    [Trait("Requirement", "FRM-EVT-01")]
    [Trait("Requirement", "FRM-EVT-02")]
    public void On_Server_a_request_runs_no_callback_and_its_commit_runs_OnSubmit_once()
    {
        host.UseServerRuntime();
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.Unmount);
        host.Module.Settle(cut);

        FormSubmitAnswer request = Submit(cut, Read(cut, "name", "Alice"), Read(cut, "email", "a@b.co"));
        Assert.Equal("proceed", request.Verdict);
        Assert.Empty(cut.Instance.Submits);

        FormSubmitAnswer commit = host.Module.FormElement.Commit(cut);
        Assert.Equal(FormSubmitAnswer.SubmitVerdict, commit.Verdict);
        Assert.Single(cut.Instance.Submits);
    }

    // FRM-EVT-01, FRM-EVT-02 (the security review of the two phases): on Server the browser can invoke OnSubmitCommit
    // itself, and server-side validation is the trust boundary. A commit runs the callbacks only as the single use of a
    // request whose validation passed; without one it runs the request's steps, and answers as a request does.
    [Fact(DisplayName = "port: a commit without a request that passed validation runs no callback")]
    [Trait("Requirement", "FRM-EVT-01")]
    [Trait("Requirement", "FRM-EVT-02")]
    public void A_commit_without_a_request_that_passed_validation_runs_no_callback()
    {
        host.UseServerRuntime();
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.Unmount);
        host.Module.Settle(cut);

        FormSubmitAnswer unasked = host.Module.FormElement.Commit(cut);
        Assert.Equal("proceed", unasked.Verdict);
        Assert.Empty(cut.Instance.Submits);

        Assert.Equal(FormSubmitAnswer.SubmitVerdict, host.Module.FormElement.Commit(cut).Verdict);
        Assert.Single(cut.Instance.Submits);

        Assert.Equal("proceed", host.Module.FormElement.Commit(cut).Verdict);
        Assert.Single(cut.Instance.Submits);
    }

    // FRM-EVT-01, FRM-EVT-02 (the security review of the two phases): a field's value that changed after the request's
    // validation voids the request's commit, which then validates again and runs no callback.
    [Fact(DisplayName = "port: a commit after a field's value changed since its request runs no callback")]
    [Trait("Requirement", "FRM-EVT-01")]
    [Trait("Requirement", "FRM-EVT-02")]
    public void A_commit_after_a_fields_value_changed_since_its_request_runs_no_callback()
    {
        host.UseServerRuntime();
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.Unmount);
        host.Module.Settle(cut);

        Assert.Equal("proceed", Submit(cut, Read(cut, "name", "Alice"), Read(cut, "email", "a@b.co")).Verdict);
        host.Module.Controls[0].Input(cut, "Bob");

        Assert.Equal("proceed", host.Module.FormElement.Commit(cut).Verdict);
        Assert.Empty(cut.Instance.Submits);
        Assert.Equal(FormSubmitAnswer.SubmitVerdict, host.Module.FormElement.Commit(cut).Verdict);
        Assert.Equal("Bob", Assert.Single(cut.Instance.Submits).Values["name"]);
    }

    // FRM-EVT-01, FRM-EVT-02 (the re-review of the two phases, gap A): a checkbox's change clears the form's error and
    // waits for its hidden input's refresh before it reaches validation, while its C# value has already changed. A commit
    // in that window must not run the callbacks; it validates the field's new value instead.
    [Fact(DisplayName = "port: a commit while a field's change waits for its refresh runs no callback")]
    [Trait("Requirement", "FRM-EVT-01")]
    [Trait("Requirement", "FRM-EVT-02")]
    public async Task A_commit_while_a_fields_change_waits_for_its_refresh_runs_no_callback()
    {
        host.UseServerRuntime();
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.Checkbox, p => p.Add(x => x.Checked, false));
        host.Module.Settle(cut);
        Assert.Equal("proceed", host.Module.FormElement.SubmitAll(cut).Verdict);

        cut.Render(p => p.Add(x => x.Checked, true));
        Task<FormSubmitAnswer> committing = host.Module.FormElement.StartCommit(cut);
        host.Module.Settle(cut);

        FormSubmitAnswer answer = await committing.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
        Assert.Equal("proceed", answer.Verdict);
        Assert.Empty(cut.Instance.Submits);

        // The module's read is older than the checked box, so it asks again before it commits.
        Assert.Equal("proceed", host.Module.FormElement.SubmitAll(cut).Verdict);
        Assert.Equal(FormSubmitAnswer.SubmitVerdict, host.Module.FormElement.Commit(cut).Verdict);
        Assert.Equal(true, Assert.Single(cut.Instance.Submits).Values["terms"]);
    }

    // FRM-EVT-01, FRM-EVT-02 (the re-review of the two phases, gap B): errors the form receives between a request that
    // passed and its commit (a server's answer to an earlier submission) make the commit validate again, which they block.
    [Fact(DisplayName = "port: a commit after the form's errors changed since its request runs no callback")]
    [Trait("Requirement", "FRM-EVT-01")]
    [Trait("Requirement", "FRM-EVT-02")]
    public void A_commit_after_the_forms_errors_changed_since_its_request_runs_no_callback()
    {
        host.UseServerRuntime();
        List<FormSubmitEventArgs> submits = [];
        EventCallback<FormSubmitEventArgs> onSubmit = EventCallback.Factory.Create<FormSubmitEventArgs>(this, submits.Add);
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.Callbacks, p => p.Add(x => x.OnSubmit, onSubmit));
        host.Module.Settle(cut);
        Assert.Equal("proceed", Submit(cut, Read(cut, "email", "a@b.co"), Read(cut, "name", "Ada")).Verdict);

        cut.Render(p => p.Add(x => x.Errors, new FormErrors { ["email"] = "Taken" }));

        Assert.Equal(FormSubmitAnswer.BlockedVerdict, host.Module.FormElement.Commit(cut).Verdict);
        Assert.Empty(submits);
    }

    // FFI-FRM-04, FFI-EVT-01 (the review of the field and form audit, item 2): on Server a submission waits for the refresh
    // of a control whose value C# holds ahead of its element (audit F4). A control that unmounts meanwhile never answers its
    // refresh; the submission must still answer.
    [Fact(DisplayName = "port: a submission answers when a control unmounts during its refresh")]
    [Trait("Requirement", "FRM-EVT-01")]
    [Trait("Requirement", "FFI-FRM-04")]
    public async Task A_submission_answers_when_a_control_unmounts_during_its_refresh()
    {
        host.UseServerRuntime();
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.Refresh, p => p.Add(x => x.Value, "1"));
        host.Module.Settle(cut);
        string id = IdOf(cut, "amount");
        cut.Render(p => p.Add(x => x.Value, "2"));

        Task<FormSubmitAnswer> submitting = host.Module.FormElement.StartSubmit(cut, null, new FormControlState { Id = id, Value = "1", Validity = Native.Valid });
        Assert.False(submitting.IsCompleted);
        cut.Render(p => p.Add(x => x.Checked, false));

        FormSubmitAnswer answer = await submitting.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
        Assert.Equal("proceed", answer.Verdict);
    }

    // FFI-FRM-04, FFI-EVT-01 (the review of the field and form audit, item 2): a refresh that never ends (an element gone
    // without its part, an update lost) does not stall the submission: after the form's bound, 5 seconds of its
    // TimeProvider, it validates the value C# holds.
    [Fact(DisplayName = "port: a submission answers after its bound when a control's refresh never ends")]
    [Trait("Requirement", "FRM-EVT-01")]
    [Trait("Requirement", "FFI-FRM-04")]
    public async Task A_submission_answers_after_its_bound_when_a_controls_refresh_never_ends()
    {
        host.UseServerRuntime();
        IRenderedComponent<FormSubmitScenarios> cut = Render(Scenario.Refresh, p => p.Add(x => x.Value, "1"));
        host.Module.Settle(cut);
        string id = IdOf(cut, "amount");
        cut.Render(p => p.Add(x => x.Value, "2"));

        int updates = host.UpdateOptions().Count;

        Task<FormSubmitAnswer> submitting = host.Module.FormElement.StartSubmit(cut, null, new FormControlState { Id = id, Value = "1", Validity = Native.Valid });
        // The refresh's update is sent, then the wait on it starts in the same dispatcher turn.
        cut.WaitForAssertion(() => Assert.True(host.UpdateOptions().Count > updates));
        await cut.InvokeAsync(() => { });
        host.Clock.Advance(TimeSpan.FromSeconds(4));
        Assert.False(submitting.IsCompleted);
        host.Clock.Advance(TimeSpan.FromSeconds(1));

        FormSubmitAnswer answer = await submitting.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
        Assert.Equal("proceed", answer.Verdict);
    }

    private IRenderedComponent<FormSubmitScenarios> Render(Scenario scenario, Action<ComponentParameterCollectionBuilder<FormSubmitScenarios>>? parameters = null) =>
        Context.Render<FormSubmitScenarios>(p =>
        {
            p.Add(x => x.Scenario, scenario);
            parameters?.Invoke(p);
        });

    private FormSubmitAnswer Submit(IRenderedComponent<FormSubmitScenarios> cut, params FormControlState[] controls) =>
        host.Module.FormElement.Submit(cut, null, controls);

    private static string IdOf(IRenderedComponent<FormSubmitScenarios> cut, string testId) => cut.Find($"[data-testid={testId}]").GetAttribute("id")!;

    private static FormControlState Read(IRenderedComponent<FormSubmitScenarios> cut, string testId, string value, NativeValidity? validity = null) =>
        new() { Id = IdOf(cut, testId), Value = value, Validity = validity ?? Native.Valid };

    /// <summary>The form element's latest submit options, as the module last received them.</summary>
    private sealed class Attachment(FieldTestContext host)
    {
        private FormSubmitOptions Latest => host.Module.FormElement.SubmitUpdates() is { Count: > 0 } updates ? updates[^1] : host.Module.FormElement.SubmitOptions!;

        public int FocusRevision => Latest.FocusRevision;

        public IReadOnlyList<string>? Focus => Latest.Focus;
    }
}
