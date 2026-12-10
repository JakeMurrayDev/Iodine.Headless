using Iodine.Headless.Blazor.Interop;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using AccountModel = Iodine.Headless.Blazor.Tests.Components.FormValidatorScenarios.AccountModel;
using Line = Iodine.Headless.Blazor.Tests.Components.FormValidatorScenarios.Line;
using Scenario = Iodine.Headless.Blazor.Tests.Components.FormValidatorScenarios.ValidatorScenario;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// ADR 19 at L2: a validator component of another assembly registers through the public host, the form calls it at the
/// field's validation points and at submission, and its messages reach fields by identifier or name, the summary otherwise.
/// A port addition: Base UI has no external validators, so every title is the port's.
/// </summary>
public sealed class FormValidatorTests : IDisposable
{
    private readonly FieldTestContext host = new();
    private readonly ScriptedValidator validator = new();
    private readonly AccountModel model = new();
    private readonly Dictionary<string, FormModuleStandIn.Attached> controls = new(StringComparer.Ordinal);

    private BunitContext Context => host.Context;

    private FieldIdentifier Email => new(model, nameof(AccountModel.Email));

    private FieldIdentifier Password => new(model, nameof(AccountModel.Password));

    /// <inheritdoc />
    public void Dispose() => host.Dispose();

    [Fact(DisplayName = "port: a validator component in another assembly receives the form's host, and none outside a form")]
    [Trait("Verifies", "ADR19-1")]
    public void A_validator_component_receives_the_host_only_inside_a_form()
    {
        IRenderedComponent<FormValidatorScenarios> inside = Render(Scenario.Account);
        Assert.NotNull(inside.FindComponent<FormValidatorProbe>().Instance.ReceivedHost);

        IRenderedComponent<FormValidatorScenarios> outside = Render(Scenario.Outside);
        Assert.Null(outside.FindComponent<FormValidatorProbe>().Instance.ReceivedHost);
    }

    [Fact(DisplayName = "port: rows bound in a loop each match their own messages")]
    [Trait("Verifies", "ADR19-2")]
    public async Task Rows_bound_in_a_loop_each_match_their_own_messages()
    {
        Line[] lines = [new(0), new(1), new(2)];
        validator.Respond = _ =>
        {
            FormValidationResult result = new();
            result.Add(new FieldIdentifier(lines[1], nameof(Line.Sku)), "Unknown SKU");
            return result;
        };
        IRenderedComponent<FormValidatorScenarios> cut = Render(Scenario.Rows, p => p.Add(x => x.Lines, lines));

        await cut.InvokeAsync(() => cut.FindComponent<Form>().Instance.ValidateAsync());

        Assert.Empty(cut.FindAll("[data-testid=sku-error-0]"));
        Assert.Equal("Unknown SKU", cut.Find("[data-testid=sku-error-1]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=sku-error-2]"));
        Assert.Equal("true", cut.Find("[data-testid=sku-1]").GetAttribute("aria-invalid"));
        Assert.False(cut.Find("[data-testid=sku-0]").HasAttribute("aria-invalid"));
    }

    [Fact(DisplayName = "port: a row that is a struct is refused, as EditForm refuses it")]
    [Trait("Verifies", "ADR19-2")]
    public void A_struct_row_is_refused()
    {
        Assert.ThrowsAny<ArgumentException>(() => Render(Scenario.StructRow));
    }

    [Fact(DisplayName = "port: a Change pass raises messages only on its own field")]
    [Trait("Coverage", "adr-19-decision-3")]
    public void A_change_pass_raises_messages_only_on_its_own_field()
    {
        validator.Respond = _ => Errors((Email, "Email is required"), (Password, "Password is too short"));
        IRenderedComponent<FormValidatorScenarios> cut = Render(Scenario.Account);

        ControlOf(cut, "password").Input(cut, "abc");

        FormValidationRequest request = Assert.Single(validator.Requests);
        Assert.Equal(FormValidationTrigger.Change, request.Trigger);
        Assert.True(request.IsFieldScoped);
        Assert.Equal(Password, request.Field);
        Assert.Equal("Password is too short", cut.Find("[data-testid=password-error]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=email-error]"));
    }

