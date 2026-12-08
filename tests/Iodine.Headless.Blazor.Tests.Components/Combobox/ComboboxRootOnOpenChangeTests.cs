using Bunit;
using Microsoft.AspNetCore.Components;

// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests.Components;

// CMB-API-07 and EVT-01 at L2 (ComboboxRoot.test.tsx, describe "prop: onOpenChange"): the callback reports the open of a press
// of the input and the close of an outside press, both the `interactions` module's reports.
/// <summary>ComboboxRoot's OnOpenChange at L2.</summary>
public sealed class ComboboxRootOnOpenChangeTests : IDisposable
{
    private readonly ComboboxTestContext test = new();

    /// <inheritdoc />
    public void Dispose() => test.Dispose();

    // ComboboxRoot.test.tsx (2026-11-30, M6 lane B, issue 467): a canceled close after a selection leaves the popup open,
    // and the input inside it keeps filtering.
    [Fact(DisplayName = "keeps filtering responsive when the selection close is canceled")]
    [Trait("Requirement", "CMB-EVT-07")]
    [Trait("Requirement", "CMB-STA-21")]
    [Trait("Coverage", "issue-467")]
    public async Task Keeps_filtering_responsive_when_the_selection_close_is_canceled()
    {
        IRenderedComponent<ComboboxPopupInputHost<string>> cut = test.Context.Render<ComboboxPopupInputHost<string>>(p => p
            .Add(x => x.RootParameters, new Dictionary<string, object?>
            {
                ["Items"] = (IReadOnlyList<string>)["Apple", "Apricot", "Banana"],
                ["OnOpenChange"] = EventCallback.Factory.Create<ValueChangeEventArgs<bool>>(this, args =>
                {
                    if (!args.Value)
                    {
                        args.Details.Cancel();
                    }
                }),
            })
            .Add(x => x.TriggerContent, (RenderFragment)(value =>
            {
                value.OpenComponent<ComboboxValue<string>>(0);
                value.AddComponentParameter(1, "Placeholder", (RenderFragment)(text => text.AddContent(0, "Select a fruit")));
                value.CloseComponent();
            })));
        ComboboxStore store = cut.Instance.Root!.Store;

        await test.PressAsync(cut, "[data-testid=trigger]", "trigger-press");
        await test.TypeEachAsync(cut, "ap");
        await test.ClickOptionNamedAsync(cut, "Apple");

        Assert.True(store.IsOpen);
        Assert.Equal("Apple", cut.Find("[data-testid=trigger]").TextContent);

        await test.InputAsync(cut, string.Empty);
        await test.TypeEachAsync(cut, "ba");

        Assert.Equal(["Banana"], cut.OptionTexts());
    }

    [Fact(DisplayName = "fires when opening and closing")]
    [Trait("Requirement", "CMB-API-07")]
    [Trait("Requirement", "CMB-EVT-01")]
    public async Task Fires_when_opening_and_closing()
    {
        IRenderedComponent<ComboboxHarness> cut = test.Context.Render<ComboboxHarness>(p => p
            .Add(x => x.StaticItems, ["a"])
            .Add(x => x.Extra, Trigger));

        await test.PressAsync(cut, "[data-testid=input]", "input-press");
        Assert.NotEmpty(cut.Instance.OpenChanges);
        Assert.True(cut.Instance.OpenChanges[^1].Open);

        await test.DismissAsync(cut, "outside-press");
        Assert.False(cut.Instance.OpenChanges[^1].Open);
    }

    private static RenderFragment Trigger => builder =>
    {
        builder.OpenComponent<ComboboxTrigger>(0);
        builder.AddComponentParameter(1, "data-testid", "trigger");
        builder.AddComponentParameter(2, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Open")));
        builder.CloseComponent();
    };
}
