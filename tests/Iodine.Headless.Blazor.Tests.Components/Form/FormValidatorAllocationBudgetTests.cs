using System.Text.Json;
using Iodine.Headless.Blazor.Interop;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// ADR 19 verification item 6 under ADR 16 rule 7: a keystroke on a field in onChange mode with one registered external
/// validator, which answers synchronously with no message, from the form module's report to the end of its handling,
/// measured on the renderer's dispatcher. Beside the keystroke of <see cref="FormFieldsAllocationBudgetTests"/> it pays for
/// the pass: its request, its slot and the slot's cancellation source. The budget was taken from the first measurement and
/// only tightens.
/// </summary>
[Collection(AllocationBudgetsCollection.Name)]
public sealed class FormValidatorAllocationBudgetTests : IDisposable
{
    // First measurement 2026-12-10 (arm64, .NET 11, Release, 4 runs): 1424 bytes, the 1160 of the validator-less keystroke
    // and 264 for the pass (its request, the pass with its slot array, the slot and the slot's cancellation source). The
    // request builds no form values, which the validator does not read.
    private const long ChangePassBudgetBytes = 1424;

    private const int Fields = 20;

    private readonly FieldTestContext host = new();

    /// <inheritdoc />
    public void Dispose() => host.Dispose();

    [Fact(DisplayName = "port: a Change pass with one registered validator stays within its budget")]
    [Trait("Verifies", "ADR19-6")]
    [Trait("Requirement", "ADR16-7")]
    public void A_change_pass_with_one_registered_validator_stays_within_its_budget()
    {
        EmptyValidator validator = new();
        IRenderedComponent<Form> cut = host.Context.Render<Form>(p => p
            .Add(x => x.ValidationMode, ValidationMode.OnChange)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<FormValidatorProbe>(0);
                builder.AddComponentParameter(1, nameof(FormValidatorProbe.Validator), validator);
                builder.CloseComponent();
                for (int i = 0; i < Fields; i++)
                {
                    builder.OpenComponent<FieldRoot>(2);
                    builder.SetKey(i);
                    builder.AddComponentParameter(3, nameof(FieldRoot.Name), $"field{i}");
                    builder.AddComponentParameter(4, nameof(FieldRoot.ChildContent), (RenderFragment)(inner =>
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

        Assert.Equal(30, validator.Calls);
        AllocationSampler.AssertWithinBudget(allocated, ChangePassBudgetBytes, "a keystroke whose field runs a Change pass");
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

    /// <summary>A validator that answers at once with one cached result that holds no message.</summary>
    private sealed class EmptyValidator : IFormValidator
    {
        private readonly FormValidationResult result = new();

        public int Calls { get; private set; }

        public ValueTask<FormValidationResult> ValidateAsync(FormValidationRequest request, CancellationToken cancellationToken)
        {
            Calls++;
            return new ValueTask<FormValidationResult>(result);
        }
    }
}
