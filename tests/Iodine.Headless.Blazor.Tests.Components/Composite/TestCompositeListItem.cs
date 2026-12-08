using System.Globalization;
using Iodine.Headless.Blazor.Rendering;
using Microsoft.AspNetCore.Components;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// A test-only item of a registration-only list (M3 track 1, E1): a <c>div</c> that composes
/// <see cref="CompositeListItemBehavior"/> as TabsPanel and AccordionItem will, and renders the index it reads as
/// <c>data-index</c>. Outside a list it is inert.
/// </summary>
internal sealed class TestCompositeListItem : PartBase<EmptyState>
{
    private CompositeListItemBehavior? behavior;

    [CascadingParameter]
    private CompositeListContext? ListContext { get; set; }

    public int Index => behavior!.Index;

    /// <summary>Gets or sets the explicit index the item registers with.</summary>
    [Parameter]
    public int? ExplicitIndex { get; set; }

    /// <summary>Gets or sets a value indicating whether the item guesses its index from render order; read once.</summary>
    [Parameter]
    public bool Guess { get; set; }

    /// <summary>Gets or sets a value indicating whether the item takes its guess before it registers, as an OtpField slot does.</summary>
    [Parameter]
    public bool GuessBeforeRegistering { get; set; }

    public int Renders { get; private set; }

    public int? GuessedBeforeRegistering { get; private set; }

    /// <inheritdoc />
    protected override string DefaultTagName => "div";

    /// <inheritdoc />
    protected override EmptyState State => EmptyState.Instance;

    /// <inheritdoc />
    protected override bool UsesGeneratedId => true;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        base.OnInitialized();
        behavior = new CompositeListItemBehavior(ListContext, StateHasChanged, Guess);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (GuessBeforeRegistering)
        {
            GuessedBeforeRegistering ??= behavior!.EnsureGuess();
        }

        behavior!.SetRegistration(Id, ExplicitIndex);
    }

    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender)
    {
        return behavior!.AfterRenderAsync(Element);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            behavior?.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <inheritdoc />
    protected override void AddPartAttributes(AttributeList attributes)
    {
        Renders++;
        attributes.Set("data-index", behavior!.Index.ToString(CultureInfo.InvariantCulture));
    }
}
