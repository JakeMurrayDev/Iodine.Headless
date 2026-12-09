using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

// Family tests use the project's root namespace (tests/Iodine.Headless.Blazor.Tests.Components/CONTEXT.md).
namespace Iodine.Headless.Blazor.Tests.Components;

/// <summary>
/// L2: a submenu and its parent menu, over <see cref="MenuSubmenuCloseHost"/>: the tree's `item-press` close as each menu
/// hears it (MNU-PTR-15, MNU-DIS-06, MNU-EVT-14) and the subscriptions a submenu adds to its parent (MNU-STA-08, MNU-STR-11;
/// MNU-EDGE-11's titles, ported as render and subscription counts on 2026-12-01).
/// </summary>
public sealed class MenuSubmenuTreeTests : BunitContext
{
    public MenuSubmenuTreeTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddIodineHeadlessBlazor();
    }

    // useMenuItemCommonProps.ts:100-106, MenuPopup.tsx:109-116: every popup of the tree hears its `close` and closes with
    // the reason and the click; the parent-close cascade (MenuPositioner.tsx:161-167) runs only after, on a closed submenu
    // (the Menu audit's F4, 2026-12-01).
    [Theory(DisplayName = "port: an item press closes the submenu once, with the reason and the click")]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Requirement", "MNU-PTR-15")]
    [Trait("Requirement", "MNU-DIS-06")]
    [Trait("Requirement", "MNU-EVT-14")]
    public async Task An_item_press_closes_the_submenu_once_with_the_reason_and_the_click(bool asyncHandler)
    {
        IRenderedComponent<MenuSubmenuCloseHost> cut = Render<MenuSubmenuCloseHost>(p => p.Add(x => x.AsyncHandler, asyncHandler));

        await cut.Find("[data-testid=copy]").ClickAsync(new MouseEventArgs { Type = "click", Detail = 1 });

        cut.WaitForAssertion(() => Assert.False(cut.FindComponent<MenuSubmenuRoot>().Instance.Store.State.Popup.EffectiveOpen));
        OpenChangeEventDetails change = Assert.Single(cut.Instance.SubmenuChanges);
        Assert.Equal(EventReason.ItemPress, change.Reason);
        Assert.Equal("click", change.Event.Type);
    }

    // MenuRoot.test.tsx "releases the subscriptions a submenu adds to its parent store when it unmounts" (MenuStore.ts:190-218):
    // the port's submenu registers with its parent menu and subscribes to its store (MenuRootBehavior.Attach), and both go
    // with it; mounted and unmounted three times, the parent ends where it started.
    [Fact(DisplayName = "port: releases the subscriptions a submenu adds to its parent store when it unmounts")]
    [Trait("Requirement", "MNU-STA-08")]
    [Trait("Requirement", "MNU-STR-11")]
    [Trait("Requirement", "MNU-EDGE-11")]
    [Trait("Coverage", "audit-2026-12-01-menu-F8")]
    public void Releases_the_subscriptions_a_submenu_adds_to_its_parent_store()
    {
        IRenderedComponent<MenuSubmenuCloseHost> cut = Render<MenuSubmenuCloseHost>(p => p.Add(x => x.Mounted, false));
        MenuStore<NoPayload> parent = cut.FindComponent<MenuRoot<NoPayload>>().Instance.Store;
        int baseline = ActiveSubscriptions(parent);
        Assert.Empty(parent.Context!.ChildMenus);

        for (int i = 0; i < 3; i++)
        {
            cut.Render(p => p.Add(x => x.Mounted, true));
            Assert.Single(parent.Context.ChildMenus);
            Assert.True(ActiveSubscriptions(parent) > baseline);

            cut.Render(p => p.Add(x => x.Mounted, false));
            Assert.Empty(parent.Context.ChildMenus);
            Assert.Equal(baseline, ActiveSubscriptions(parent));
        }
    }

    // MenuRoot.test.tsx "notifies submenu subscribers when shared parent state changes under StrictMode" (MenuStore.ts:190-218),
    // without StrictMode's double invocation, which Blazor has no counterpart of: a value the submenu reads through its parent
    // (the root id) notifies the submenu's own subscribers.
    [Fact(DisplayName = "port: notifies submenu subscribers when shared parent state changes")]
    [Trait("Requirement", "MNU-STA-08")]
    [Trait("Requirement", "MNU-EDGE-11")]
    [Trait("Coverage", "audit-2026-12-01-menu-F8")]
    public async Task Notifies_submenu_subscribers_when_shared_parent_state_changes()
    {
        IRenderedComponent<MenuSubmenuCloseHost> cut = Render<MenuSubmenuCloseHost>();
        MenuStore<NoPayload> parent = cut.FindComponent<MenuRoot<NoPayload>>().Instance.Store;
        MenuStore<NoPayload> submenu = cut.FindComponent<MenuSubmenuRoot>().Instance.Store;
        int notified = 0;
        using IDisposable subscription = submenu.Subscribe(_ => notified++);

        await cut.InvokeAsync(() => parent.SetRootFields(parent.State.Disabled, parent.State.Modal, "next-root-id", parent.State.HighlightItemOnHover));

        Assert.True(notified > 0);
        Assert.Equal("next-root-id", ((IMenuState)submenu.State).RootId);
    }

    // trackSubscriptions (MenuRoot.test.tsx): the listeners and selector subscriptions the store holds now, without the
    // tombstones a pass leaves.
    private static int ActiveSubscriptions(object store)
    {
        int count = 0;
        for (Type? type = store.GetType(); type is not null; type = type.BaseType)
        {
            foreach (string name in new[] { "listeners", "subscriptions" })
            {
                if (type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(store) is System.Collections.IEnumerable entries)
                {
                    foreach (object? entry in entries)
                    {
                        count += entry is null ? 0 : 1;
                    }
                }
            }
        }

        return count;
    }
}
