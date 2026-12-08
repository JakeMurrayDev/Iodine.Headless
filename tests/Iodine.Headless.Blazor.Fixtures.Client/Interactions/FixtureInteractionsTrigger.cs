using Iodine.Headless.Blazor.Interop;
using Iodine.Headless.Blazor.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using ButtonMechanism = Iodine.Headless.Blazor.ButtonBehavior;

namespace Iodine.Headless.Blazor.Fixtures.Client.Interactions;

/// <summary>
/// A test-only popup trigger (M4 track 3): a <c>button</c> carrying two handles, the <c>button</c> module's
/// (<see cref="ButtonMechanism"/>) and the <c>interactions</c> module's with press-to-toggle
/// (<see cref="InteractionsTriggerBehavior"/>), as Popover's and Dialog's triggers will. With <see cref="Event"/> set to
/// <c>mousedown</c> it toggles from the mousedown as Menu's trigger will (M5 track 2), and declines the consumer's
/// <c>onmousedown</c> as well as its <c>onclick</c>.
/// </summary>
public sealed class FixtureInteractionsTrigger : PartBase<EmptyState>
{
    private readonly EventCallback onClick;
    private readonly EventCallback onMouseDown;
    private readonly EventCallback onKeyDown;
    private readonly EventCallback onKeyUp;
    private ButtonMechanism? button;
    private InteractionsTriggerBehavior? interactions;

    public FixtureInteractionsTrigger()
    {
        onClick = CreateHandler<MouseEventArgs>("onclick", e => interactions!.HandleClickAsync(e));
        onMouseDown = CreateHandler<MouseEventArgs>("onmousedown", e => interactions!.HandleMouseDownAsync(e));
        onKeyDown = CreateHandler<KeyboardEventArgs>("onkeydown", e => button!.HandleKeyDownAsync(e));
        onKeyUp = CreateHandler<KeyboardEventArgs>("onkeyup", e => button!.HandleKeyUpAsync(e));
    }

    [Inject]
    private IJSRuntime JSRuntime { get; set; } = null!;

    [Inject]
    private ILogger<FixtureInteractionsTrigger> Logger { get; set; } = null!;

    [Inject]
    private ButtonDevelopmentLog DevelopmentLog { get; set; } = null!;

    [Inject]
    private PartIdGenerator IdGenerator { get; set; } = null!;

    [CascadingParameter]
    private FixtureInteractionsRoot Root { get; set; } = null!;

    /// <summary>Gets or sets a value indicating whether a repeated press closes the popup (<c>Click.Toggle</c>).</summary>
    [Parameter]
    public bool Toggle { get; set; } = true;

    /// <summary>Gets or sets the event a press toggles from (<c>Click.Event</c>): <c>click</c> when null, <c>mousedown</c> or <c>mousedown-only</c>.</summary>
    [Parameter]
    public string? Event { get; set; }

    /// <summary>Gets or sets a value indicating whether a mouse press is ignored (<c>Click.IgnoreMouse</c>).</summary>
    [Parameter]
    public bool IgnoreMouse { get; set; }

    /// <summary>Gets a task that completes when both handles are attached.</summary>
    public Task TwinsAttached => Task.WhenAll(button!.TwinAttached, interactions!.TwinAttached);

    /// <inheritdoc />
    protected override string DefaultTagName => "button";

    /// <inheritdoc />
    protected override EmptyState State => EmptyState.Instance;

    /// <inheritdoc />
    protected override bool UsesGeneratedId => true;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        button = new ButtonMechanism(JSRuntime, Logger, DevelopmentLog, IdGenerator, StateHasChanged, DispatchExceptionAsync, onKeyDown, onKeyUp);
        interactions = new InteractionsTriggerBehavior(JSRuntime, request => Root.RequestOpenChange(request), DispatchExceptionAsync, onClick, onMouseDown)
        {
            Options = new InteractionsTriggerOptions { Click = new InteractionsClickOptions() },
        };
        base.OnInitialized();
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        interactions!.SessionToken = Root.Session.Token;
        interactions.Options = new InteractionsTriggerOptions
        {
            Click = new InteractionsClickOptions { Toggle = Toggle ? null : false, Event = Event, IgnoreMouse = IgnoreMouse },
        };
        button!.SetConsumerAttributes(AdditionalAttributes);
        interactions.SetConsumerAttributes(AdditionalAttributes);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!RendererInfo.IsInteractive)
        {
            return;
        }

        // Both handles start attaching in the same render, so the interactions options are built before any later input.
        Task interactionsSync = interactions!.AfterRenderAsync(Enabled, Element, Id);
        await button!.AfterRenderAsync(Enabled, Element, Id, composite: false);
        await interactionsSync;
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            button?.Dispose();
            if (interactions is not null)
            {
                _ = interactions.DisposeAsync().AsTask();
            }
        }

        base.Dispose(disposing);
    }

    /// <inheritdoc />
    protected override void AddPartAttributes(AttributeList attributes)
    {
        button!.AddAttributes(attributes, Id, composite: false);
        interactions!.AddAttributes(attributes);
    }

    /// <inheritdoc />
    protected override bool ForwardsConsumerHandler(string eventName) => button!.ForwardsConsumerHandler(eventName) && interactions!.ForwardsConsumerHandler(eventName);
}
