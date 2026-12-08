// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests;

/// <summary>
/// The cost of a filterable menu's per-item bookkeeping (ADR 16, no O(n²) over items; the follow-up of the item
/// registries, 2026-12-02): the filter's keyed registry of its items (CMP-STA-19), a filter group's members, whose
/// visibility decides whether the group is hidden (MNU-STA-24), and the List's report of the items' rendered texts, which
/// the filter joins to its items by id (MNU-STA-17; the follow-up of the listener lists, 2026-12-03). Each cost is the
/// owner's own count of the slots its bookkeeping touches, not a wall time, as <c>StoreScalingTests</c> counts the store's
/// subscriptions.
/// </summary>
public sealed class MenuFilterScalingTests
{
    private const int Small = 2_000;
    private const int Large = Small * 8;

    // An item touches one slot as it registers and one as it unregisters, and at most a few of the compactions its removal
    // takes part in. A removal that moves the entries after it, as the registry's ordered map did, touches thousands here.
    private const int SlotsPerItem = 10;

    // A member touches one slot as it registers, one per change of its visibility and one as it leaves. A recomputation
    // that reads every member, as the group's did, touches thousands of slots per member here.
    private const int SlotsPerMember = 10;

    // An item is read once as the report's lookup is built and once as the report joins it. A scan of the items per reported
    // id, as the filter made before, reads a thousand items per item here.
    private const int ReadsPerItem = 4;

    [Fact(DisplayName = "port: registering and unregistering n filter items grows linearly with n")]
    [Trait("Requirement", "CMP-STA-19")]
    public void Registering_and_unregistering_n_filter_items_grows_linearly_with_n()
    {
        long small = RegisterAndUnregister(Small, lastFirst: true) + RegisterAndUnregister(Small, lastFirst: false);
        long large = RegisterAndUnregister(Large, lastFirst: true) + RegisterAndUnregister(Large, lastFirst: false);

        Assert.True(small <= 2L * SlotsPerItem * Small, $"{Small} items touched {small} slots in the two orders, over {SlotsPerItem} per item and order.");
        Assert.True(large <= 2L * SlotsPerItem * Large, $"{Large} items touched {large} slots in the two orders, over {SlotsPerItem} per item and order.");
        Assert.True(large < small * 9, $"{Large} items touched {large} slots, {large / (double)small:F1} times the {small} of {Small} (linear is about 8, quadratic about 64).");
    }

    [Fact(DisplayName = "port: a filter group's n members register, change and unregister in time linear in n")]
    [Trait("Requirement", "MNU-STA-24")]
    public void A_filter_groups_n_members_register_change_and_unregister_in_linear_time()
    {
        long small = Members(Small, lastFirst: true) + Members(Small, lastFirst: false);
        long large = Members(Large, lastFirst: true) + Members(Large, lastFirst: false);

        Assert.True(small <= 2L * SlotsPerMember * Small, $"{Small} members touched {small} slots in the two orders, over {SlotsPerMember} per member and order.");
        Assert.True(large <= 2L * SlotsPerMember * Large, $"{Large} members touched {large} slots in the two orders, over {SlotsPerMember} per member and order.");
        Assert.True(large < small * 9, $"{Large} members touched {large} slots, {large / (double)small:F1} times the {small} of {Small} (linear is about 8, quadratic about 64).");
    }

    [Fact(DisplayName = "port: a filter group is hidden while it has members and none is visible, and shown once one is")]
    [Trait("Requirement", "MNU-STA-24")]
    public void A_filter_group_is_hidden_while_it_has_members_and_none_is_visible()
    {
        int renders = 0;
        MenuFilterGroupContext group = new(null, () => renders++);
        bool[] visible = [false, false, false];
        MenuFilterGroupContext.Member[] members = new MenuFilterGroupContext.Member[3];
        for (int i = 0; i < 3; i++)
        {
            int member = i;
            members[i] = group.Register(() => visible[member]);
        }

        Assert.True(group.Hidden);
        Assert.Equal(1, renders);

        visible[1] = true;
        members[1].Changed();
        Assert.False(group.Hidden);

        visible[2] = true;
        members[2].Changed();
        visible[1] = false;
        members[1].Changed();
        Assert.False(group.Hidden);

        members[2].Dispose();
        Assert.True(group.Hidden);

        members[0].Dispose();
        members[1].Dispose();
        Assert.False(group.Hidden);
        Assert.Equal(4, renders);
    }

