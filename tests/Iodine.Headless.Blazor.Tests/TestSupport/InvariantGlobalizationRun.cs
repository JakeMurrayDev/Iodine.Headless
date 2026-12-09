using System.Globalization;

namespace Iodine.Headless.Blazor.Tests.TestSupport;

// ADR 01 decision 2's note of 2026-12-01: the globalization mode is fixed per process, so the titles that hold under
// invariant globalization (method names `Under_invariant_globalization_*`) skip in the main run and run in build-and-test's
// step "Test (.NET, invariant globalization)", which starts the test application with DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1.
// There a title first asserts that the mode is on, so a step whose variable did not take fails instead of skipping.
/// <summary>Gates the titles that run only under invariant globalization.</summary>
internal static class InvariantGlobalizationRun
{
    /// <summary>Skips the title unless the process was started for invariant globalization, and then asserts the mode is on.</summary>
    public static void Require()
    {
        string? requested = Environment.GetEnvironmentVariable("DOTNET_SYSTEM_GLOBALIZATION_INVARIANT");
        Assert.SkipUnless(requested is "1" || string.Equals(requested, "true", StringComparison.OrdinalIgnoreCase), "the process has ICU; build-and-test runs it with DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1");
        Assert.Single(CultureInfo.GetCultures(CultureTypes.AllCultures));
    }
}