    [Fact(DisplayName = "port: a whole-form pass raises messages on every field and a complete result retires them elsewhere")]
    [Trait("Coverage", "adr-19-decision-4")]
    public async Task A_complete_result_retires_messages_outside_its_scope()
    {
        validator.Respond = _ => Errors((Email, "Email is required"), (Password, "Password is too short"));
        IRenderedComponent<FormValidatorScenarios> cut = Render(Scenario.Account);
        await cut.InvokeAsync(() => cut.Instance.Form!.ValidateAsync());
        Assert.Equal("Email is required", cut.Find("[data-testid=email-error]").TextContent);
        Assert.Equal("Password is too short", cut.Find("[data-testid=password-error]").TextContent);

        validator.Respond = _ => Errors((Password, "Password is too short"));
        ControlOf(cut, "password").Input(cut, "abcd");
        host.CompleteExits(cut);

        Assert.Empty(cut.FindAll("[data-testid=email-error]"));
        Assert.Equal("Password is too short", cut.Find("[data-testid=password-error]").TextContent);
    }

    [Fact(DisplayName = "port: an incomplete result replaces messages only inside its scope")]
    [Trait("Coverage", "adr-19-decision-4")]
    public async Task An_incomplete_result_replaces_messages_only_inside_its_scope()
    {
        validator.Respond = _ => Errors((Email, "Email is required"), (Password, "Password is too short"));
        IRenderedComponent<FormValidatorScenarios> cut = Render(Scenario.Account);
        await cut.InvokeAsync(() => cut.Instance.Form!.ValidateAsync());

        validator.Respond = _ => new FormValidationResult { IsComplete = false };
        ControlOf(cut, "password").Input(cut, "long enough");
        host.CompleteExits(cut);

        Assert.Equal("Email is required", cut.Find("[data-testid=email-error]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=password-error]"));
    }

    [Fact(DisplayName = "port: a name key matches the field of that name")]
    [Trait("Coverage", "adr-19-decision-4")]
    public async Task A_name_key_matches_the_field_of_that_name()
    {
        validator.Respond = _ =>
        {
            FormValidationResult result = new();
            result.Add("nickname", "Taken");
            return result;
        };
        IRenderedComponent<FormValidatorScenarios> cut = Render(Scenario.Account);

        await cut.InvokeAsync(() => cut.Instance.Form!.ValidateAsync("nickname"));

        FormValidationRequest request = Assert.Single(validator.Requests);
        Assert.Equal(FormValidationTrigger.Validate, request.Trigger);
        Assert.Equal("nickname", request.FieldName);
        Assert.Equal("Taken", cut.Find("[data-testid=nickname-error]").TextContent);
    }

    [Fact(DisplayName = "port: each validator is its own source, and removing one removes its messages")]
    [Trait("Coverage", "adr-19-decision-4")]
    public async Task Each_validator_is_its_own_source()
    {
        ScriptedValidator second = new() { Respond = _ => Errors((Email, "Domain not allowed")) };
        validator.Respond = _ => Errors((Email, "Email is required"));
        IRenderedComponent<FormValidatorScenarios> cut = Render(Scenario.Account, p => p.Add(x => x.Second, second));
        await cut.InvokeAsync(() => cut.Instance.Form!.ValidateAsync());
        Assert.Equal(2, cut.FindAll("[data-testid=email-error] li").Count);

        cut.Render(p => p.Add(x => x.Second, (IFormValidator?)null));

        Assert.Equal("Email is required", cut.Find("[data-testid=email-error]").TextContent);
    }

