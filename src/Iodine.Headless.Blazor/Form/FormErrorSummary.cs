using Iodine.Headless.Blazor.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Iodine.Headless.Blazor;

// ADR 19 decisions 6 and 7 (the name chosen by the user 2026-12-10, open decision A).
/// <summary>Represents the state of a form error summary, which the part passes to its class and style functions.</summary>
/// <param name="Errors">The error messages no field of the form shows: form-level ones, and those whose field is not rendered.</param>
/// <param name="Warnings">The warnings no field of the form shows, which the part does not render.</param>
[PartState]
public sealed partial record FormErrorSummaryState(
    [property: NotProjected] IReadOnlyList<string> Errors,
    [property: NotProjected] IReadOnlyList<string> Warnings);

// A port addition, no Base UI counterpart (ADR 19 decision 6). The part shows the messages of the form's external
// validators that no registered field shows, as FieldError shows a field's: the text for one, a list for several, and
// ChildContent in their place. It renders only while it has an error; such an error blocks a submission whether or not
// the part is rendered. Decision 6 (open decision B, chosen by the user 2026-12-10): the part renders tabindex="-1" and
// publishes the id that lands on its element, which a blocked submission focuses when no field is invalid. It throws
// outside a Form as the field parts do outside a field (FFI-STR-02).
/// <summary>
/// Represents the messages of a form's validators that no field shows, rendered as a <c>div</c> only while there is an
/// error to show. It belongs inside a <see cref="Form"/>.
/// </summary>
/// <remarks>
/// <para>
/// An <see cref="IFormValidator"/> reports form-level messages with <see cref="FormValidationResult.AddFormMessage"/>, and a
/// message for a field that is not rendered ends up here too. Without <see cref="PartBase{TState}.ChildContent"/> the
/// part shows the errors: the text of one, or a list of several.
/// </para>
/// <para>
/// When only these errors block a submission, the part receives focus. Give it <c>role="alert"</c> to have the errors
/// announced as they appear.
/// </para>
/// </remarks>
public sealed partial class FormErrorSummary : PartBase<FormErrorSummaryState>
{
    private const string DefaultTag = "div";

    private readonly Action validatorsChanged;
    private readonly RenderFragment content;
    private FormValidators? validators;
    private RenderFragment? consumerContent;
    private FormErrorSummaryState? state;
    private string? publishedId;
    private bool disposed;

    /// <summary>Initializes a new instance of the <see cref="FormErrorSummary"/> class.</summary>
    public FormErrorSummary()
    {
        validatorsChanged = OnValidatorsChanged;
        content = RenderContent;
    }

    private bool Rendered => validators!.SummaryErrors.Count > 0;

    [CascadingParameter]
    private IFormScope? FormContext { get; set; }

    /// <inheritdoc />
    protected override string DefaultTagName => DefaultTag;

    /// <inheritdoc />
    protected override FormErrorSummaryState State
    {
        get
        {
            FormValidators current = validators!;
            if (state is null || !ReferenceEquals(state.Errors, current.SummaryErrors) || !ReferenceEquals(state.Warnings, current.SummaryWarnings))
            {
                state = new FormErrorSummaryState(current.SummaryErrors, current.SummaryWarnings);
            }

            return state;
        }
    }

    /// <inheritdoc />
    protected override bool UsesGeneratedId => true;

    /// <inheritdoc />
    /// <remarks>The content of the previous parameter set is not carried over: the part shows its messages unless this set supplies content.</remarks>
    public override Task SetParametersAsync(ParameterView parameters)
    {
        ChildContent = null;
        return base.SetParametersAsync(parameters);
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The part is not inside a <see cref="Form"/>.</exception>
    protected override void OnInitialized()
    {
        validators = FormContext?.Validators ?? throw new InvalidOperationException(
            "Iodine: The `Form` context is missing. `FormErrorSummary` must be placed within `<Form>`.");
        base.OnInitialized();
        validators.AddListener(validatorsChanged);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        consumerContent = ChildContent;
        ChildContent = content;
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (!Rendered)
        {
            ((IPartHost)this).SetElement(null);
            PublishId(null);
            return;
        }

        base.BuildRenderTree(builder);
        PublishId(Enabled ? LandedId : null);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            if (validators is not null)
            {
                validators.RemoveListener(validatorsChanged);
                PublishId(null);
            }
        }

        base.Dispose(disposing);
    }

    /// <inheritdoc />
    protected override void AddPartAttributes(AttributeList attributes)
    {
        attributes.Set("tabindex", "-1");
    }

    // Only the part that published the id withdraws it, so a second summary in the same form keeps its own.
    private void PublishId(string? id)
    {
        if (id is { Length: 0 })
        {
            id = null;
        }

        if (string.Equals(id, publishedId, StringComparison.Ordinal))
        {
            return;
        }

        FormValidators current = validators!;
        if (publishedId is not null && string.Equals(current.SummaryId, publishedId, StringComparison.Ordinal))
        {
            current.SummaryId = null;
        }

        if (id is not null)
        {
            current.SummaryId = id;
        }

        publishedId = id;
    }

    private void OnValidatorsChanged()
    {
        if (!disposed)
        {
            StateHasChanged();
        }
    }

    private void RenderContent(RenderTreeBuilder builder)
    {
        if (consumerContent is not null)
        {
            builder.AddContent(0, consumerContent);
            return;
        }

        IReadOnlyList<string> errors = validators!.SummaryErrors;
        if (errors.Count == 1)
        {
            builder.AddContent(1, errors[0]);
            return;
        }

        builder.OpenElement(2, "ul");
        for (int i = 0; i < errors.Count; i++)
        {
            builder.OpenElement(3, "li");
            builder.AddContent(4, errors[i]);
            builder.CloseElement();
        }

        builder.CloseElement();
    }
}
