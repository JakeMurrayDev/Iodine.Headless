// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests;

/// <summary>
/// The cost of a checkbox group's member registry (ADR 16, no O(n²) over items; found with the Select registry,
/// 2026-12-02). Inside a field each box registers its field behavior after every render (CKG-FOC-02's registration
/// order), so a group render of n boxes looked each one up with a scan, O(n²) per render, and mounting or unmounting n boxes
/// cost O(n²) too. The cost is the context's own count of the list slots its registry's bookkeeping touches, not a wall
/// time, as <c>StoreScalingTests</c> counts the store's subscriptions.
/// </summary>
public sealed class CheckboxGroupRegistryScalingTests
{
    private const int Small = 2_000;
    private const int Large = Small * 8;

    // A box touches one slot as it is added, one per later registration and one as it is removed, its membership tests one
    // each, and at most three of the compactions and renumbering its removal takes part in. A scan per registration and
    // per removal, as the registry had before, touches thousands of slots per box here.
    private const int SlotsPerBox = 12;

    [Fact(DisplayName = "port: registering, re-registering on a render and unregistering n group members grows linearly with n")]
    [Trait("Requirement", "CKG-FOC-02")]
    public void Registering_re_registering_and_unregistering_n_group_members_grows_linearly_with_n()
    {
        long small = MountRenderAndUnmount(Small, lastFirst: true) + MountRenderAndUnmount(Small, lastFirst: false);
        long large = MountRenderAndUnmount(Large, lastFirst: true) + MountRenderAndUnmount(Large, lastFirst: false);

        Assert.True(small <= 2L * SlotsPerBox * Small, $"{Small} boxes touched {small} slots in the two orders, over {SlotsPerBox} per box and order.");
        Assert.True(large <= 2L * SlotsPerBox * Large, $"{Large} boxes touched {large} slots in the two orders, over {SlotsPerBox} per box and order.");
        Assert.True(large < small * 9, $"{Large} boxes touched {large} slots, {large / (double)small:F1} times the {small} of {Small} (linear is about 8, quadratic about 64).");
    }

    // Every box registers after its first render, again after a group render, then unregisters; the last registered first,
    // as Blazor disposes a list's children, or the first, as a list that drops its leading boxes does.
    private static long MountRenderAndUnmount(int boxes, bool lastFirst)
    {
        CheckboxGroupContext group = new([], static (_, _) => Task.FromResult(true), static () => { });
        DefaultFormScope formless = new();
        CheckableFieldBehavior[] mounted = new CheckableFieldBehavior[boxes];
        for (int i = 0; i < boxes; i++)
        {
            mounted[i] = new CheckableFieldBehavior("box-" + i, formless, null!, static () => { }, static _ => Task.CompletedTask, static _ => Task.CompletedTask);
            group.RegisterMember(mounted[i], "value-" + i);
        }

        for (int i = 0; i < boxes; i++)
        {
            group.RegisterMember(mounted[i], "value-" + i);
        }

        for (int step = 0; step < boxes; step++)
        {
            group.UnregisterMember(mounted[lastFirst ? boxes - 1 - step : step]);
        }

        return group.RegistrySlots;
    }
}
