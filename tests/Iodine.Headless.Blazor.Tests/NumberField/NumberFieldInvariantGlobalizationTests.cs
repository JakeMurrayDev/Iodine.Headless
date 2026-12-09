using System.Diagnostics;
using System.Globalization;
using Iodine.Headless.Blazor.Utilities;

namespace Iodine.Headless.Blazor.Tests;

// Audit finding F2 (2026-12-01): under invariant globalization (`InvariantGlobalization`, or
// DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1, the default of the Alpine and chiseled aspnet images) only the invariant culture
// exists, and creating any other culture throws CultureNotFoundException (ADR 01 Amendments 2026-11-04, the collation
// note). The globalization mode is read once per process, so it cannot be switched inside this test run: the
// `NumberFieldCulturePathsTests` class runs here under ICU like every other L1 class, and
// `NumberFieldInvariantGlobalizationTests` runs that class again in a child process of this test application with
// DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1, where it first proves that the mode is on.
/// <summary>The number field's culture lookups, which run under ICU here and again under invariant globalization in a child process.</summary>
public sealed class NumberFieldCulturePathsTests
{
    // Under ICU these titles pass on the base too, so each is a coverage title (ADR 11 Amendments 2026-11-19); the red run of the
    // same bodies is the invariant child run, which NumberFieldInvariantGlobalizationTests reports.

    /// <summary>The environment variable that marks the invariant child run.</summary>
    internal const string InvariantChildVariable = "IODINE_TESTS_INVARIANT_CHILD";

    [Fact(DisplayName = "port: the invariant child run has invariant globalization (F2)")]
    [Trait("Coverage", "audit-2026-12-01-F2")]
    [Trait("Requirement", "NUM-I18N-01")]
    public void The_invariant_child_run_has_invariant_globalization()
    {
        if (!InvariantChild)
        {
            // Under ICU the culture exists; the child run asserts the opposite.
            Assert.Equal("en-US", CultureInfo.GetCultureInfo("en-US").Name);
            return;
        }

        Assert.Throws<CultureNotFoundException>(() => CultureInfo.GetCultureInfo("en-US"));
    }

    [Fact(DisplayName = "port: the floating-point cleanup of a format with digit options needs no culture but the invariant one (F2, NUM-STA-12)")]
    [Trait("Coverage", "audit-2026-12-01-F2")]
    [Trait("Requirement", "NUM-STA-12")]
    public void The_floating_point_cleanup_needs_no_culture_but_the_invariant_one()
    {
        NumberFormatOptions format = new() { MaximumFractionDigits = 2 };

        double? validated = NumberStepValidation.ToValidatedNumber(0.1 + 0.2, 1, NumberStepValidation.MinSafeInteger, NumberStepValidation.MaxSafeInteger, 0, format, snapOnStep: false, small: false, shouldClamp: true);

        Assert.Equal(0.3, validated);
        Assert.Equal(1.24, NumberStepValidation.RemoveFloatingPointErrors(1.235, format));
    }

    [Fact(DisplayName = "port: typed Arabic-Indic, Persian and Han numerals parse without a culture (F2, NUM-I18N-03)")]
    [Trait("Coverage", "audit-2026-12-01-F2")]
    [Trait("Requirement", "NUM-I18N-03")]
    public void Typed_Arabic_Indic_Persian_and_Han_numerals_parse_without_a_culture()
    {
        Assert.Equal(12, NumberParser.Parse("١٢"));
        Assert.Equal(1234.5, NumberParser.Parse("١٬٢٣٤٫٥"));
        Assert.Equal(12, NumberParser.Parse("۱۲"));
        Assert.Equal(12, NumberParser.Parse("一二"));
    }

    [Fact(DisplayName = "port: the default culture formats, parses and lists the allowed characters (F2, NUM-I18N-01)")]
    [Trait("Coverage", "audit-2026-12-01-F2")]
    [Trait("Requirement", "NUM-I18N-01")]
    [Trait("Requirement", "NUM-KEY-07")]
    public void The_default_culture_formats_parses_and_lists_the_allowed_characters()
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        NumberFormatter formatter = NumberFormatter.Get(culture, null);

        string text = formatter.Format(1234.5);

