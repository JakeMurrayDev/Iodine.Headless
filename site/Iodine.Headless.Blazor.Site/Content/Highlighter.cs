using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Iodine.Headless.Blazor.Site.Content;

/// <summary>
/// A small syntax highlighter for the languages the pages show (Razor and HTML, C#, CSS, shell, JSON). It tokenizes with
/// one ordered regular expression per language and wraps each token in a <c>span class="tok-…"</c>; it is meant for
/// documentation snippets, not as a parser.
/// </summary>
public static partial class Highlighter
{
    private const string CSharpKeywords =
        "abstract|as|async|await|base|bool|break|case|catch|char|class|const|continue|decimal|default|delegate|do|double|else|enum|event|explicit|extern|false|finally|fixed|float|for|foreach|get|if|implicit|in|init|int|interface|internal|is|lock|long|namespace|new|null|object|operator|out|override|params|partial|private|protected|public|readonly|record|ref|required|return|sealed|set|short|static|string|struct|switch|this|throw|true|try|typeof|uint|ulong|using|var|virtual|void|volatile|when|where|while|with|yield";

    /// <summary>Highlights a snippet.</summary>
    /// <param name="code">The source text.</param>
    /// <param name="language">The fence's language, for example <c>razor</c>, <c>csharp</c>, <c>css</c>.</param>
    /// <returns>HTML: the escaped text with token spans.</returns>
    public static string Highlight(string code, string? language)
    {
        var pattern = (language ?? "").ToLowerInvariant() switch
        {
            "razor" or "html" or "cshtml" or "xml" => RazorPattern(),
            "csharp" or "cs" or "c#" => CSharpPattern(),
            "css" => CssPattern(),
            "bash" or "sh" or "shell" or "powershell" => ShellPattern(),
            "json" => JsonPattern(),
            _ => null,
        };

        if (pattern is null)
        {
            return WebUtility.HtmlEncode(code);
        }

        var builder = new StringBuilder(code.Length * 2);
        var last = 0;
        foreach (Match match in pattern.Matches(code))
        {
            builder.Append(WebUtility.HtmlEncode(code[last..match.Index]));
            var kind = TokenKind(match);
            if (kind is null)
            {
                builder.Append(WebUtility.HtmlEncode(match.Value));
            }
            else
            {
                builder.Append("<span class=\"tok-").Append(kind).Append("\">")
                    .Append(WebUtility.HtmlEncode(match.Value)).Append("</span>");
            }

            last = match.Index + match.Length;
        }

        builder.Append(WebUtility.HtmlEncode(code[last..]));
        return builder.ToString();
    }

    private static string? TokenKind(Match match)
    {
        foreach (var name in (ReadOnlySpan<string>)["comment", "string", "keyword", "tag", "attr", "type", "number", "prop", "directive"])
        {
            if (match.Groups[name].Success)
            {
                return name;
            }
        }

        return null;
    }

    [GeneratedRegex("""(?<comment>@\*[\s\S]*?\*@|<!--[\s\S]*?-->|//[^\n]*)|(?<string>"[^"\n]*"|'[^'\n]*')|(?<directive>@(?:code|using|page|rendermode|inject|bind-[\w-]+|bind|ref|attributes|onclick|on\w+|key)\b)|(?<tag></?[A-Za-z][\w.:-]*|/?>)|(?<attr>\b[A-Za-z_][\w-]*(?==))|(?<keyword>\b(?:private|public|readonly|const|new|void|bool|string|var|true|false|null|if|else|return)\b)|(?<number>\b\d+(?:\.\d+)?\b)""")]
    private static partial Regex RazorPattern();

    [GeneratedRegex("(?<comment>//[^\\n]*|/\\*[\\s\\S]*?\\*/)|(?<string>@?\"(?:[^\"\\\\\\n]|\\\\.)*\"|'(?:[^'\\\\\\n]|\\\\.)')|(?<keyword>\\b(?:" + CSharpKeywords + ")\\b)|(?<type>\\b[A-Z][A-Za-z0-9]*\\b)|(?<number>\\b\\d+(?:\\.\\d+)?\\b)")]
    private static partial Regex CSharpPattern();

    [GeneratedRegex("""(?<comment>/\*[\s\S]*?\*/)|(?<string>"[^"\n]*"|'[^'\n]*')|(?<prop>(?<=[{;\s])-{0,2}[a-z][\w-]*(?=\s*:[^:]))|(?<tag>[.#&][A-Za-z_-][\w-]*|\[[^\]\n]+\])|(?<keyword>@[a-z-]+)|(?<number>-?\b\d+(?:\.\d+)?(?:%|[a-z]+)?\b)""")]
    private static partial Regex CssPattern();

    [GeneratedRegex("""(?<comment>#[^\n]*)|(?<string>"[^"\n]*"|'[^'\n]*')|(?<keyword>^\s*(?:dotnet|npm|npx|node|git|cd)\b)|(?<attr>\s--?[\w-]+)""", RegexOptions.Multiline)]
    private static partial Regex ShellPattern();

    [GeneratedRegex("""(?<prop>"[^"\n]*"(?=\s*:))|(?<string>"[^"\n]*")|(?<keyword>\b(?:true|false|null)\b)|(?<number>-?\b\d+(?:\.\d+)?\b)""")]
    private static partial Regex JsonPattern();
}
