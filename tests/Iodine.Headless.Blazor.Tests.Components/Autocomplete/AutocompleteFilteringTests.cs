using System.Globalization;
using Iodine.Headless.Blazor.Interop;
using Bunit;

// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests.Components;

// M5 track 11 (issue 196): Autocomplete's filtering over object items and the default filter's culture at L2 (AUT-API-08,
// API-10). Port note (the brief's Deliverable 6): an item's `label` or `value` member is never read (ADR 16 rule 1, no
// reflection; track 4's design point 2), so Base UI's `{label}` and `{value}` object titles are ported with
// ItemToStringValue, a dated deviation on API-08's fallback clause.
/// <summary>Autocomplete's filtering of object items and its culture at L2.</summary>
public sealed class AutocompleteFilteringTests : IDisposable
{
    private readonly ComboboxTestContext test = AutocompleteTesting.CreateContext();

    /// <inheritdoc />
    public void Dispose() => test.Dispose();

    [Fact(DisplayName = "port: filters and displays using itemToStringValue for object items, and fills the input with it")]
    [Trait("Requirement", "AUT-API-08")]
    public async Task Filters_and_fills_with_item_to_string_value()
    {
        IReadOnlyList<Tag> items = [new("t1", "feature"), new("t2", "fix"), new("t3", "bug")];
        IRenderedComponent<AutocompleteObjectHost<Tag>> cut = test.Context.Render<AutocompleteObjectHost<Tag>>(p => p
            .Add(x => x.Text, static tag => tag.Value)
            .Add(x => x.RootParameters, new Dictionary<string, object?>
            {
                ["Items"] = items,
                ["DefaultOpen"] = true,
                ["ItemToStringValue"] = (Func<Tag, string>)(static tag => tag.Value),
            }));

        await TypeAsync(cut, "f");
        Assert.Equal(["feature", "fix"], cut.FindAll("[role=option]").Select(item => item.TextContent));

        await cut.InvokeAsync(() => cut.FindAll("[role=option]")[1].Click());
        Assert.Equal("fix", cut.Instance.Root!.Store.State.InputValue);
    }

    [Fact(DisplayName = "mode=\"list\": uses the locale when applying the default filter")]
    [Trait("Requirement", "AUT-API-10")]
    public async Task Uses_the_culture_when_applying_the_default_filter()
    {
        IRenderedComponent<AutocompleteObjectHost<string>> cut = test.Context.Render<AutocompleteObjectHost<string>>(p => p
            .Add(x => x.RootParameters, new Dictionary<string, object?>
            {
                ["Items"] = (IReadOnlyList<string>)["İzmir", "Isparta"],
                ["DefaultOpen"] = true,
                ["Culture"] = new CultureInfo("tr-TR"),
            }));

        await TypeAsync(cut, "i");

        Assert.Equal(["İzmir"], cut.FindAll("[role=option]").Select(item => item.TextContent));
    }

    // The Autocomplete audit's F11 (2026-12-01; ADR 16, AUT-API-19): the documented `Filter="@filter.Contains"` makes a new
    // delegate on every render (the filter is a struct, boxed by the method group), where Base UI's `useFilter()` returns a
    // cached object whose `contains` is stable. An equal filter's method must not defeat the filtering memo: a re-render
    // with the same query filters nothing again.
    [Fact(DisplayName = "port: a parent render that passes an equal filter's method again filters nothing again")]
    [Trait("Requirement", "AUT-API-19")]
    public async Task An_equal_filter_method_passed_again_filters_nothing_again()
    {
        CountingFilter.Calls = 0;
        CountingFilter filter = new("en");
        IReadOnlyList<string> items = ["apple", "banana", "cherry"];
        Dictionary<string, object?> Parameters() => new()
        {
            ["Items"] = items,
            ["DefaultOpen"] = true,
            ["Filter"] = (Func<string, string, Func<string, string>?, bool>)filter.Contains,
        };
        IRenderedComponent<AutocompleteObjectHost<string>> cut = test.Context.Render<AutocompleteObjectHost<string>>(p => p.Add(x => x.RootParameters, Parameters()));
        await TypeAsync(cut, "a");
        Assert.Equal(["apple", "banana"], cut.FindAll("[role=option]").Select(item => item.TextContent));
        int calls = CountingFilter.Calls;

        cut.Render(p => p.Add(x => x.RootParameters, Parameters()));

        Assert.Equal(calls, CountingFilter.Calls);
        Assert.Equal(["apple", "banana"], cut.FindAll("[role=option]").Select(item => item.TextContent));
    }

