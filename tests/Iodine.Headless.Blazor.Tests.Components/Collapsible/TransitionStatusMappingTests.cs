using Iodine.Headless.Blazor.Rendering;

// The namespace is the project's root: a namespace named after the family would hide the parts' types.
namespace Iodine.Headless.Blazor.Tests.Components;

// stateAttributesMapping.test.ts "transitionStatusMapping" (TRN-STA-01, TRN-DOM-03; 2026-12-02, untested citations). The
// port mirrors the status (ADR 04 §2): the transitions module writes data-starting-style and data-ending-style, and the
// generated projection of a part's state skips the field, so C# emits nothing for any status, and in particular never
// the generic data-transitionstatus. Base UI pins its mapping's output for 'idle' and unset; here the projection of a
// part's state at those values, against literals.
/// <summary>The C# projection of a part state's transition status.</summary>
public sealed class TransitionStatusMappingTests
{
    [Fact(DisplayName = "emits nothing outside a transition")]
    [Trait("Requirement", "TRN-STA-01")]
    [Trait("Requirement", "TRN-DOM-03")]
    [Trait("Coverage", "citations-2026-12-02")]
    public void Emits_nothing_outside_a_transition()
    {
        foreach (TransitionStatus? status in new TransitionStatus?[] { TransitionStatus.Idle, null })
        {
            Assert.Equal([("data-open", string.Empty)], Project(new CollapsiblePanelState(true, false, status)));
            Assert.Empty(Project(new CollapsiblePanelState(false, false, status)));
        }
    }

    private static (string, string)[] Project<TState>(TState state)
        where TState : IPartState<TState>
    {
        AttributeList list = new();
        state.ProjectStateAttributes(null, new StateAttributeWriter(list));
        (string, string)[] pairs = new (string, string)[list.Count];
        for (int i = 0; i < list.Count; i++)
        {
            Assert.True(list[i].Value.TryGetValue(out string text), $"{list[i].Name} is not a string");
            pairs[i] = (list[i].Name, text);
        }

        return pairs;
    }
}
