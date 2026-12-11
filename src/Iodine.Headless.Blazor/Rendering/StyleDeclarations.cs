using System.Buffers;

namespace Iodine.Headless.Blazor.Rendering;

// ADR 02 decision 2; RND-DOM-16
/// <summary>Provides the parsing, merging and serialization of inline style strings as lists of declarations.</summary>
/// <remarks>
/// A style string is split on <c>;</c> outside parentheses and quotes, and each declaration <c>name: value</c> is trimmed.
/// Declarations are merged by name with first-seen order kept and the later value winning, and serialized as
/// <c>name: value; name: value;</c>.
/// </remarks>
internal static class StyleDeclarations
{
    private const int StackSlotLimit = 32;
    private const int StackCharLimit = 512;

    private static readonly SearchValues<char> s_specialChars = SearchValues.Create("\"'(");

    public static string Merge(string ours, string theirs)
    {
        Span<DeclSlice> stackSlots = stackalloc DeclSlice[StackSlotLimit];
        DeclSlice[]? rentedSlots = null;
        Span<DeclSlice> slots = stackSlots;
        int count = 0;

        ParseSource(ours, sourceIndex: 0, ref slots, ref rentedSlots, ref count, ours, theirs, null, null);
        ParseSource(theirs, sourceIndex: 1, ref slots, ref rentedSlots, ref count, ours, theirs, null, null);

        string result = Serialize(slots[..count], ours, theirs, null, null);
        if (rentedSlots is not null)
        {
            ArrayPool<DeclSlice>.Shared.Return(rentedSlots);
        }

        return result;
    }

    public static string? MergeFour(string? s0, string? s1, string? s2, string? s3)
    {
        bool has0 = !string.IsNullOrWhiteSpace(s0);
        bool has1 = !string.IsNullOrWhiteSpace(s1);
        bool has2 = !string.IsNullOrWhiteSpace(s2);
        bool has3 = !string.IsNullOrWhiteSpace(s3);
        int nonEmpty = (has0 ? 1 : 0) + (has1 ? 1 : 0) + (has2 ? 1 : 0) + (has3 ? 1 : 0);
        if (nonEmpty == 0)
        {
            return null;
        }

        if (nonEmpty == 1)
        {
            return has0 ? s0 : has1 ? s1 : has2 ? s2 : s3;
        }

        Span<DeclSlice> stackSlots = stackalloc DeclSlice[StackSlotLimit];
        DeclSlice[]? rentedSlots = null;
        Span<DeclSlice> slots = stackSlots;
        int count = 0;

        if (has0)
        {
            ParseSource(s0!, 0, ref slots, ref rentedSlots, ref count, s0, s1, s2, s3);
        }

        if (has1)
        {
            ParseSource(s1!, 1, ref slots, ref rentedSlots, ref count, s0, s1, s2, s3);
        }

        if (has2)
        {
            ParseSource(s2!, 2, ref slots, ref rentedSlots, ref count, s0, s1, s2, s3);
        }

        if (has3)
        {
            ParseSource(s3!, 3, ref slots, ref rentedSlots, ref count, s0, s1, s2, s3);
        }

        string result = Serialize(slots[..count], s0, s1, s2, s3);
        if (rentedSlots is not null)
        {
            ArrayPool<DeclSlice>.Shared.Return(rentedSlots);
        }

        return result;
    }

    private static void ParseSource(
        string css,
        byte sourceIndex,
        ref Span<DeclSlice> slots,
        ref DeclSlice[]? rentedSlots,
        ref int count,
        string? s0,
        string? s1,
        string? s2,
        string? s3)
    {
        ReadOnlySpan<char> span = css.AsSpan();
        int length = span.Length;
        if (!span.ContainsAny(s_specialChars))
        {
            int pos = 0;
            while (pos < length)
            {
                int semi = span[pos..].IndexOf(';');
                int declLen = semi < 0 ? length - pos : semi;
                AddDeclarationSimple(css, sourceIndex, pos, declLen, ref slots, ref rentedSlots, ref count, s0, s1, s2, s3);
                if (semi < 0)
                {
                    break;
                }

                pos += semi + 1;
            }

            return;
        }

        int start = 0;
        int depth = 0;
        char quote = '\0';
        for (int i = 0; i <= length; i++)
        {
            char c = i < length ? css[i] : ';';
            if (quote != '\0')
            {
                if (c == quote)
                {
                    quote = '\0';
                }

                continue;
            }

            switch (c)
            {
                case '"':
                case '\'':
                    quote = c;
                    break;
                case '(':
                    depth++;
                    break;
                case ')':
                    if (depth > 0)
                    {
                        depth--;
                    }

                    break;
                case ';' when depth == 0:
                    AddDeclaration(css, sourceIndex, start, i - start, ref slots, ref rentedSlots, ref count, s0, s1, s2, s3);
                    start = i + 1;
                    break;
            }
        }
    }

    private static void AddDeclarationSimple(
        string css,
        byte sourceIndex,
        int offset,
        int length,
        ref Span<DeclSlice> slots,
        ref DeclSlice[]? rentedSlots,
        ref int count,
        string? s0,
        string? s1,
        string? s2,
        string? s3)
    {
        int colon = css.AsSpan(offset, length).IndexOf(':');
        if (colon < 0)
        {
            return;
        }

        InsertDeclaration(css, sourceIndex, offset, length, colon, ref slots, ref rentedSlots, ref count, s0, s1, s2, s3);
    }

