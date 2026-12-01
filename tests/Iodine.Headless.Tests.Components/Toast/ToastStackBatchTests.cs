using System.Text.Json;
using Bunit;

// The namespace is the project's root: a namespace named after the family would hide the parts' types.
namespace Iodine.Headless.Tests.Components;

/// <summary>
/// The twin contract of the toast stack's CSS variables (audit F4, 2026-12-01; ADR 16, interop that can be batched): a
/// list write that moves the stack sends the stack variables of every toast in the viewport's one update, not one update
/// per toast. The updates are counted on bUnit's JS interop mock.
/// </summary>
public sealed class ToastStackBatchTests : IDisposable
{
    private readonly ToastTestContext test = new();
    private int reportRevision;

    public void Dispose() => test.Dispose();

    [Fact(DisplayName = "port: an add and a measurement that move every toast each send a constant number of toast updates, whatever the number of toasts")]
    [Trait("Requirement", "TST-DOM-10")]
    [Trait("Requirement", "TST-DOM-11")]
    [Trait("Requirement", "TST-DOM-12")]
    [Trait("Requirement", "ADR16")]
    public void An_add_and_a_measurement_that_move_every_toast_each_send_a_constant_number_of_toast_updates()
    {
        IRenderedComponent<ToastHost> cut = test.RenderHost(p => p.Add(x => x.Limit, 20));
        for (int i = 0; i < 10; i++)
        {
            string id = $"t{i}";
            test.Run(cut, () => test.Manager.Add(new ToastObject { Id = id, Timeout = 0 }));
            Measure(cut, id, 40);
        }

        // The add at the front moves every older toast's index and offset.
        int before = ToastUpdates().Count;
        test.Run(cut, () => test.Manager.Add(new ToastObject { Id = "new", Timeout = 0 }));
        int add = ToastUpdates().Count - before;

        // Its measurement moves every older toast's offset; the measured root acknowledges its own report.
        before = ToastUpdates().Count;
        Measure(cut, "new", 30);
        int measure = ToastUpdates().Count - before;

        Assert.Equal(1, add);
        Assert.Equal(2, measure);
    }

    [Fact(DisplayName = "port: the viewport's update carries the index, offset and height of every toast it holds")]
    [Trait("Requirement", "TST-DOM-10")]
    [Trait("Requirement", "TST-DOM-11")]
    [Trait("Requirement", "TST-DOM-12")]
    public void The_viewports_update_carries_the_index_offset_and_height_of_every_toast_it_holds()
    {
        IRenderedComponent<ToastHost> cut = test.RenderHost();
        test.Run(cut, () => test.Manager.Add(new ToastObject { Id = "older", Timeout = 0 }));
        Measure(cut, "older", 40);
        test.Run(cut, () => test.Manager.Add(new ToastObject { Id = "newer", Timeout = 0 }));
        Measure(cut, "newer", 30);
        test.Run(cut, () => test.Manager.Close("newer"));

        // List order newer (ending: its DOM index, height 0), older (visible 0, under the ending toast's 0 px).
        JsonElement stacks = LastViewportOptions().GetProperty("stacks");
        Assert.Equal(2, stacks.GetArrayLength());
        (int Index, double OffsetY, double? Height)[] entries =
        [
            .. stacks.EnumerateArray().Select(entry => (
                entry.GetProperty("index").GetInt32(),
                entry.GetProperty("offsetY").GetDouble(),
                entry.TryGetProperty("height", out JsonElement height) && height.ValueKind == JsonValueKind.Number ? height.GetDouble() : (double?)null)),
        ];
        Assert.Equal([(0, 0d, (double?)null), (0, 0d, 40d)], entries);
    }

    // The root's measurement report, as the module sends it at the attach; a revision above any the root applied.
    private void Measure(IRenderedComponent<ToastHost> cut, string id, double height)
    {
        IRenderedComponent<ToastRoot<NoPayload>> root = cut.FindComponents<ToastRoot<NoPayload>>().Single(root => root.Instance.Toast.Id == id);
        int revision = ++reportRevision;
        cut.InvokeAsync(() => root.Instance.Twin!.OnReport($$"""{"revision":{{revision}},"kind":"height","height":{{height}},"lifecycle":0}""")).GetAwaiter().GetResult();
    }

    // The `toast` module's updates of a viewport or a root, in order.
    private List<string> ToastUpdates() =>
        [.. test.Context.JSInterop.Invocations
            .Where(invocation => invocation.Identifier == "update" && invocation.Arguments.Count > 0 && invocation.Arguments[0] is string json
                && (json.Contains("\"part\":\"root\"", StringComparison.Ordinal) || json.Contains("\"part\":\"viewport\"", StringComparison.Ordinal)))
            .Select(invocation => (string)invocation.Arguments[0]!)];

    private JsonElement LastViewportOptions()
    {
        string json = test.Context.JSInterop.Invocations
            .Where(invocation => invocation.Identifier is "update" or "attach")
            .Select(invocation => invocation.Arguments.OfType<string>().FirstOrDefault(argument => argument.Contains("\"part\":\"viewport\"", StringComparison.Ordinal)))
            .Last(argument => argument is not null)!;
        return JsonDocument.Parse(json).RootElement;
    }
}
