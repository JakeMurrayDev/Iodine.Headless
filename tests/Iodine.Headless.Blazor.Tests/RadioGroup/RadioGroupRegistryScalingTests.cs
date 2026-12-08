// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests;

/// <summary>
/// The cost of registering and unregistering a group's radios (ADR 16, no O(n²) over items; found with the Select registry,
/// 2026-12-02). The group keeps its radios in mount order for the field's representative radio and its refresh
/// (RDG-FOC-07); mounting or unmounting n radios costs O(n) bookkeeping. The cost is the context's own count of the list
/// slots its registry's bookkeeping touches, not a wall time, as <c>StoreScalingTests</c> counts the store's subscriptions.
/// </summary>
public sealed class RadioGroupRegistryScalingTests
{
    private const int Small = 2_000;
    private const int Large = Small * 8;

    // A radio touches one slot as it is added and one as it is removed, its membership tests one each, and at most three of
    // the compactions and renumbering its removal takes part in: 7 per radio. A scan per removal, as the registry had
    // before, touches thousands of slots per radio here.
    private const int SlotsPerRadio = 10;

    [Fact(DisplayName = "port: registering and unregistering n radios with a group grows linearly with n")]
    [Trait("Requirement", "RDG-FOC-07")]
    public void Registering_and_unregistering_n_radios_with_a_group_grows_linearly_with_n()
    {
        long small = MountAndUnmount(Small, lastFirst: true) + MountAndUnmount(Small, lastFirst: false);
        long large = MountAndUnmount(Large, lastFirst: true) + MountAndUnmount(Large, lastFirst: false);

        Assert.True(small <= 2L * SlotsPerRadio * Small, $"{Small} radios touched {small} slots in the two orders, over {SlotsPerRadio} per radio and order.");
        Assert.True(large <= 2L * SlotsPerRadio * Large, $"{Large} radios touched {large} slots in the two orders, over {SlotsPerRadio} per radio and order.");
        Assert.True(large < small * 9, $"{Large} radios touched {large} slots, {large / (double)small:F1} times the {small} of {Small} (linear is about 8, quadratic about 64).");
    }

    // Every radio registers, as a group's radios mount, then unregisters; the last registered first, as Blazor disposes a
    // list's children, or the first, as a list that drops its leading radios does.
    private static long MountAndUnmount(int radios, bool lastFirst)
    {
        RadioGroupContext<string> group = new(static (_, _) => Task.FromResult(true), static () => { });
        RadioRoot<string>[] mounted = new RadioRoot<string>[radios];
        for (int i = 0; i < radios; i++)
        {
            mounted[i] = new RadioRoot<string>();
            group.Register(mounted[i]);
        }

        for (int step = 0; step < radios; step++)
        {
            group.Unregister(mounted[lastFirst ? radios - 1 - step : step]);
        }

        return group.RegistrySlots;
    }
}
