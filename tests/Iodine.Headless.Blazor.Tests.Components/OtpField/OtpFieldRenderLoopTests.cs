using Bunit;
using Microsoft.AspNetCore.Components;

// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests.Components;

// The documentation site's custom-sanitize demo (2026-12-09): slots written in a loop with a lambda for `@onfocus` hung the
// static export. Each render of the root ran the slots' fragment again, which made a new delegate, so each slot's parameters
// changed; a slot that had a decided handler refreshed the root from OnParametersSet whether or not its decision points
// changed, and the root rendered the slots again, without end. The fragment here switches to one cached delegate per slot
// after a bound, so a regression fails the count instead of hanging the suite; the render also runs under a timeout. The
// cases are the four handlers that run at a decision point. A class computed per render, oninput, onpaste and onclick never
// looped, so they prove nothing about the fix and are left out (ADR 11 §3, the red check).
/// <summary>A one-time code field whose slots get a new consumer delegate on every render renders a finite number of times.</summary>
public sealed class OtpFieldRenderLoopTests : IDisposable
{
    private const int Bound = 200;

    private readonly OtpFieldTestContext test = new();

    /// <inheritdoc />
    public void Dispose() => test.Dispose();

    [Theory(DisplayName = "port: slots that get a new handler on every render do not re-render the field without end")]
    [Trait("Requirement", "OTP-API-23")]
    [InlineData("onfocus")]
    [InlineData("onblur")]
    [InlineData("onkeydown")]
    [InlineData("onmousedown")]
    public async Task Slots_with_a_new_handler_each_render_render_a_finite_number_of_times(string eventName)
    {
        int runs = 0;
        int focused = -1;
        Action[] cached = [.. Enumerable.Range(0, 6).Select(i => (Action)(() => focused = i))];
        RenderFragment slots = builder =>
        {
            runs++;
            for (int i = 0; i < 6; i++)
            {
                int index = i;
                builder.OpenComponent<OtpFieldInput>(0);
                builder.SetKey(index);
                builder.AddAttribute(1, "class", $"slot slot-{index} {(focused == index ? "focused" : "idle")}");
                builder.AddAttribute(2, eventName, EventCallback.Factory.Create(this, runs < Bound ? () => focused = index : cached[index]));

                builder.CloseComponent();
            }
        };

        Task<IRenderedComponent<OtpFieldRoot>> rendering = Task.Run<IRenderedComponent<OtpFieldRoot>>(() => test.Context.Render<OtpFieldRoot>(p => p
            .Add(r => r.Length, 6)
            .Add(r => r.ValidationType, OtpFieldValidationType.Alphanumeric)
            .Add(r => r.NormalizeValue, value => value.ToUpperInvariant())
            .Add(r => r.OnValueChange, (ValueChangeEventArgs<string> _) => { })
            .Add(r => r.OnValueInvalid, (OtpFieldInvalidEventArgs _) => { })
            .AddChildContent(slots)));
        IRenderedComponent<OtpFieldRoot> cut = await rendering.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(6, cut.FindAll("input:not([aria-hidden])").Count);
        Assert.True(runs < 10, $"The slots' fragment ran {runs} times.");
    }
}
