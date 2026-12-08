using Bunit;
using Iodine.Headless.Blazor.Interop;
using Microsoft.AspNetCore.Components;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// L2, the sweep of the fire-and-forget calls (2026-12-02; ADR 05 Amendments 2026-12-02, ADR 16 rule 8): an
/// <c>OnLoadingStatusChange</c> that the <c>dom</c> module's image report runs fails into the error boundary, never into a
/// discarded task.
/// </summary>
public sealed class AvatarReportFailureTests : IDisposable
{
    private readonly AvatarInterop interop = new();

    /// <inheritdoc />
    public void Dispose() => interop.Dispose();

    [Fact(DisplayName = "port: an OnLoadingStatusChange that fails after an await on the dom module's image report reaches the error boundary")]
    [Trait("Requirement", "AVA-EVT-01")]
    [Trait("Requirement", "ADR16-8")]
    public async Task An_OnLoadingStatusChange_that_fails_after_an_await_reaches_the_error_boundary()
    {
        IRenderedComponent<RecordingErrorBoundary> cut = interop.Context.Render<RecordingErrorBoundary>(p => p.AddChildContent(builder =>
        {
            builder.OpenComponent<AvatarRoot>(0);
            builder.AddComponentParameter(1, nameof(AvatarRoot.ChildContent), (RenderFragment)(root =>
            {
                root.OpenComponent<AvatarImage>(0);
                root.AddComponentParameter(1, nameof(AvatarImage.Src), "photo.png");
                root.AddComponentParameter(2, nameof(AvatarImage.OnLoadingStatusChange), EventCallback.Factory.Create<ImageLoadingStatus>(this, (ImageLoadingStatus _) => ReportFailureProbes.FailAfterAwait("The status notification failed on purpose.")));
                root.CloseComponent();
            }));
            builder.CloseComponent();
        }));
        DomTwin twin = await cut.InvokeAsync(() => AvatarInterop.Twin<DomTwin>(interop.DomAttaches));

        await cut.InvokeAsync(() => twin.OnImageStatus("""{"status":"loaded"}"""));

        cut.WaitForAssertion(() => Assert.Single(cut.Instance.Errors), TimeSpan.FromSeconds(5));
        Assert.Equal("The status notification failed on purpose.", cut.Instance.Errors[0].Message);
    }
}