    [Fact(DisplayName = "port: a nested filter group counts as one member of its parent, visible while it is not hidden")]
    [Trait("Requirement", "MNU-STA-24")]
    public void A_nested_filter_group_counts_as_one_member_of_its_parent()
    {
        MenuFilterGroupContext parent = new(null, static () => { });
        MenuFilterGroupContext nested = new(parent, static () => { });
        Assert.False(parent.Hidden);

        bool visible = false;
        MenuFilterGroupContext.Member item = nested.Register(() => visible);
        Assert.True(nested.Hidden);
        Assert.True(parent.Hidden);

        visible = true;
        item.Changed();
        Assert.False(nested.Hidden);
        Assert.False(parent.Hidden);

        nested.Dispose();
        Assert.False(parent.Hidden);
    }

    [Fact(DisplayName = "port: a report of n items' texts grows linearly with n")]
    [Trait("Requirement", "MNU-STA-17")]
    public void A_report_of_n_items_texts_grows_linearly_with_n()
    {
        long small = ReportTexts(Small);
        long large = ReportTexts(Large);

        Assert.True(small <= ReadsPerItem * Small, $"A report of {Small} items' texts read {small} items, over {ReadsPerItem} per item.");
        Assert.True(large <= ReadsPerItem * Large, $"A report of {Large} items' texts read {large} items, over {ReadsPerItem} per item.");
        Assert.True(large < small * 9, $"A report of {Large} items' texts read {large} items, {large / (double)small:F1} times the {small} of {Small} (linear is about 8, quadratic about 64).");
    }

    [Fact(DisplayName = "port: a text report sets the text of the first registered item with each reported id, the last text reported for it winning")]
    [Trait("Requirement", "MNU-STA-17")]
    public void A_text_report_sets_the_text_of_the_first_registered_item_with_each_id()
    {
        MenuFilterRootContext filter = NewFilter();
        MenuFilterItem first = new(static () => { }) { Id = "same" };
        MenuFilterItem second = new(static () => { }) { Id = "same" };
        MenuFilterItem other = new(static () => { }) { Id = "other" };
        MenuFilterItem withoutId = new(static () => { });
        foreach (MenuFilterItem item in new[] { first, second, other, withoutId })
        {
            filter.RegisterItem(item);
        }

        filter.SetTexts(["same", "missing", "other", "same"], ["Copy", "Lost", "Paste", "Duplicate"]);

        Assert.Equal("Duplicate", first.Text);
        Assert.Null(second.Text);
        Assert.Equal("Paste", other.Text);
        Assert.Null(withoutId.Text);
    }

    private static MenuFilterRootContext NewFilter() =>
        new(new MenuFilterProviderContext(null), new MenuStore<NoPayload>("popup", "token").CreateContext("Menu"));

    // The items mount and register, then the List reports their rendered texts, in their order.
    private static long ReportTexts(int count)
    {
        MenuFilterRootContext filter = NewFilter();
        MenuFilterItem[] items = new MenuFilterItem[count];
        string[] ids = new string[count];
        string[] texts = new string[count];
        for (int i = 0; i < count; i++)
        {
            ids[i] = "item-" + i;
            texts[i] = "Item " + i;
            items[i] = new MenuFilterItem(static () => { }) { Id = ids[i] };
            filter.RegisterItem(items[i]);
        }

        filter.SetTexts(ids, texts);

        Assert.Equal(texts[0], items[0].Text);
        Assert.Equal(texts[count - 1], items[count - 1].Text);
        return filter.LookupSlots;
    }

    // The items register as a filterable menu's items mount, then unregister; the last registered first, as Blazor disposes a
    // list's children, or the first, as a list that drops its leading items does.
    private static long RegisterAndUnregister(int count, bool lastFirst)
    {
        KeyedItemRegistry<string, string> registry = new(static () => { });
        IDisposable[] registrations = new IDisposable[count];
        for (int i = 0; i < count; i++)
        {
            string key = "item-" + i;
            registrations[i] = registry.Register(key, key);
        }

        registry.Publish();
        for (int step = 0; step < count; step++)
        {
            registrations[lastFirst ? count - 1 - step : step].Dispose();
        }

        Assert.Empty(registry.LiveValues);
        return registry.RegistrySlots;
    }

    // The members register hidden, as a group's items do while a query filters them all out; then the query changes so each
    // turns visible in turn, and back; then they unregister.
    private static long Members(int count, bool lastFirst)
    {
        MenuFilterGroupContext group = new(null, static () => { });
        bool[] visible = new bool[count];
        MenuFilterGroupContext.Member[] members = new MenuFilterGroupContext.Member[count];
        for (int i = 0; i < count; i++)
        {
            int member = i;
            members[i] = group.Register(() => visible[member]);
        }

        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < count; i++)
            {
                visible[i] = pass == 0;
                members[i].Changed();
            }
        }

        Assert.True(group.Hidden);
        for (int step = 0; step < count; step++)
        {
            members[lastFirst ? count - 1 - step : step].Dispose();
        }

        Assert.False(group.Hidden);
        return group.MemberSlots;
    }
}