    [Fact(DisplayName = "port: a warning is carried to the field's validity and never makes it invalid")]
    [Trait("Coverage", "adr-19-decision-7")]
    public async Task A_warning_never_makes_the_field_invalid()
    {
        validator.Respond = _ =>
        {
            FormValidationResult result = new();
            result.Add(Email, "Looks like a typo", MessageSeverity.Warning);
            return result;
        };
        IRenderedComponent<FormValidatorScenarios> cut = Render(Scenario.Account);

        await cut.InvokeAsync(() => cut.Instance.Form!.ValidateAsync());

        Assert.Equal(["Looks like a typo"], cut.Instance.EmailValidity[^1].Warnings);
        Assert.Empty(cut.FindAll("[data-testid=email-error]"));
        Assert.False(cut.Find("[data-testid=email-root]").HasAttribute("data-invalid"));
        Assert.False(cut.Find("[data-testid=email]").HasAttribute("aria-invalid"));
        Assert.Equal(FormSubmitAnswer.HandledVerdict, Submit(cut).Verdict);
        Assert.Single(cut.Instance.FormSubmits);
    }

    [Fact(DisplayName = "port: a form-level error renders in the summary, blocks submission and focuses the summary")]
    [Trait("Coverage", "adr-19-decision-6")]
    public void A_form_level_error_blocks_and_focuses_the_summary()
    {
        validator.Respond = request =>
        {
            FormValidationResult result = new();
            result.AddFormMessage("End must be after start");
            result.Add("missing", "Nobody shows this");
            return result;
        };
        IRenderedComponent<FormValidatorScenarios> cut = Render(Scenario.Account);
        Assert.Empty(cut.FindAll("[data-testid=summary]"));

        FormSubmitAnswer answer = Submit(cut);

        Assert.Equal(FormSubmitAnswer.BlockedVerdict, answer.Verdict);
        Assert.Empty(cut.Instance.FormSubmits);
        var summary = cut.Find("[data-testid=summary]");
        Assert.Equal("-1", summary.GetAttribute("tabindex"));
        Assert.Equal(2, summary.QuerySelectorAll("li").Length);
        Assert.Equal([summary.GetAttribute("id")!], answer.Focus);
    }

    [Fact(DisplayName = "port: a summary error blocks submission when no summary is rendered, and nothing is focused")]
    [Trait("Coverage", "adr-19-decision-6")]
    public void A_summary_error_blocks_without_a_rendered_summary()
    {
        validator.Respond = _ =>
        {
            FormValidationResult result = new();
            result.AddFormMessage("End must be after start");
            return result;
        };
        IRenderedComponent<FormValidatorScenarios> cut = Render(Scenario.Account, p => p.Add(x => x.Summary, false));

        FormSubmitAnswer answer = Submit(cut);

        Assert.Equal(FormSubmitAnswer.BlockedVerdict, answer.Verdict);
        Assert.Empty(answer.Focus!);
    }

    [Fact(DisplayName = "port: form-level messages are raised only by whole-form passes")]
    [Trait("Coverage", "adr-19-decision-6")]
    public void Form_level_messages_are_raised_only_by_whole_form_passes()
    {
        validator.Respond = _ =>
        {
            FormValidationResult result = new();
            result.AddFormMessage("End must be after start");
            return result;
        };
        IRenderedComponent<FormValidatorScenarios> cut = Render(Scenario.Account);

        ControlOf(cut, "email").Input(cut, "a@b.c");

        Assert.Single(validator.Requests);
        Assert.Empty(cut.FindAll("[data-testid=summary]"));
    }

