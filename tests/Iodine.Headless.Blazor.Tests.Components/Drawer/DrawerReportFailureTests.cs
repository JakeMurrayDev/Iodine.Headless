using Bunit;
using Microsoft.AspNetCore.Components;

namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// L2, the sweep of the fire-and-forget calls (2026-12-02; ADR 05 Amendments 2026-12-02, ADR 16 rule 8): an
/// <c>OnOpenChangeComplete</c> that the Drawer popup's <c>transitions</c> report runs fails into the error boundary, never
/// into a discarded task (the popup behaviour Dialog and AlertDialog share, DLG-ANI-01..10 as Drawer adopts them).
/// </summary>
public sealed class DrawerReportFailureTests : IDisposable
{
    private readonly DialogTestContext test = new();

    /// <inheritdoc />
    public void Dispose() => test.Dispose();

    [Fact(DisplayName = "port: an OnOpenChangeComplete that fails after an await on the transitions module's report reaches the error boundary")]
    [Trait("Requirement", "DLG-EVT-08")]
    [Trait("Requirement", "ADR16-8")]
    public async Task An_OnOpenChangeComplete_that_fails_after_an_await_reaches_the_error_boundary()
    {
        IRenderedComponent<RecordingErrorBoundary> cut = test.Context.Render<RecordingErrorBoundary>(p => p.AddChildContent(Drawer()));

        await test.CompletePopupTransitionAsync(cut, open: true);

        cut.WaitForAssertion(() => Assert.Single(cut.Instance.Errors), TimeSpan.FromSeconds(5));
        Assert.Equal("The open change completion failed on purpose.", cut.Instance.Errors[0].Message);
    }

    private RenderFragment Drawer() => builder =>
    {
        builder.OpenComponent<DrawerRoot<NoPayload>>(0);
        builder.AddComponentParameter(1, nameof(DrawerRoot<NoPayload>.DefaultOpen), true);
        builder.AddComponentParameter(2, nameof(DrawerRoot<NoPayload>.OnOpenChangeComplete), EventCallback.Factory.Create<bool>(this, (bool _) => ReportFailureProbes.FailAfterAwait("The open change completion failed on purpose.")));
        builder.AddComponentParameter(3, nameof(DrawerRoot<NoPayload>.ChildContent), (RenderFragment)(root =>
        {
            root.OpenComponent<DrawerPortal>(0);
            root.AddComponentParameter(1, nameof(DrawerPortal.ChildContent), (RenderFragment)(portal =>
            {
                portal.OpenComponent<DrawerViewport>(0);
                portal.AddComponentParameter(1, nameof(DrawerViewport.ChildContent), (RenderFragment)(viewport =>
                {
                    viewport.OpenComponent<DrawerPopup>(0);
                    viewport.CloseComponent();
                }));
                portal.CloseComponent();
            }));
            root.CloseComponent();
        }));
        builder.CloseComponent();
    };
}
