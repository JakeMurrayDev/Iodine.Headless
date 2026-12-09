using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Iodine.Headless.Blazor;

// MNU-STA-24, DOM-20 (filter-dropdown/group/useFilterDropdownGroup.ts:12-64, menu/filter-root/MenuFilterGroup.tsx): what a
// Menu.Group or Menu.RadioGroup of a filterable menu cascades to its subtree. Its items and nested groups register as
// members; it is hidden while it has members and none is visible (a visible set that does not exist leaves every item
// visible, so isGroupHidden's null check is the members' own state here). A nested group is one member of its parent,
// whose visibility is its own hidden state.
/// <summary>Represents the filter half of a group in a filterable menu: its members and whether the query hides it.</summary>
internal sealed class MenuFilterGroupContext : IDisposable
{
    private readonly Action hiddenChanged;
    private readonly Member? inParent;
    private readonly RenderFragment<RenderFragment?> cascade;

    // ADR 16 (a Menu filter group's members, 2026-12-03): the group kept its members in a List, rescanned for a visible one at
    // every registration and every change of a member's visibility, and scanned by each removal, so n members cost O(n²) at
    // mount, unmount and every query change. Each member now keeps the visibility it last reported, and the group counts its
    // members and the visible ones; a member's visibility changes only through Changed (an item's SetVisible, a nested
    // group's Hidden), which re-reads it.
    private int memberCount;
    private int visibleCount;
    private long memberSlots;

    /// <summary>Initializes a new instance of the <see cref="MenuFilterGroupContext"/> class.</summary>
    /// <param name="parent">The enclosing group's context, or <see langword="null"/>.</param>
    /// <param name="hiddenChanged">The callback run when <see cref="Hidden"/> changes: the group's render.</param>
    public MenuFilterGroupContext(MenuFilterGroupContext? parent, Action hiddenChanged)
    {
        this.hiddenChanged = hiddenChanged;
        cascade = content => builder =>
        {
            builder.OpenComponent<CascadingValue<MenuFilterGroupContext>>(0);
            builder.AddComponentParameter(1, nameof(CascadingValue<MenuFilterGroupContext>.Value), this);
            builder.AddComponentParameter(2, nameof(CascadingValue<MenuFilterGroupContext>.IsFixed), true);
            builder.AddComponentParameter(3, nameof(CascadingValue<MenuFilterGroupContext>.ChildContent), content);
            builder.CloseComponent();
        };
        inParent = parent?.Register(() => !Hidden);
    }

    /// <summary>Gets a value indicating whether the query hides the group: it has members and none is visible.</summary>
    public bool Hidden { get; private set; }

    // A deterministic measure of the members' bookkeeping, which MenuFilterGroupScalingTests reads instead of a wall time (the
    // StoreScalingTests precedent, ADR 05 Amendments 2026-12-01).
    /// <summary>Gets the number of member slots the group's bookkeeping has touched since it was created.</summary>
    /// <value>One per member registered, per change a member reports and per member removed.</value>
    internal long MemberSlots => memberSlots;

    /// <inheritdoc />
    public void Dispose() => inParent?.Dispose();

    /// <summary>Registers a member: an item, or a nested group.</summary>
    /// <param name="visible">Reads whether the member is visible.</param>
    /// <returns>The member; <see cref="Member.Changed"/> reports a change of its visibility, and disposing it unregisters it.</returns>
    public Member Register(Func<bool> visible)
    {
        Member member = new(this, visible);
        memberSlots++;
        memberCount++;
        if (member.IsVisible)
        {
            visibleCount++;
        }

        Recompute();
        return member;
    }

    /// <summary>Wraps the group's content in the cascade of this context.</summary>
    /// <param name="content">The group's content.</param>
    /// <returns>The wrapped content.</returns>
    public RenderFragment Cascade(RenderFragment? content) => cascade(content);

    private void Recompute()
    {
        bool hidden = memberCount > 0 && visibleCount == 0;
        if (hidden != Hidden)
        {
            Hidden = hidden;
            hiddenChanged();
            inParent?.Changed();
        }
    }

    /// <summary>Represents one member of a group.</summary>
    internal sealed class Member(MenuFilterGroupContext owner, Func<bool> visible) : IDisposable
    {
        private bool disposed;

        /// <summary>Gets the reader of the member's visibility.</summary>
        public Func<bool> Visible { get; } = visible;

        /// <summary>Gets a value indicating whether the member was visible when it last registered or reported a change.</summary>
        public bool IsVisible { get; private set; } = visible();

        /// <inheritdoc />
        public void Dispose()
        {
            if (!disposed)
            {
                disposed = true;
                owner.memberSlots++;
                owner.memberCount--;
                if (IsVisible)
                {
                    owner.visibleCount--;
                }

                owner.Recompute();
            }
        }

        /// <summary>Reports that the member's visibility changed.</summary>
        public void Changed()
        {
            if (disposed)
            {
                return;
            }

            owner.memberSlots++;
            bool now = Visible();
            if (now != IsVisible)
            {
                IsVisible = now;
                owner.visibleCount += now ? 1 : -1;
            }

            owner.Recompute();
        }
    }
}