    [Fact(DisplayName = "port: a submission waits for a pending validator and is blocked by its error")]
    [Trait("Coverage", "adr-19-decision-5")]
    public async Task A_submission_waits_for_a_pending_validator_and_is_blocked_by_its_error()
    {
        validator.Hold = true;
        validator.Respond = _ => Errors((Email, "Email is required"));
        IRenderedComponent<FormValidatorScenarios> cut = Render(Scenario.Account);

        Task<FormSubmitAnswer> submitting = host.Module.FormElement.StartSubmit(cut);
        Assert.False(submitting.IsCompleted);
        Assert.True(cut.Find("[data-testid=form]").HasAttribute("data-validating"));

        await cut.InvokeAsync(validator.Release);

        Assert.Equal(FormSubmitAnswer.BlockedVerdict, (await submitting).Verdict);
        Assert.False(cut.Find("[data-testid=form]").HasAttribute("data-validating"));
        Assert.Equal("Email is required", cut.Find("[data-testid=email-error]").TextContent);
        Assert.Empty(cut.Instance.FormSubmits);
    }

    [Fact(DisplayName = "port: a submission whose validator waited and passed takes the two phases")]
    [Trait("Coverage", "adr-19-decision-5")]
    public async Task A_submission_whose_validator_waited_takes_the_two_phases()
    {
        validator.Hold = true;
        IRenderedComponent<FormValidatorScenarios> cut = Render(Scenario.Account);

        Task<FormSubmitAnswer> submitting = host.Module.FormElement.StartSubmit(cut);
        await cut.InvokeAsync(validator.Release);

        Assert.Equal(FormSubmitAnswer.ProceedVerdict, (await submitting).Verdict);
        Assert.Empty(cut.Instance.FormSubmits);
        host.Module.FormElement.Commit(cut);
        Assert.Single(cut.Instance.FormSubmits);
    }

    [Fact(DisplayName = "port: a second submission supersedes the one that waits, and the callbacks run once")]
    [Trait("Coverage", "adr-19-decision-5")]
    public async Task A_second_submission_supersedes_the_one_that_waits()
    {
        validator.Hold = true;
        IRenderedComponent<FormValidatorScenarios> cut = Render(Scenario.Account);

        Task<FormSubmitAnswer> first = host.Module.FormElement.StartSubmit(cut);
        Task<FormSubmitAnswer> second = host.Module.FormElement.StartSubmit(cut);

        Assert.True(validator.Tokens[0].IsCancellationRequested);
        Assert.Equal(FormSubmitAnswer.HandledVerdict, (await first).Verdict);
        Assert.Equal(FormSubmitAnswer.HandledVerdict, host.Module.FormElement.Commit(cut).Verdict);
        Assert.False(second.IsCompleted);

        await cut.InvokeAsync(validator.Release);
        Assert.Equal(FormSubmitAnswer.ProceedVerdict, (await second).Verdict);
        host.Module.FormElement.Commit(cut);
        Assert.Single(cut.Instance.FormSubmits);
    }

    [Fact(DisplayName = "port: a validator that throws reaches the error boundary and blocks the submission")]
    [Trait("Coverage", "adr-19-decision-5")]
    public async Task A_validator_that_throws_blocks_the_submission()
    {
        validator.Hold = true;
        IRenderedComponent<FormValidatorScenarios> cut = Render(Scenario.Account);
        Task<Exception> unhandled = Context.Renderer.UnhandledException;

        Task<FormSubmitAnswer> submitting = host.Module.FormElement.StartSubmit(cut);
        InvalidOperationException failure = new("validator failed");
        await cut.InvokeAsync(() => validator.Fail(failure));

        Assert.Equal(FormSubmitAnswer.BlockedVerdict, (await submitting).Verdict);
        Assert.Same(failure, await unhandled.WaitAsync(TimeSpan.FromSeconds(5), Xunit.TestContext.Current.CancellationToken));
        Assert.Empty(cut.Instance.FormSubmits);
    }

