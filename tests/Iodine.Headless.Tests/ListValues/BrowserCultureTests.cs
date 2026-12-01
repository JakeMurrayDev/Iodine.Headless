using System.Globalization;
using Iodine.Headless.Tests.TestSupport;
using Microsoft.JSInterop;

// The recording runtime below is a test double, not interop: the analyzer reads its members as JS interop calls.
#pragma warning disable BL0016

namespace Iodine.Headless.Tests.ListValues;

// The audit's AUT F10 and NUM F3 (2026-12-01; ADR 01's row "UTL-I18N-08 (the browser's locale as the default culture)"):
// the scoped service that holds the culture of the browser's default locale, read once per circuit or runtime from the
// `dom` module's readDefaultLocale. The read goes through a recording IJSRuntime here; L4 (list-values.spec.ts, "browser
// culture") runs it in the page on both modes.
/// <summary>The browser's culture, which the parts whose <c>Culture</c> is not set use.</summary>
public sealed class BrowserCultureTests
{
    [Fact(DisplayName = "port: the browser's tag maps to the runtime's culture, and an empty or unknown tag to none")]
    [Trait("Requirement", "UTL-I18N-08")]
    public void The_browsers_tag_maps_to_the_runtimes_culture()
    {
        Assert.Equal("tr-TR", BrowserCulture.ToCulture("tr-TR")!.Name);
        Assert.Null(BrowserCulture.ToCulture(null));
        Assert.Null(BrowserCulture.ToCulture(string.Empty));
        Assert.Null(BrowserCulture.ToCulture("not a tag!"));
    }

    [Fact(DisplayName = "port: until the browser reports its locale a part uses the current culture, and the locale is read once per session")]
    [Trait("Requirement", "UTL-I18N-08")]
    public async Task Until_the_browser_reports_a_part_uses_the_current_culture_and_the_locale_is_read_once()
    {
        BrowserCulture culture = new();
        RecordingRuntime runtime = new("cs-CZ");

        Assert.Null(culture.Reported);
        Assert.Same(CultureInfo.CurrentCulture, culture.Current);

        Task first = culture.EnsureAsync(runtime);
        Assert.Same(first, culture.EnsureAsync(runtime));
        await first;

        Assert.Equal("cs-CZ", culture.Reported!.Name);
        Assert.Same(culture.Reported, culture.Current);
        Assert.Equal(["import ./_content/Iodine.Headless/js/dom.js", "readDefaultLocale"], runtime.Calls);
    }

    [Fact(DisplayName = "port: a part that rendered before the locale was known applies it once it arrives, and a later part needs no read")]
    [Trait("Requirement", "UTL-I18N-08")]
    public async Task A_part_that_rendered_before_the_locale_was_known_applies_it_once_it_arrives()
    {
        BrowserCulture culture = new();
        RecordingRuntime runtime = new("tr-TR");
        List<string> applied = [];

        await culture.ApplyWhenReportedAsync(runtime, Run, value => applied.Add(value.Name));
        await culture.ApplyWhenReportedAsync(runtime, Run, value => applied.Add("later:" + value.Name));

        Assert.Equal(["tr-TR"], applied);
        Assert.Equal(2, runtime.Calls.Count);

        static Task Run(Action action)
        {
            action();
            return Task.CompletedTask;
        }
    }

    [Fact(DisplayName = "port: a locale the browser cannot report or the runtime does not know leaves the current culture")]
    [Trait("Requirement", "UTL-I18N-08")]
    public async Task A_locale_the_browser_cannot_report_leaves_the_current_culture()
    {
        BrowserCulture empty = new();
        BrowserCulture disconnected = new();

        await empty.EnsureAsync(new RecordingRuntime(string.Empty));
        await disconnected.EnsureAsync(new RecordingRuntime(null, disconnect: true));

        Assert.Null(empty.Reported);
        Assert.Null(disconnected.Reported);
        Assert.Same(CultureInfo.CurrentCulture, disconnected.Current);
    }

    [Fact(DisplayName = "port: the degraded-filter message is written only for a culture whose default filter cannot use the search collation")]
    [Trait("Requirement", "UTL-I18N-08")]
    public void The_degraded_filter_message_is_written_only_for_a_degraded_culture()
    {
        BrowserCulture culture = new();
        CapturingLogger logger = new();

        culture.ReportDegradedFilter(logger, new CultureInfo("en-US"));

        Assert.Empty(logger.Messages);
        Assert.False(culture.DegradedFilterWritten);
        Assert.Contains("Iodine: The default filter cannot use the search collation", BrowserCulture.DegradedFilterMessage, StringComparison.Ordinal);
    }

    // Under invariant globalization only (DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1; see CollatorFilterTests' invariant title).
    [Fact(DisplayName = "port: under invariant globalization the degraded-filter message is written once per session")]
    [Trait("Requirement", "UTL-I18N-08")]
    public void Under_invariant_globalization_the_degraded_filter_message_is_written_once()
    {
        Assert.SkipUnless(CultureInfo.GetCultures(CultureTypes.AllCultures).Length == 1, "the process has ICU; run it with DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1");
        BrowserCulture culture = new();
        CapturingLogger logger = new();

        culture.ReportDegradedFilter(logger, CultureInfo.InvariantCulture);
        culture.ReportDegradedFilter(logger, CultureInfo.InvariantCulture);

        Assert.Equal([string.Format(CultureInfo.InvariantCulture, BrowserCulture.DegradedFilterMessage, string.Empty)], logger.Messages);
        Assert.Null(BrowserCulture.ToCulture("tr-TR"));
    }

    private sealed class RecordingRuntime(string? locale, bool disconnect = false) : IJSRuntime
    {
        public List<string> Calls { get; } = [];

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => Import<TValue>(identifier, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => Import<TValue>(identifier, args);

        private ValueTask<TValue> Import<TValue>(string identifier, object?[]? args)
        {
            Calls.Add($"{identifier} {args?[0]}");
            if (disconnect)
            {
                throw new JSDisconnectedException("gone");
            }

            return ValueTask.FromResult((TValue)(object)new Module(this, locale));
        }

        private sealed class Module(RecordingRuntime owner, string? locale) : IJSObjectReference
        {
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;

            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => Answer<TValue>(identifier);

            public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => Answer<TValue>(identifier);

            private ValueTask<TValue> Answer<TValue>(string identifier)
            {
                owner.Calls.Add(identifier);
                return ValueTask.FromResult((TValue)(object?)locale!);
            }
        }
    }
}

#pragma warning restore BL0016