        Assert.Equal(1234.5, NumberParser.Parse(text, culture));
        Assert.Contains('.', NumberInputCharacters.Allowed(culture, null, allowMinus: true));
    }

    [Fact(DisplayName = "port: a currency, a unit and a percent format under the invariant culture round-trip (F2, NUM-I18N-12)")]
    [Trait("Coverage", "audit-2026-12-01-F2")]
    [Trait("Requirement", "NUM-I18N-12")]
    public void A_currency_a_unit_and_a_percent_format_round_trip()
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        NumberFormatOptions[] formats =
        [
            new() { Style = NumberFormatStyle.Currency, Currency = "USD" },
            new() { Style = NumberFormatStyle.Unit, Unit = NumberFormatUnit.Kilogram },
            new() { Style = NumberFormatStyle.Percent },
        ];

        foreach (NumberFormatOptions format in formats)
        {
            string text = NumberFormatter.Get(culture, format).Format(0.25);
            Assert.Equal(0.25, NumberParser.Parse(text, culture, format));
            Assert.Equal(0.25, NumberStepValidation.RemoveFloatingPointErrors(0.25, format with { MaximumFractionDigits = 2 }));
        }
    }

    private static bool InvariantChild => Environment.GetEnvironmentVariable(InvariantChildVariable) == "1";
}

/// <summary>Runs <see cref="NumberFieldCulturePathsTests"/> again in a child process under invariant globalization.</summary>
public sealed class NumberFieldInvariantGlobalizationTests
{
    [Fact(DisplayName = "port: the number field's culture paths run under invariant globalization (F2)")]
    [Trait("Requirement", "NUM-I18N-01")]
    [Trait("Requirement", "NUM-I18N-03")]
    [Trait("Requirement", "NUM-STA-12")]
    public async Task The_number_fields_culture_paths_run_under_invariant_globalization()
    {
        // The child run is this class's own target; a run that is already the child does not start another.
        if (Environment.GetEnvironmentVariable(NumberFieldCulturePathsTests.InvariantChildVariable) == "1")
        {
            return;
        }

        string assembly = typeof(NumberFieldCulturePathsTests).Assembly.Location;
        string host = Environment.ProcessPath!;
        ProcessStartInfo start = new()
        {
            FileName = host,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        // This test application runs as its apphost or under the dotnet host (`dotnet exec`); the child runs the same way.
        if (string.Equals(Path.GetFileNameWithoutExtension(host), "dotnet", StringComparison.OrdinalIgnoreCase))
        {
            start.ArgumentList.Add("exec");
            start.ArgumentList.Add(assembly);
        }

        // Started directly, an xunit.v3 test application runs its in-process runner, whose options these are.
        start.ArgumentList.Add("-class");
        start.ArgumentList.Add(typeof(NumberFieldCulturePathsTests).FullName!);
        start.ArgumentList.Add("-noColor");
        start.Environment["DOTNET_SYSTEM_GLOBALIZATION_INVARIANT"] = "1";
        start.Environment[NumberFieldCulturePathsTests.InvariantChildVariable] = "1";

        // The review of the audit fixes (2026-12-01): the child is bounded (120 s, linked to the run's cancellation) and never
        // outlives the test; it passes on its exit code, and the class's test count, read by reflection, shows that the
        // filter ran the class rather than nothing.
        using CancellationTokenSource bound = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        bound.CancelAfter(TimeSpan.FromSeconds(120));
        using Process child = Process.Start(start)!;
        try
        {
            Task<string> output = child.StandardOutput.ReadToEndAsync(bound.Token);
            Task<string> error = child.StandardError.ReadToEndAsync(bound.Token);
            await child.WaitForExitAsync(bound.Token);

            string log = await output + await error;
            int tests = typeof(NumberFieldCulturePathsTests).GetMethods().Count(m => m.IsDefined(typeof(FactAttribute), inherit: true));
            Assert.True(child.ExitCode == 0, $"The invariant child run exited with {child.ExitCode}:\n{log}");
            Assert.Contains($"Total: {tests},", log, StringComparison.Ordinal);
        }
        finally
        {
            if (!child.HasExited)
            {
                child.Kill(entireProcessTree: true);
            }
        }
    }
}
