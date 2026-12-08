using Iodine.Headless.Blazor.Interop;
using Microsoft.AspNetCore.Components;

namespace Iodine.Headless.Blazor;

// Audit F4 (2026-12-01; ADR 16, interop that can be batched; ADR 04 Amendments 2026-11-18, the `toast` scope): a list
// write that moves the stack changes the stack variables of every root (an add at the front shifts every index, a
// measurement every older offset). Base UI writes them in the same React commit; here each root sent its own update, N
// messages per write. A viewport cascades this to the roots it holds, and sends their values in its one update. A root
// registers itself, marks the stack changed when its values change, and asks for a flush after its render, which sends
// only when the viewport's own render did not already.
/// <summary>The roots a toast viewport holds, whose stack variables it sends in its update.</summary>
internal sealed class ToastViewportStack(Func<Task> flush)
{
    private static readonly IReadOnlyList<ToastStackOptions> s_none = [];

    private readonly List<IToastStackSource> roots = [];
    private ElementReference[] elements = [];
    private ToastStackOptions[] sources = [];
    private IReadOnlyList<ToastStackOptions> entries = s_none;
    private bool dirty;

    /// <summary>Gets the elements of the roots with stack values, in the order of <see cref="Entries"/>.</summary>
    /// <value>The array of the last <see cref="Refresh"/>; the same array while nothing changed.</value>
    public ElementReference[] Elements => elements;

    /// <summary>Gets the stack values of the roots, each naming its element by its index in <see cref="Elements"/>.</summary>
    /// <value>The list of the last <see cref="Refresh"/>; the same list while nothing changed.</value>
    public IReadOnlyList<ToastStackOptions> Entries => entries;

    public void Add(IToastStackSource root)
    {
        roots.Add(root);
        dirty = true;
    }

    public void Remove(IToastStackSource root)
    {
        dirty |= roots.Remove(root);
    }

    public void MarkChanged() => dirty = true;

    // A root's render changed its values or its element: sends them unless the viewport's render already did.
    public Task FlushAsync() => dirty ? flush() : Task.CompletedTask;

    /// <summary>Reads every root's element and values, and builds new lists when one of them changed.</summary>
    /// <returns><see langword="true"/> when <see cref="Elements"/> and <see cref="Entries"/> are new.</returns>
    public bool Refresh()
    {
        dirty = false;
        int count = 0;
        bool changed = false;
        for (int i = 0; i < roots.Count; i++)
        {
            IToastStackSource root = roots[i];
            if (root.StackElement is not { } element || root.StackValues is not { } values)
            {
                continue;
            }

            changed |= count >= sources.Length || !ReferenceEquals(sources[count], values) || !ToastPartHandle.SameElement(elements[count], element);
            count++;
        }

        if (!changed && count == sources.Length)
        {
            return false;
        }

        ElementReference[] nextElements = new ElementReference[count];
        ToastStackOptions[] nextSources = new ToastStackOptions[count];
        ToastStackOptions[] nextEntries = new ToastStackOptions[count];
        int index = 0;
        for (int i = 0; i < roots.Count; i++)
        {
            IToastStackSource root = roots[i];
            if (root.StackElement is not { } element || root.StackValues is not { } values)
            {
                continue;
            }

            nextElements[index] = element;
            nextSources[index] = values;
            nextEntries[index] = values with { RootRef = index };
            index++;
        }

        elements = nextElements;
        sources = nextSources;
        entries = nextEntries;
        return true;
    }
}

/// <summary>A toast root whose stack variables its viewport sends.</summary>
internal interface IToastStackSource
{
    /// <summary>Gets the root's element.</summary>
    /// <value><see langword="null"/> before the root's first render.</value>
    ElementReference? StackElement { get; }

    /// <summary>Gets the root's stack values.</summary>
    /// <value>A new record whenever one of them changes; <see langword="null"/> before the root's first render.</value>
    ToastStackOptions? StackValues { get; }
}
