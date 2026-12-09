using System.Net;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;

namespace Iodine.Headless.Blazor;

// MNU-STA-17, MNU-EDGE-09 (useFilterDropdownItem.ts:13-25, `childrenText`; the Menu audit's F3, 2026-12-01): a filtered-out
// item renders no element whose text the List's handle could read, so its children stand in. The fragment writes its frames
// into a builder of its own and nothing is rendered: text and markup (tags dropped, entities decoded) are concatenated, and
// a component is recursed through its ChildContent, as Base UI recurses an element's `props.children`; attributes and
// anything else read as nothing.
/// <summary>Reads the string content of the children a fragment writes, without rendering it.</summary>
internal static class MenuChildrenText
{
    // A fragment that writes itself again through a component's ChildContent stops here.
    private const int MaxDepth = 32;

    /// <summary>Reads the string content of the children <paramref name="fragment"/> writes.</summary>
    /// <param name="fragment">The fragment, or <see langword="null"/>.</param>
    /// <returns>The concatenated text, or the empty string.</returns>
    public static string Read(RenderFragment? fragment)
    {
        if (fragment is null)
        {
            return string.Empty;
        }

        StringBuilder text = new();
        Append(fragment, text, 0);
        return text.ToString();
    }

    private static void Append(RenderFragment fragment, StringBuilder text, int depth)
    {
        if (depth > MaxDepth)
        {
            return;
        }

        using RenderTreeBuilder builder = new();
        fragment(builder);
#pragma warning disable BL0006 // The frames are read through the public GetFrames(), as the render pipeline does (ADR 02 decision 1).
        ArrayRange<RenderTreeFrame> frames = builder.GetFrames();
        for (int i = 0; i < frames.Count; i++)
        {
            ref RenderTreeFrame frame = ref frames.Array[i];
            switch (frame.FrameType)
            {
                case RenderTreeFrameType.Text:
                    text.Append(frame.TextContent);
                    break;
                case RenderTreeFrameType.Markup:
                    AppendMarkup(frame.MarkupContent, text);
                    break;
                case RenderTreeFrameType.Attribute when frame.AttributeValue is RenderFragment children
                    && string.Equals(frame.AttributeName, "ChildContent", StringComparison.Ordinal):
                    Append(children, text, depth + 1);
                    break;
            }
        }
#pragma warning restore BL0006
    }

    // A markup frame's text content: what lies outside its tags, with the entities decoded.
    private static void AppendMarkup(string markup, StringBuilder text)
    {
        int start = 0;
        while (start < markup.Length)
        {
            int open = markup.IndexOf('<', start);
            int end = open < 0 ? markup.Length : open;
            if (end > start)
            {
                text.Append(WebUtility.HtmlDecode(markup[start..end]));
            }

            if (open < 0)
            {
                return;
            }

            int close = markup.IndexOf('>', open);
            start = close < 0 ? markup.Length : close + 1;
        }
    }
}
