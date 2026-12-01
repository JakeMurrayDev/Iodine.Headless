using System.Globalization;
using Iodine.Headless.Utilities;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Iodine.Headless;

// The audit's AUT F10 and NUM F3 (2026-12-01; ADR 01's row "UTL-I18N-08 (the browser's locale as the default culture)",
// shared-utilities.md §10 item 14): Base UI's `locale` left undefined is the browser's default locale, on every render
// and on both of the port's modes, while .NET's CultureInfo.CurrentCulture is the browser's language on WebAssembly and the
// circuit's (the server's, or RequestLocalization's) on Server. This scoped service (one per circuit or WebAssembly
// application, the PlatformFlags precedent) holds the culture of the browser's Intl default locale, read once from the
// `dom` module's readDefaultLocale by the first part that needs it, from its first interactive after-render. Until then,
// and wherever the read fails or the runtime has no data for the locale (invariant globalization), a part with no Culture
// uses CultureInfo.CurrentCulture, as before: .NET's culture for formatting and comparison, where CurrentUICulture selects
// resources, and the one RequestLocalization sets from the same Accept-Language as the browser's Intl locale. A part that
// rendered under the fallback filters or formats again once the culture arrives, without touching a typed text.
// Also the once-per-session development warning of a default filter that cannot use the search collation (invariant
// globalization), the ToggleDevelopmentLog precedent. Wired: ComboboxRoot and AutocompleteRoot (ComboboxStore.SetDefaultCulture)
// and a filterable menu's root (MenuRootBehavior.ApplyFilter, MenuFilterRootContext.RefreshCulture).
/// <summary>Holds the culture of the browser's default locale, read once per circuit or runtime, for the parts whose <c>Culture</c> is not set.</summary>
internal sealed class BrowserCulture
{
    // The degraded default filter in the port's words: what it compares with, and the two ways out.
    internal const string DegradedFilterMessage =
        "Iodine: The default filter cannot use the search collation of the culture '{0}', because the runtime has no ICU "
        + "collation data for it (invariant globalization). It matches ignoring case only, and compares accents and "
        + "punctuation exactly, unlike the browser's Intl.Collator. Turn off InvariantGlobalization, or pass a Filter.";

    private const string ModulePath = "./_content/Iodine.Headless/js/dom.js";

    private Task? reading;
    private bool degradedFilterWritten;

    /// <summary>Gets the culture of the browser's default locale.</summary>
    /// <value>The culture once read; <see langword="null"/> before, and when the read failed or the runtime has no data for the locale.</value>
    public CultureInfo? Reported { get; private set; }

    /// <summary>Gets the culture a part whose <c>Culture</c> is not set uses now.</summary>
    /// <value><see cref="Reported"/>, or <see cref="CultureInfo.CurrentCulture"/> until it is known.</value>
    public CultureInfo Current => Reported ?? CultureInfo.CurrentCulture;

    /// <summary>Gets a value indicating whether this session already wrote the degraded-filter message.</summary>
    /// <value><see langword="true"/> once the message was written.</value>
    public bool DegradedFilterWritten => degradedFilterWritten;

    /// <summary>Reads the browser's default locale the first time it is called; later calls return the same read.</summary>
    /// <param name="jsRuntime">The runtime the <c>dom</c> module is imported through.</param>
    /// <returns>A task that completes when the locale is read, or the read failed.</returns>
    public Task EnsureAsync(IJSRuntime jsRuntime)
    {
        ArgumentNullException.ThrowIfNull(jsRuntime);
        return reading ??= ReadAsync(jsRuntime);
    }

    /// <summary>
    /// Reads the browser's default locale for a part that rendered before it was known, then applies its culture on the
    /// part's dispatcher; nothing when it was known already, the read failed or the runtime has no culture for it.
    /// </summary>
    /// <param name="jsRuntime">The runtime the <c>dom</c> module is imported through.</param>
    /// <param name="invokeAsync">The part's <c>InvokeAsync</c>.</param>
    /// <param name="apply">What the part does with the culture: filter or format again, without touching a typed text.</param>
    /// <returns>A task that completes when the culture was applied, or will not be.</returns>
    public async Task ApplyWhenReportedAsync(IJSRuntime jsRuntime, Func<Action, Task> invokeAsync, Action<CultureInfo> apply)
    {
        ArgumentNullException.ThrowIfNull(invokeAsync);
        ArgumentNullException.ThrowIfNull(apply);
        if (Reported is not null)
        {
            return;
        }

        try
        {
            await EnsureAsync(jsRuntime).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return;
        }

        if (Reported is { } culture)
        {
            await invokeAsync(() => apply(culture)).ConfigureAwait(true);
        }
    }

    /// <summary>Writes the degraded-filter message once per session when a culture's default filter cannot use the search collation.</summary>
    /// <param name="logger">The logger of the part whose default filter is degraded.</param>
    /// <param name="culture">The culture of the default filter.</param>
    public void ReportDegradedFilter(ILogger logger, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (degradedFilterWritten || !DevelopmentWarnings.IsEnabled || !CollatorFilter.IsDegraded(culture))
        {
            return;
        }

        degradedFilterWritten = true;
        DevelopmentWarnings.Write(logger, string.Format(CultureInfo.InvariantCulture, DegradedFilterMessage, culture.Name));
    }

    /// <summary>Maps a BCP 47 tag the browser reported to the runtime's culture.</summary>
    /// <param name="tag">The tag, or <see langword="null"/> or empty when the browser knew none.</param>
    /// <returns>The culture, or <see langword="null"/> when the tag is empty or the runtime has no culture for it.</returns>
    internal static CultureInfo? ToCulture(string? tag)
    {
        if (string.IsNullOrEmpty(tag))
        {
            return null;
        }

        try
        {
            CultureInfo culture = CultureInfo.GetCultureInfo(tag);

            // Invariant globalization (with predefined cultures off) maps every tag to the invariant culture's data.
            return culture.Name.Length == 0 ? null : culture;
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }

    private async Task ReadAsync(IJSRuntime jsRuntime)
    {
        try
        {
            IJSObjectReference? module = await jsRuntime.InvokeAsync<IJSObjectReference?>("import", ModulePath);
            if (module is null)
            {
                return;
            }

            await using (module.ConfigureAwait(false))
            {
                Reported = ToCulture(await module.InvokeAsync<string?>("readDefaultLocale"));
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone: the fallback stands.
        }
        catch (JSException)
        {
            // The module could not answer: the fallback stands.
        }
    }
}
