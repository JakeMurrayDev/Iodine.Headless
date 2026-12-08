using System.Text.Json;
using Iodine.Headless.Blazor.Interop;

namespace Iodine.Headless.Blazor.Tests.Interop;

// ADR 04 Amendments 2026-12-01 (the revision rule in the form module) and ADR 16 rule 7: FormControlOptions carries the input
// revision C# echoes and the rollback flag in one int, so every form-participation input's options keep their size.
/// <summary>The control options' value echo, at L1.</summary>
public sealed class FormOptionsTests
{
    [Theory(DisplayName = "port: the value revision and the rollback flag round-trip through the options JSON, set in either order")]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(7, false)]
    [InlineData(7, true)]
    [Trait("Requirement", "FLD-API-15")]
    public void The_value_revision_and_the_rollback_flag_round_trip(int revision, bool rollback)
    {
        FormControlOptions revisionFirst = new() { Controlled = true, Value = "a", ValueRevision = revision, Rollback = rollback };
        FormControlOptions rollbackFirst = new() { Controlled = true, Value = "a", Rollback = rollback, ValueRevision = revision };

        Assert.Equal((revision, rollback), (revisionFirst.ValueRevision, revisionFirst.Rollback));
        Assert.Equal(revisionFirst, rollbackFirst);
        string json = JsonSerializer.Serialize(new FormOptions { Control = revisionFirst }, IodineJsonContext.Default.FormOptions);
        Assert.Equal(revision != 0, json.Contains("\"valueRevision\":", StringComparison.Ordinal));
        Assert.Equal(rollback, json.Contains("\"rollback\":true", StringComparison.Ordinal));
        FormControlOptions parsed = JsonSerializer.Deserialize(json, IodineJsonContext.Default.FormOptions)!.Control!;
        Assert.Equal((revision, rollback), (parsed.ValueRevision, parsed.Rollback));
    }
}
