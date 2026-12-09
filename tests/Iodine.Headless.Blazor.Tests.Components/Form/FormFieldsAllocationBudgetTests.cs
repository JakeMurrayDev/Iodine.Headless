using System.Text.Json;
using Iodine.Headless.Blazor.Interop;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// ADR 16 rule 7 for a field among many (the field and form audit's F12): a keystroke on a field with no validator, in
/// onChange mode inside a form of twenty fields, from the form module's report to the end of its handling, measured on the
/// renderer's dispatcher. The commit reads its native state and publishes; with no validator it builds no form values,
/// which would cost one array of twenty entries per keystroke. The budget was taken from the first measurement and only
/// tightens.
/// </summary>
[Collection(AllocationBudgetsCollection.Name)]
public sealed class FormFieldsAllocationBudgetTests : IDisposable
{
    // First measurement 2026-12-01 (arm64, .NET 11, Release, 3 runs): 1160 bytes, the report's deserialization (the report,
    // its validity and event snapshot, the value string), the handler's task and the commit's validity records. Before the
    // field skipped the values for no validator: 3152 bytes.
    private const long KeystrokeBudgetBytes = 1160;

    private const int Fields = 20;

    private readonly FieldTestContext host = new();

    /// <inheritdoc />
    public void Dispose() => host.Dispose();

    [Fact(DisplayName = "port: a keystroke on a validator-less field of a twenty-field form in onChange mode stays within its budget")]
    [Trait("Requirement", "ADR16-7")]
    [Trait("Requirement", "FFI-FRM-01")]
    public void A_keystroke_on_a_validator_less_field_of_a_twenty_field_form_stays_within_its_budget()
    {
        IRenderedComponent<Form> cut = host.Context.Render<Form>(p => p
            .Add(x => x.ValidationMode, ValidationMode.OnChange)
            .AddChildContent(builder =>
            {
                for (int i = 0; i < Fields; i++)
                {
                    builder.OpenComponent<FieldRoot>(0);
                    builder.SetKey(i);
                    builder.AddComponentParameter(1, nameof(FieldRoot.Name), $"field{i}");
                    builder.AddComponentParameter(2, nameof(FieldRoot.ChildContent), (RenderFragment)(inner =>
                    {
                        inner.OpenComponent<FieldControl>(0);
                        inner.CloseComponent();
                    }));
                    builder.CloseComponent();
                }
            }));
        FormTwin twin = host.Module.Controls[0].Twin!;
        string[] reports = [.. Enumerable.Range(1, 30).Select(i => Report(new string('a', i)))];
        for (int i = 0; i < 25; i++)
        {
            string json = reports[i];
            cut.InvokeAsync(() => twin.OnControlReport(json));
        }

        long allocated = 0;
        cut.InvokeAsync(() => allocated = AllocationSampler.LeastOfFive(run => twin.OnControlReport(reports[25 + run])));

        AllocationSampler.AssertWithinBudget(allocated, KeystrokeBudgetBytes, "a keystroke on a field among twenty");
    }

    private static string Report(string value) => JsonSerializer.Serialize(
        new FormControlReport
        {
            Type = "input",
            Value = value,
            Validity = NativeValidity.Default,
            Event = new EventSnapshot { Kind = EventKind.InputEvent, Type = "input", Target = new EventTargetInfo { TagName = "INPUT" } },
        },
        IodineJsonContext.Default.FormControlReport);
}
