using Bunit;

// Family tests use the project's root namespace.
namespace Iodine.Headless.Blazor.Tests.Components;

// The Combobox audit's F6 follow-up and its independent review (ADR 04 Amendments 2026-12-02): the input's acknowledgement of a
// typed report that changed the filtered items waits until the mounted lists have rendered them (ComboboxStore's
// ItemsRenderPending), so the keys the input's handle replays at the acknowledgement meet the query's items. The review asked
// that every mounted list count, that a list registering twice count once, and that the wait be bounded, so a list that
// never renders the items cannot stall the held keys and a controlled write.
/// <summary>The store's wait for the lists' render of a typed report's items, at L2.</summary>
public sealed class AutocompleteItemsRenderTests : IDisposable
{
    private readonly ComboboxTestContext test = AutocompleteTesting.CreateContext();

    /// <inheritdoc />
    public void Dispose() => test.Dispose();

    [Fact(DisplayName = "port: a typed change of the filtered items waits for every mounted list's render, and a list registered twice counts once")]
    [Trait("Requirement", "CMB-KEY-02")]
    public async Task A_typed_change_of_the_filtered_items_waits_for_every_mounted_lists_render()
    {
        IRenderedComponent<AutocompleteStoreHost> cut = test.Context.Render<AutocompleteStoreHost>();
        ComboboxStore<string> store = cut.Instance.Root!.Store;
        object first = new();
        object second = new();
        store.RegisterListPart(first);
        store.RegisterListPart(first);
        store.RegisterListPart(second);
        int rendered = 0;
        store.ItemsRendered += () => rendered++;

        // `l` leaves alpha alone of alpha and beta.
        await cut.InvokeAsync(() => store.HandleInputChangeAsync("l", typed: true, composing: false, EventSnapshot.CreatePlaceholder(), seq: 1));
        int revision = store.State.MembershipRevision;
        bool pendingAtFirst = store.ItemsRenderPending;
        store.NoteListRendered(first, revision);
        bool pendingAtSecond = store.ItemsRenderPending;
        store.NoteListRendered(second, revision);

        Assert.Equal((true, true, false, 1), (pendingAtFirst, pendingAtSecond, store.ItemsRenderPending, rendered));
    }

    [Fact(DisplayName = "port: the wait for a list that never renders a typed change's items ends at the input's bound of one second")]
    [Trait("Requirement", "CMB-KEY-02")]
    public async Task The_wait_for_a_list_that_never_renders_ends_at_the_inputs_bound()
    {
        Microsoft.Extensions.Time.Testing.FakeTimeProvider clock = new();
        using ComboboxTestContext clocked = new();
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<TimeProvider>(clocked.Context.Services, clock);
        clocked.Context.Renderer.SetRendererInfo(new Microsoft.AspNetCore.Components.RendererInfo("Server", isInteractive: true));
        IRenderedComponent<AutocompleteStoreHost> cut = clocked.Context.Render<AutocompleteStoreHost>();
        ComboboxStore<string> store = cut.Instance.Root!.Store;
        store.RegisterListPart(new object());
        int rendered = 0;
        store.ItemsRendered += () => rendered++;

        await cut.InvokeAsync(() => store.HandleInputChangeAsync("l", typed: true, composing: false, EventSnapshot.CreatePlaceholder(), seq: 1));
        bool pending = store.ItemsRenderPending;
        clock.Advance(TimeSpan.FromMilliseconds(999));
        int beforeBound = rendered;
        clock.Advance(TimeSpan.FromMilliseconds(1));
        cut.WaitForState(() => rendered == 1);

        Assert.Equal((true, 0, false), (pending, beforeBound, store.ItemsRenderPending));
    }
}
