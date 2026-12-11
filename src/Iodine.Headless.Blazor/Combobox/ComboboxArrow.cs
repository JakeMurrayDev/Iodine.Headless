using Iodine.Headless.Blazor.Interop;
using Iodine.Headless.Blazor.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Iodine.Headless.Blazor;

// CMB §3.16, STA-11 (combobox/arrow/ComboboxArrow.tsx): the arrow's placement mirrored.
/// <summary>Represents the state of a combobox arrow, which the part exposes as data attributes and passes to its class and style functions.</summary>
/// <param name="Open">A value indicating whether the popup is open; projected as <c>data-open</c> or <c>data-closed</c>.</param>
/// <param name="Side">The side of the anchor the popup is placed on; its <c>data-side</c> is written by the browser-side behavior.</param>
/// <param name="Align">The alignment against the anchor; its <c>data-align</c> is written by the browser-side behavior.</param>
/// <param name="Uncentered">A value indicating whether the arrow could not be centered on the anchor; its <c>data-uncentered</c> is written by the browser-side behavior.</param>
[PartState]
public sealed partial record ComboboxArrowState(
    bool Open,
    [property: MirroredField] Side? Side,
    [property: MirroredField] Align? Align,
    [property: MirroredField] bool Uncentered);

// combobox/arrow/ComboboxArrowDataAttributes.ts (CMB-DOM-15).
/// <summary>Provides the names of the data attributes a combobox arrow renders.</summary>
public static class ComboboxArrowDataAttributes
{
    /// <summary>Represents the attribute present while the popup is open: <c>data-open</c>.</summary>
    public const string Open = PopupDataAttributes.Open;

    /// <summary>Represents the attribute present while the popup is closed: <c>data-closed</c>.</summary>
    public const string Closed = PopupDataAttributes.Closed;

    /// <summary>Represents the attribute whose value is the side of the anchor: <c>data-side</c>.</summary>
    public const string Side = PopupDataAttributes.Side;

    /// <summary>Represents the attribute whose value is the alignment against the anchor: <c>data-align</c>.</summary>
    public const string Align = PopupDataAttributes.Align;

    /// <summary>Represents the attribute present while the arrow is not centered on the anchor: <c>data-uncentered</c>.</summary>
    public const string Uncentered = "data-uncentered";
}

// Base UI's Combobox.Arrow (combobox/arrow/ComboboxArrow.tsx; CMB §3.16). Over ComboboxArrowBehavior: aria-hidden, the
// positioner's arrow mirror (side, align, uncentered) and its arrow element registration.
/// <summary>Represents an arrow pointing from a combobox's popup to its anchor, Base UI's <c>Combobox.Arrow</c>, rendered as a <c>div</c>.</summary>
public sealed partial class ComboboxArrow : PartBase<ComboboxArrowState>
{
    private static readonly StateAttributesMapping<ComboboxArrowState> s_mapping = PopupStateMapping.CreateOpen<ComboboxArrowState>();

    private ComboboxArrowBehavior? behavior;

    private ComboboxArrowState state = new(false, null, null, false);

    [Inject]
    private IJSRuntime JSRuntime { get; set; } = null!;

    [Inject]
    private ILogger<ComboboxArrow> Logger { get; set; } = null!;

    [Inject]
    private PartIdGenerator IdGenerator { get; set; } = null!;

    [CascadingParameter]
    private ComboboxStore? Root { get; set; }

    [CascadingParameter]
    private ComboboxPositionerContext? ComboboxPositioner { get; set; }

    /// <inheritdoc />
    protected override string DefaultTagName => "div";

    /// <inheritdoc />
    protected override ComboboxArrowState State
    {
        get
        {
            ComboboxArrowBehavior arrow = behavior!;
            PositionerMirror mirror = arrow.Arrow.Mirror;
            if (state.Open != arrow.Open || state.Side != mirror.Side || state.Align != mirror.Align || state.Uncentered != mirror.Uncentered)
            {
                state = new ComboboxArrowState(arrow.Open, mirror.Side, mirror.Align, mirror.Uncentered);
            }

            return state;
        }
    }

    /// <inheritdoc />
    protected override StateAttributesMapping<ComboboxArrowState>? StateAttributesMapping => s_mapping;

    /// <inheritdoc />
    protected override bool UsesGeneratedId => true;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        behavior = new ComboboxArrowBehavior(new ComboboxPartServices("Combobox", JSRuntime, Logger, IdGenerator, StateHasChanged, InvokeAsync, DispatchExceptionAsync));
        base.OnInitialized();
    }

    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender) => behavior!.Arrow.AfterRenderAsync();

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
    protected override void SubscribeSelectors() => behavior!.Subscribe(Root, ComboboxPositioner?.Positioner, SubscribeTo);

    /// <inheritdoc />
    protected override void AddPartAttributes(AttributeList attributes) => behavior!.AddPartAttributes(attributes);

    /// <inheritdoc />
    protected override void FinishAttributes(AttributeList attributes) => behavior!.Arrow.FinishAttributes(attributes, Id!);
}
