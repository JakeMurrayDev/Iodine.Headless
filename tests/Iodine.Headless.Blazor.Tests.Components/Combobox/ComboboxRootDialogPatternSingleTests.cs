using Bunit;

// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests.Components;

// CMB-API-23 and STA-28 at L2 (ComboboxRoot.test.tsx, describe "dialog pattern > single"): an inline Input saves its highlight
// when focus leaves it, clears it, and restores it when focus returns within the same open cycle (ComboboxInput.tsx:188-216,
// the Input's own onBlur and onFocus). Base UI fires the focus events itself; here they are the Input's Blazor events.
/// <summary>ComboboxRoot inline in a Dialog, single selection, at L2.</summary>
public sealed class ComboboxRootDialogPatternSingleTests : IDisposable
{
    private readonly ComboboxTestContext test = new();

    /// <inheritdoc />
    public void Dispose() => test.Dispose();

    // ComboboxRoot.test.tsx's `dialog pattern > single` (2026-11-30, M6 lane B, issue 467): DialogSingleCombobox closed on
    // mount; a selection closes the dialog (its onValueChange), and the reopened input starts empty with every item listed.
    [Fact(DisplayName = "clears the filter input when re-opening after a selection")]
    [Trait("Requirement", "CMB-STA-21")]
    [Trait("Coverage", "issue-467")]
    public async Task Clears_the_filter_input_when_reopening_after_a_selection()
    {
        IRenderedComponent<ComboboxDialogHost> cut = test.Context.Render<ComboboxDialogHost>(p => p
            .Add(x => x.Items, ["Apple", "Apricot", "Banana", "Grape", "Orange"])
            .Add(x => x.CloseOnValueChange, true));
        ComboboxStore store = cut.Instance.Root!.Store;
        await cut.InvokeAsync(() => cut.Instance.SetOpen(true));
        await test.EchoAsync(cut);

        await test.TypeEachAsync(cut, "ap");
        await test.ClickOptionNamedAsync(cut, "Apple");
        await test.CompleteCloseAsync(cut, store);
        Assert.False(cut.Instance.IsOpen);

        await cut.InvokeAsync(() => cut.Instance.SetOpen(true));
        await test.EchoAsync(cut);

        Assert.Equal(string.Empty, store.State.InputValue);
        Assert.Contains("Banana", cut.OptionTexts());
    }

    [Fact(DisplayName = "restores highlight when the input regains focus")]
    [Trait("Requirement", "CMB-API-23")]
    [Trait("Requirement", "CMB-STA-28")]
    public async Task Restores_highlight_when_the_input_regains_focus()
    {
        IRenderedComponent<ComboboxDialogHost> cut = test.Context.Render<ComboboxDialogHost>(p => p
            .Add(x => x.Items, ["Apple", "Apricot", "Banana", "Grape", "Orange"])
            .Add(x => x.DefaultOpen, true));
        ComboboxStore store = cut.Instance.Root!.Store;
        await cut.InvokeAsync(() => cut.Find("[data-testid=dialog-input]").Focus());

        await test.HighlightAsync(cut, 0, ComboboxRootBatchCSteps.ArrowDown);
        Assert.Equal("Apple", cut.HighlightedText(store));

        await cut.InvokeAsync(() => cut.Find("[data-testid=dialog-input]").Blur());
        await test.EchoAsync(cut);

        Assert.Null(store.State.ActiveIndex);

        await cut.InvokeAsync(() => cut.Find("[data-testid=dialog-input]").Focus());
        await test.EchoAsync(cut);

        Assert.Equal("Apple", cut.HighlightedText(store));
    }
}
