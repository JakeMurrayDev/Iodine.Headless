using System.Text;

namespace Iodine.Headless.Blazor.Site.Client;

/// <summary>
/// Finds the demos of this assembly. A demo is a component named <c>Demo</c> in the namespace
/// <c>Iodine.Headless.Blazor.Site.Client.Demos.&lt;Family&gt;.&lt;Name&gt;.&lt;Flavour&gt;</c>; its key is
/// <c>family/name/flavour</c> in kebab case, for example <c>switch/hero/css</c> or <c>checkbox-group/parent/tailwind</c>.
/// </summary>
public static class DemoRegistry
{
    private const string Prefix = "Iodine.Headless.Blazor.Site.Client.Demos.";

    private static readonly Lazy<IReadOnlyDictionary<string, Type>> s_demos = new(Scan);

    /// <summary>Gets every demo, by key.</summary>
    public static IReadOnlyDictionary<string, Type> Demos => s_demos.Value;

    /// <summary>Converts a folder name to its kebab-case key segment: <c>CheckboxGroup</c> becomes <c>checkbox-group</c>.</summary>
    /// <param name="name">The folder (namespace segment) name.</param>
    /// <returns>The kebab-case segment.</returns>
    public static string ToKebab(string name)
    {
        var builder = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c) && i > 0)
            {
                builder.Append('-');
            }

            builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }

    private static Dictionary<string, Type> Scan()
    {
        var demos = new Dictionary<string, Type>(StringComparer.Ordinal);
        foreach (var type in typeof(DemoRegistry).Assembly.GetTypes())
        {
            if (type.Name != "Demo" || type.Namespace is null || !type.Namespace.StartsWith(Prefix, StringComparison.Ordinal))
            {
                continue;
            }

            var segments = type.Namespace[Prefix.Length..].Split('.');
            demos[string.Join('/', segments.Select(ToKebab))] = type;
        }

        return demos;
    }
}
