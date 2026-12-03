namespace Iodine.Headless.Interop;

// ADR 04 Amendments 2026-12-03 (the final review of the same day): a part's count of the flips of its open state starts at
// the state it is first shown in, so it is odd while C# shows the part open and even while closed. Every count then names
// C#'s open state on its own: a module takes a count only when its page shows that state, and never takes the page's state
// for C#'s, so a count the attach carried that the page did not show is repaired by the next resync.
/// <summary>The count of a part's open changes that each completion of its <c>transitions</c>, <c>collapsible</c> or <c>navigation-menu</c> handle carries.</summary>
internal static class OpenRevisions
{
    /// <summary>Returns the count after the part shows <paramref name="open"/>: the same count when its parity already names that state, otherwise the next one.</summary>
    /// <param name="revision">The count so far; 0 before the part's first state.</param>
    /// <param name="open">The open state the part shows now.</param>
    /// <returns>The count, odd when <paramref name="open"/> is <see langword="true"/> and even when it is <see langword="false"/>.</returns>
    public static int Next(int revision, bool open) => ((revision & 1) == 1) == open ? revision : revision + 1;
}
