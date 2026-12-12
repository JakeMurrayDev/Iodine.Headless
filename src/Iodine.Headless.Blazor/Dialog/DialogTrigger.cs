using Iodine.Headless.Blazor.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Iodine.Headless.Blazor;

// DLG §3.2 state object (dialog/trigger/DialogTrigger.tsx:76-79), DLG-STA-12: Open is isOpenedByTrigger, not the dialog's
// open state.
/// <summary>Represents the state of a dialog trigger, which the part exposes as data attributes and passes to its class and style functions.</summary>
/// <param name="Disabled">A value indicating whether the trigger is disabled; projected as <c>data-disabled</c>.</param>
/// <param name="Open">
/// A value indicating whether the dialog is open and this trigger opened it; projected as <c>data-popup-open</c>. It is
/// <see langword="false"/> while the dialog is open through another trigger or without one.
/// </param>
[PartState]
public sealed partial record DialogTriggerState(bool Disabled, bool Open);

// dialog/trigger/DialogTriggerDataAttributes.ts (DLG-DOM-03/04).
/// <summary>Provides the names of the data attributes a dialog trigger renders.</summary>
public static class DialogTriggerDataAttributes
{
    /// <summary>Represents the attribute present while the trigger is disabled: <c>data-disabled</c>.</summary>
    public const string Disabled = "data-disabled";

    /// <summary>Represents the attribute present while the dialog is open and this trigger opened it: <c>data-popup-open</c>.</summary>
    public const string PopupOpen = "data-popup-open";
}

// Base UI's Dialog.Trigger (dialog/trigger/DialogTrigger.tsx); the contract is docs/components/dialog.md (§3.2, §5.1, §5.8,
// §6.2). A thin part over DialogTriggerBehavior, which AlertDialogTrigger shares (ADR 08 Amendments 2026-10-27). The bag's
// id is the trigger id, kept on the trigger's own element (issue 115); it registers at parameter set (PSH-ALG-04).
/// <summary>
/// Represents the button that opens a dialog, Base UI's <c>Dialog.Trigger</c>, rendered as a <c>button</c>.
/// </summary>
/// <typeparam name="TPayload">The type of the payload the trigger carries; it is inferred from the enclosing root.</typeparam>
/// <remarks>
/// Place it inside a <see cref="DialogRoot{TPayload}"/>, or anywhere on the page with a <see cref="Handle"/> the root also
/// uses. Its <c>id</c>, given or generated, identifies it to the root's <c>TriggerId</c> and to
/// <see cref="PopupHandle{TPayload}.OpenAsync"/>.
/// </remarks>
[CascadingTypeParameter(nameof(TPayload))]
public sealed partial class DialogTrigger<TPayload> : PartBase<DialogTriggerState>
{
    private static readonly StateAttributesMapping<DialogTriggerState> s_mapping = PopupStateMapping.CreateTrigger<DialogTriggerState>();
    private static readonly DialogTriggerState[] s_states = [new(false, false), new(false, true), new(true, false), new(true, true)];

    private readonly EventCallback onClick;
    private EventCallback onKeyDown;
    private EventCallback onKeyUp;
    private DialogTriggerBehavior<TPayload>? behavior;
    private bool payloadSupplied;

    /// <summary>Initializes a new instance of the <see cref="DialogTrigger{TPayload}"/> class.</summary>
    public DialogTrigger()
    {
        onClick = CreateHandler<MouseEventArgs>("onclick", e => behavior!.HandleClickAsync(e));
    }

    [Inject]
    private IJSRuntime JSRuntime { get; set; } = null!;

    [Inject]
    private ILogger<DialogTrigger<TPayload>> Logger { get; set; } = null!;

    [Inject]
    private ButtonDevelopmentLog DevelopmentLog { get; set; } = null!;

    [Inject]
    private PartIdGenerator IdGenerator { get; set; } = null!;

    private string? ConsumerId => AdditionalAttributes is not null && AdditionalAttributes.TryGetValue("id", out object? value) && value is string text ? text : null;

    [CascadingParameter]
    private DialogStore<TPayload>? RootStore { get; set; }

    // DLG-API-12
    /// <summary>Gets or sets the handle of the dialog this trigger opens, when the trigger is outside its root.</summary>
    [Parameter]
    public DialogHandle<TPayload>? Handle { get; set; }

    // DLG-API-13
    /// <summary>Gets or sets the payload the dialog receives while this trigger is the one that opened it.</summary>
    [Parameter]
    public TPayload? Payload { get; set; }

    // DLG-API-15
    /// <summary>Gets or sets a value indicating whether the rendered element is a native <c>button</c>.</summary>
    /// <value>The default is <see langword="true"/>; set it to <see langword="false"/> when <c>Render</c> substitutes another element.</value>
    [Parameter]
    public bool NativeButton { get; set; } = true;

    // DLG-API-16
    /// <summary>Gets or sets a value indicating whether the trigger is disabled.</summary>
    /// <value>The default is <see langword="false"/>.</value>
    [Parameter]
    public bool Disabled { get; set; }

    /// <inheritdoc />
    protected override string DefaultTagName => "button";

    // The pipeline reads the state before the part's attributes, so the record follows the store here.
    /// <inheritdoc />
    protected override DialogTriggerState State => s_states[(Disabled ? 2 : 0) | (behavior!.IsOpenedByTrigger ? 1 : 0)];

    /// <inheritdoc />
    protected override StateAttributesMapping<DialogTriggerState>? StateAttributesMapping => s_mapping;

    /// <inheritdoc />
    protected override bool UsesGeneratedId => true;

    // For the fixtures: completes once the button and press handles are attached to the trigger's element.
    internal Task TwinAttached => behavior?.TwinAttached ?? Task.CompletedTask;

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters)
    {
        payloadSupplied = parameters.TryGetValue<TPayload>(nameof(Payload), out _);
        return base.SetParametersAsync(parameters);
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        behavior = new DialogTriggerBehavior<TPayload>(this, "DialogTrigger", "DialogRoot", JSRuntime, Logger, DevelopmentLog, IdGenerator, StateHasChanged, DispatchExceptionAsync, default, default, onClick);
        base.OnInitialized();
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        behavior!.Apply(RootStore, Handle, Id, Element, payloadSupplied, Payload, NativeButton, Disabled, AdditionalAttributes);
        if (behavior.HasConsumerKeyDown && !onKeyDown.HasDelegate)
        {
            onKeyDown = CreateHandler<KeyboardEventArgs>("onkeydown", behavior.HandleKeyDownAsync);
            behavior.SetKeyHandlers(onKeyDown, onKeyUp);
        }

        if (behavior.HasConsumerKeyUp && !onKeyUp.HasDelegate)
        {
            onKeyUp = CreateHandler<KeyboardEventArgs>("onkeyup", behavior.HandleKeyUpAsync);
            behavior.SetKeyHandlers(onKeyDown, onKeyUp);
        }
    }

    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender) => behavior!.OnAfterRenderAsync(Enabled, Element, Id, Disabled);

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing && behavior is not null)
        {
            _ = behavior.DisposeAsync().AsTask();
        }

        base.Dispose(disposing);
    }

    /// <inheritdoc />
    protected override void AddPartAttributes(AttributeList attributes)
    {
        behavior!.AddAttributes(attributes, ConsumerId, Disabled);
    }

    /// <inheritdoc />
    protected override bool ForwardsConsumerHandler(string eventName) => behavior!.ForwardsConsumerHandler(eventName);

}
