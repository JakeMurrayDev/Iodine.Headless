using System.Linq.Expressions;
using Microsoft.AspNetCore.Components.Forms;

namespace Iodine.Headless.Blazor;

// ADR 05 Amendments 2026-10-22 (chosen by the user; verification item 5, issue 76): a form control inside a cascaded
// EditContext, with Blazor's expression parameter (`ValueExpression`, `CheckedExpression`), builds its FieldIdentifier once
// per parameter set, calls NotifyFieldChanged on every committed change, defaults its name to the identifier's field name,
// and, inside a field, feeds the context's messages for the identifier into the field's external-error slot on
// OnValidationStateChanged. Without the context or the expression it is inert. Shared by FieldControl, Input and the
// controls of tracks 4-8, each with its own expression parameter. The identifier is built once per expression and
// context, not per parameter set (audit F12).
/// <summary>The participation of one form control in a cascaded <see cref="EditContext"/>.</summary>
internal sealed class EditContextParticipation : IDisposable
{
    private static readonly string[] s_none = [];

    private readonly Action<IReadOnlyList<string>> messagesChanged;
    private readonly EventHandler<ValidationStateChangedEventArgs> validationStateChanged;
    private EditContext? editContext;
    private LambdaExpression? expression;
    private FieldIdentifier identifier;
    private bool initialized;

    /// <summary>Initializes a new instance of the <see cref="EditContextParticipation"/> class.</summary>
    /// <param name="messagesChanged">Receives the context's messages for the control after they may have changed.</param>
    public EditContextParticipation(Action<IReadOnlyList<string>> messagesChanged)
    {
        this.messagesChanged = messagesChanged;
        validationStateChanged = OnValidationStateChanged;
    }

    /// <summary>Gets a value indicating whether the control has both a cascaded context and an expression.</summary>
    /// <value><see langword="true"/> while the control participates.</value>
    public bool IsActive => editContext is not null && expression is not null;

    // ADR 05 Amendments 2026-10-22 item 2, as InputBase defaults its name.
    /// <summary>Gets the name the control uses when it has none of its own.</summary>
    /// <value>The identifier's field name while the control participates; otherwise, <see langword="null"/>.</value>
    public string? FieldName => IsActive ? identifier.FieldName : null;

    // ADR 19 decision 2: built from the expression whether or not a context is cascaded, so a Form's external validators
    // find the control by it; the name default and NotifyFieldChanged still need a context.
    /// <summary>Gets the identifier of the member the control is bound to.</summary>
    /// <value>The identifier while the control has an expression; otherwise, <see langword="null"/>.</value>
    public FieldIdentifier? Identifier => expression is null ? null : identifier;

    /// <inheritdoc />
    /// <remarks>Stops listening to the context.</remarks>
    public void Dispose()
    {
        if (editContext is not null)
        {
            editContext.OnValidationStateChanged -= validationStateChanged;
            editContext = null;
        }
    }

    /// <summary>Applies the control's cascaded context and expression; called once per parameter set.</summary>
    /// <typeparam name="TField">The type of the bound value.</typeparam>
    /// <param name="context">The cascaded context, or <see langword="null"/>.</param>
    /// <param name="valueExpression">The expression of the bound value, or <see langword="null"/>.</param>
    // ADR 16 rule 7 (audit F12): Razor builds a new expression instance on every render of the parent, so the identifier is
    // built when the expression first arrives or the context changes, as InputBase builds its own once, and the messages are
    // reported when the context or the identifier changed; the context's own changes arrive through
    // OnValidationStateChanged.
    public void Update<TField>(EditContext? context, Expression<Func<TField>>? valueExpression)
    {
        bool changed = false;
        if (!ReferenceEquals(context, editContext))
        {
            if (editContext is not null)
            {
                editContext.OnValidationStateChanged -= validationStateChanged;
            }

            editContext = context;
            if (editContext is not null)
            {
                editContext.OnValidationStateChanged += validationStateChanged;
            }

            changed = true;
        }

        if (valueExpression is null)
        {
            changed |= expression is not null;
            expression = null;
        }
        else if (expression is null || changed)
        {
            expression = valueExpression;
            identifier = FieldIdentifier.Create(valueExpression);
            changed = true;
        }
        else
        {
            expression = valueExpression;
        }

        if (changed || !initialized)
        {
            initialized = true;
            ReportMessages();
        }
    }

    // ADR 05 Amendments 2026-10-22 item 1.
    /// <summary>Tells the context that the control's value changed.</summary>
    public void NotifyChanged()
    {
        if (IsActive)
        {
            editContext!.NotifyFieldChanged(identifier);
        }
    }

    private void OnValidationStateChanged(object? sender, ValidationStateChangedEventArgs e) => ReportMessages();

    private void ReportMessages()
    {
        if (!IsActive)
        {
            messagesChanged(s_none);
            return;
        }

        messagesChanged([.. editContext!.GetValidationMessages(identifier)]);
    }
}
