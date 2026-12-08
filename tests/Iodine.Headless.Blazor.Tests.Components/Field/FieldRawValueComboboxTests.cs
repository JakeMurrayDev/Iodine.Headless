using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Iodine.Headless.Blazor.Tests.Components;

// FFI-STA-04, FFI-STA-05 and FFI-FRM-29 over a control whose raw value is legitimately null (audit F3): a single Combobox
// with no default registers `null`, so the field's baseline is `null` (useFieldControlRegistration.ts:48-50, 90-99), not the
// empty string its form projection gives; a selection then a clear returns to it (AriaCombobox.tsx:584-591).
/// <summary>A Combobox's null raw value as the field's baseline, at L2.</summary>
public sealed class FieldRawValueComboboxTests : IDisposable
{
    private static readonly string[] s_fruits = ["apple", "banana", "cherry"];

    private readonly ComboboxTestContext test = new();

    /// <inheritdoc />
    public void Dispose() => test.Dispose();

    [Fact(DisplayName = "port: a Combobox cleared after a selection returns to its null initial value and is not dirty")]
    [Trait("Requirement", "FFI-STA-04")]
    [Trait("Requirement", "FFI-STA-05")]
    [Trait("Requirement", "FFI-FRM-29")]
    public async Task A_Combobox_cleared_after_a_selection_returns_to_its_null_initial_value()
    {
        IRenderedComponent<FieldRoot> cut = Render();
        Assert.False(cut.Find("[data-testid=field]").HasAttribute("data-dirty"));

        await cut.InvokeAsync(() => cut.Find("[data-testid=item-banana]").Click());
        Assert.True(cut.Find("[data-testid=field]").HasAttribute("data-dirty"));

        await cut.InvokeAsync(() => cut.Find("[data-testid=clear]").Click());

        Assert.False(cut.Find("[data-testid=field]").HasAttribute("data-dirty"));
    }

    private IRenderedComponent<FieldRoot> Render()
    {
        static void Extra(RenderTreeBuilder builder)
        {
            builder.OpenComponent<ComboboxClear>(0);
            builder.AddAttribute(1, "data-testid", "clear");
            builder.AddAttribute(2, nameof(ComboboxClear.KeepMounted), true);
            builder.CloseComponent();
        }

        void Content(RenderTreeBuilder builder)
        {
            builder.OpenComponent<ComboboxHarness>(0);
            builder.AddComponentParameter(1, nameof(ComboboxHarness.RootParameters), new Dictionary<string, object?> { ["DefaultOpen"] = true });
            builder.AddComponentParameter(2, nameof(ComboboxHarness.StaticItems), (IReadOnlyList<string>)s_fruits);
            builder.AddComponentParameter(3, nameof(ComboboxHarness.Extra), (RenderFragment)Extra);
            builder.CloseComponent();
        }

        return test.Context.Render<FieldRoot>(p =>
        {
            p.AddUnmatched("data-testid", "field");
            p.AddChildContent((RenderFragment)Content);
        });
    }
}