    // The audit's AUT F8 (2026-12-01): the `both` row of Base UI's parameterized titles (AutocompleteRoot.test.tsx:1407-1437,
    // :1802-1833), which filters by the separate filter query (AUT-STR-03's `filterQuery`), with Base UI's items and order.
    // Coverage ports: the behaviour was there, the titles were not.
    [Fact(DisplayName = "mode=\"both\": uses the locale when applying the default filter")]
    [Trait("Coverage", "audit-2026-12-01-AUT-F8")]
    [Trait("Requirement", "AUT-API-10")]
    [Trait("Requirement", "AUT-STA-07")]
    [Trait("Requirement", "AUT-STR-03")]
    public async Task Both_mode_uses_the_culture_when_applying_the_default_filter()
    {
        IRenderedComponent<AutocompleteObjectHost<string>> cut = test.Context.Render<AutocompleteObjectHost<string>>(p => p
            .Add(x => x.RootParameters, new Dictionary<string, object?>
            {
                ["Items"] = (IReadOnlyList<string>)["Isparta", "İzmir"],
                ["Mode"] = AutocompleteMode.Both,
                ["DefaultOpen"] = true,
                ["Culture"] = new CultureInfo("tr"),
            }));

        await TypeAsync(cut, "i");

        Assert.Equal(["İzmir"], cut.FindAll("[role=option]").Select(item => item.TextContent));
    }

    [Fact(DisplayName = "mode=\"both\": uses a custom filter instead of the locale-aware default")]
    [Trait("Coverage", "audit-2026-12-01-AUT-F8")]
    [Trait("Requirement", "AUT-API-09")]
    public async Task Both_mode_uses_a_custom_filter_instead_of_the_default()
    {
        Func<string, string, Func<string, string>?, bool> firstLetter = static (item, query, _) =>
            string.Equals(item[..1], query.ToUpperInvariant(), StringComparison.Ordinal);
        IRenderedComponent<AutocompleteObjectHost<string>> cut = test.Context.Render<AutocompleteObjectHost<string>>(p => p
            .Add(x => x.RootParameters, new Dictionary<string, object?>
            {
                ["Items"] = (IReadOnlyList<string>)["Isparta", "İzmir"],
                ["Mode"] = AutocompleteMode.Both,
                ["DefaultOpen"] = true,
                ["Culture"] = new CultureInfo("tr"),
                ["Filter"] = firstLetter,
            }));

        await TypeAsync(cut, "i");

        Assert.Equal(["Isparta"], cut.FindAll("[role=option]").Select(item => item.TextContent));
    }

    private Task TypeAsync<TItem>(IRenderedComponent<AutocompleteObjectHost<TItem>> cut, string text)
    {
        string json = $$"""{"text":{{System.Text.Json.JsonSerializer.Serialize(text)}},"typed":true,"composing":false,"event":{{ComboboxTestContext.InputEvent}}}""";
        ComboboxTwin twin = test.TwinOf(ComboboxTwin.InputPart);
        return cut.InvokeAsync(() => twin.OnInputChange(json));
    }

    private sealed record Tag(string Id, string Value);

    // A filter shaped as AutocompleteFilter<TValue> is (a value whose equal instances filter alike), counting its calls.
    private readonly record struct CountingFilter(string Culture)
    {
        public static int Calls { get; set; }

        public bool Contains(string item, string query, Func<string, string>? itemToString)
        {
            Calls++;
            return (itemToString?.Invoke(item) ?? item).Contains(query, StringComparison.OrdinalIgnoreCase);
        }
    }
}
