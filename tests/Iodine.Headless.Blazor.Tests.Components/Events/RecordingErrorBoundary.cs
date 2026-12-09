using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

// The namespace is the project's root: a namespace named after a family would hide the part's type.
namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// An error boundary that records every exception routed to it (a component's <c>DispatchExceptionAsync</c>, or a failure
/// of an event handler under it) and keeps rendering its child content, so a test can count the failures one dispatch
/// delivered.
/// </summary>
public sealed class RecordingErrorBoundary : ErrorBoundaryBase
{
    /// <summary>Gets the exceptions routed to the boundary, in order.</summary>
    public List<Exception> Errors { get; } = [];

    /// <inheritdoc />
    protected override Task OnErrorAsync(Exception exception)
    {
        Errors.Add(exception);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, ChildContent);
}