    private static void AddDeclaration(
        string css,
        byte sourceIndex,
        int offset,
        int length,
        ref Span<DeclSlice> slots,
        ref DeclSlice[]? rentedSlots,
        ref int count,
        string? s0,
        string? s1,
        string? s2,
        string? s3)
    {
        ReadOnlySpan<char> declaration = css.AsSpan(offset, length);
        int colon = declaration.ContainsAny(s_specialChars) ? IndexOfColon(declaration) : declaration.IndexOf(':');
        if (colon < 0)
        {
            return;
        }

        InsertDeclaration(css, sourceIndex, offset, length, colon, ref slots, ref rentedSlots, ref count, s0, s1, s2, s3);
    }

    private static void InsertDeclaration(
        string css,
        byte sourceIndex,
        int offset,
        int length,
        int colon,
        ref Span<DeclSlice> slots,
        ref DeclSlice[]? rentedSlots,
        ref int count,
        string? s0,
        string? s1,
        string? s2,
        string? s3)
    {

        int nameStart = offset;
        int nameEnd = offset + colon;
        TrimBounds(css, ref nameStart, ref nameEnd);
        int nameLength = nameEnd - nameStart;
        if (nameLength == 0)
        {
            return;
        }

        int valueStart = offset + colon + 1;
        int valueEnd = offset + length;
        TrimBounds(css, ref valueStart, ref valueEnd);
        int valueLength = valueEnd - valueStart;

        ReadOnlySpan<char> nameSpan = css.AsSpan(nameStart, nameLength);
        for (int i = 0; i < count; i++)
        {
            ref DeclSlice existing = ref slots[i];
            if (existing.NameLength == nameLength
                && nameSpan.SequenceEqual(GetSource(existing.NameSource, s0, s1, s2, s3).AsSpan(existing.NameStart, existing.NameLength)))
            {
                existing.ValueSource = sourceIndex;
                existing.ValueStart = valueStart;
                existing.ValueLength = valueLength;
                return;
            }
        }

        if (count == slots.Length)
        {
            DeclSlice[] grown = ArrayPool<DeclSlice>.Shared.Rent(slots.Length * 2);
            slots[..count].CopyTo(grown);
            if (rentedSlots is not null)
            {
                ArrayPool<DeclSlice>.Shared.Return(rentedSlots);
            }

            rentedSlots = grown;
            slots = grown;
        }

        slots[count++] = new DeclSlice
        {
            NameSource = sourceIndex,
            ValueSource = sourceIndex,
            NameStart = nameStart,
            NameLength = nameLength,
            ValueStart = valueStart,
            ValueLength = valueLength,
        };
    }

    private static string Serialize(ReadOnlySpan<DeclSlice> slots, string? s0, string? s1, string? s2, string? s3)
    {
        int count = slots.Length;
        if (count == 0)
        {
            return string.Empty;
        }

        // Format: "name: value; name: value;" -> per entry: name + ": " (2) + value + ';' (1) + separator ' ' (1 for i > 0)
        int totalLength = (count * 3) + (count - 1);
        for (int i = 0; i < count; i++)
        {
            totalLength += slots[i].NameLength + slots[i].ValueLength;
        }

        char[]? rentedChars = null;
        Span<char> buffer = totalLength <= StackCharLimit
            ? stackalloc char[StackCharLimit]
            : (rentedChars = ArrayPool<char>.Shared.Rent(totalLength));

        int pos = 0;
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
            {
                buffer[pos++] = ' ';
            }

            ref readonly DeclSlice slot = ref slots[i];
            ReadOnlySpan<char> name = GetSource(slot.NameSource, s0, s1, s2, s3).AsSpan(slot.NameStart, slot.NameLength);
            name.CopyTo(buffer[pos..]);
            pos += name.Length;
            buffer[pos++] = ':';
            buffer[pos++] = ' ';
            if (slot.ValueLength > 0)
            {
                ReadOnlySpan<char> val = GetSource(slot.ValueSource, s0, s1, s2, s3).AsSpan(slot.ValueStart, slot.ValueLength);
                val.CopyTo(buffer[pos..]);
                pos += val.Length;
            }

            buffer[pos++] = ';';
        }

        string result = new(buffer[..pos]);
        if (rentedChars is not null)
        {
            ArrayPool<char>.Shared.Return(rentedChars);
        }

        return result;
    }

    private static string GetSource(byte index, string? s0, string? s1, string? s2, string? s3) => index switch
    {
        0 => s0!,
        1 => s1!,
        2 => s2!,
        _ => s3!,
    };

    private static void TrimBounds(string text, ref int start, ref int end)
    {
        while (start < end && char.IsWhiteSpace(text[start]))
        {
            start++;
        }

        while (end > start && char.IsWhiteSpace(text[end - 1]))
        {
            end--;
        }
    }

    // The first ':' outside quotes and parentheses; a custom property name (--x) or a value such as url("a:b") never splits.
    private static int IndexOfColon(ReadOnlySpan<char> declaration)
    {
        int depth = 0;
        char quote = '\0';
        for (int i = 0; i < declaration.Length; i++)
        {
            char c = declaration[i];
            if (quote != '\0')
            {
                if (c == quote)
                {
                    quote = '\0';
                }

                continue;
            }

            switch (c)
            {
                case '"':
                case '\'':
                    quote = c;
                    break;
                case '(':
                    depth++;
                    break;
                case ')':
                    depth--;
                    break;
                case ':' when depth == 0:
                    return i;
            }
        }

        return -1;
    }

    private struct DeclSlice
    {
        public byte NameSource;
        public byte ValueSource;
        public int NameStart;
        public int NameLength;
        public int ValueStart;
        public int ValueLength;
    }
}