    [Fact(DisplayName = "port: every part of a field renders data-validating while its pass is pending")]
    [Trait("Coverage", "adr-19-decision-8")]
    public async Task Parts_render_data_validating_while_the_field_pass_is_pending()
    {
        validator.Hold = true;
        validator.Respond = _ => Errors((Email, "Email is taken"));
        IRenderedComponent<FormValidatorScenarios> cut = Render(Scenario.Account);

        ControlOf(cut, "email").Input(cut, "a@b.c");

        Assert.True(cut.Find("[data-testid=email-root]").HasAttribute("data-validating"));
        Assert.True(cut.Find("[data-testid=email]").HasAttribute("data-validating"));
        Assert.False(cut.Find("[data-testid=password-root]").HasAttribute("data-validating"));
        Assert.False(cut.Find("[data-testid=form]").HasAttribute("data-validating"));

        await cut.InvokeAsync(validator.Release);

        Assert.False(cut.Find("[data-testid=email-root]").HasAttribute("data-validating"));
        Assert.False(cut.Find("[data-testid=email-error]").HasAttribute("data-validating"));
        Assert.Equal("Email is taken", cut.Find("[data-testid=email-error]").TextContent);
    }

    [Fact(DisplayName = "port: a newer Change pass cancels the older one for the same field")]
    [Trait("Coverage", "adr-19-decision-3")]
    public void A_newer_change_pass_cancels_the_older_one()
    {
        validator.Hold = true;
        IRenderedComponent<FormValidatorScenarios> cut = Render(Scenario.Account);

        ControlOf(cut, "email").Input(cut, "a");
        ControlOf(cut, "email").Input(cut, "ab");

        Assert.Equal(2, validator.Requests.Count);
        Assert.True(validator.Tokens[0].IsCancellationRequested);
        Assert.False(validator.Tokens[1].IsCancellationRequested);
    }

    [Fact(DisplayName = "port: in OnSubmit mode no Change pass runs before the first submission")]
    [Trait("Coverage", "adr-19-decision-3")]
    public void No_change_pass_runs_before_the_first_submission_in_OnSubmit_mode()
    {
        IRenderedComponent<FormValidatorScenarios> cut = Render(Scenario.Account, p => p.Add(x => x.Mode, ValidationMode.OnSubmit));

        ControlOf(cut, "email").Input(cut, "a");

        Assert.Empty(validator.Requests);
    }

    private static FormValidationResult Errors(params (FieldIdentifier Field, string Message)[] messages)
    {
        FormValidationResult result = new();
        foreach ((FieldIdentifier field, string message) in messages)
        {
            result.Add(field, message);
        }

        return result;
    }

    private static string IdOf(IRenderedComponent<FormValidatorScenarios> cut, string testId) => cut.Find($"[data-testid={testId}]").GetAttribute("id")!;

    private IRenderedComponent<FormValidatorScenarios> Render(Scenario scenario, Action<ComponentParameterCollectionBuilder<FormValidatorScenarios>>? parameters = null)
    {
        IRenderedComponent<FormValidatorScenarios> cut = Context.Render<FormValidatorScenarios>(p =>
        {
            p.Add(x => x.Scenario, scenario);
            p.Add(x => x.Validator, validator);
            p.Add(x => x.Model, model);
            parameters?.Invoke(p);
        });
        controls.Clear();
        if (scenario == Scenario.Account)
        {
            _ = ControlOf(cut, "email");
        }

        return cut;
    }

    private FormSubmitAnswer Submit(IRenderedComponent<FormValidatorScenarios> cut) => host.Module.FormElement.Submit(cut);

    // bUnit's markup keeps an element's reference id only until the element renders again, so the controls are found by
    // their ids once, right after the first render.
    private FormModuleStandIn.Attached ControlOf(IRenderedComponent<FormValidatorScenarios> cut, string testId)
    {
        if (controls.Count == 0)
        {
            foreach (FormModuleStandIn.Attached control in host.Module.Controls)
            {
                if (control.ElementId(cut) is { } id)
                {
                    controls[id] = control;
                }
            }
        }

        return controls[IdOf(cut, testId)];
    }
}
