using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.AspNetCore.Components;

namespace Iodine.Headless.Blazor.Site.Api;

/// <summary>One parameter of a part.</summary>
/// <param name="Name">The parameter's name.</param>
/// <param name="Type">The C# type, as written in source.</param>
/// <param name="Default">The default value, or <see langword="null"/> when there is none to show.</param>
/// <param name="Description">The summary, as HTML.</param>
public sealed record ApiParameter(string Name, string Type, string? Default, string Description);

/// <summary>A data attribute or CSS variable of a part.</summary>
/// <param name="Name">The attribute or variable name, for example <c>data-checked</c>.</param>
/// <param name="Description">The summary, as HTML.</param>
public sealed record ApiNamedValue(string Name, string Description);

/// <summary>The API reference of one part.</summary>
/// <param name="Part">The part's type name without generic arity, for example <c>SelectRoot</c>.</param>
/// <param name="DisplayName">The name as written in Razor, with type parameters, for example <c>SelectRoot&lt;TValue&gt;</c>.</param>
/// <param name="Summary">The part's summary, as HTML.</param>
/// <param name="Parameters">The parameters, the part's own first.</param>
/// <param name="DataAttributes">The data attributes the part renders.</param>
/// <param name="CssVariables">The CSS variables the part sets.</param>
public sealed record ApiPart(
    string Part,
    string DisplayName,
    string Summary,
    IReadOnlyList<ApiParameter> Parameters,
    IReadOnlyList<ApiNamedValue> DataAttributes,
    IReadOnlyList<ApiNamedValue> CssVariables);

/// <summary>
/// Builds a part's API tables from the library itself: its <c>[Parameter]</c> properties by reflection, their defaults
/// from a fresh instance, and every description from the library's XML documentation (embedded at build time). Nothing
/// is written by hand, so the tables follow the library.
/// </summary>
public sealed partial class ApiReference
{
    private static readonly NullabilityInfoContext s_nullability = new();

    private readonly Assembly library = typeof(SwitchRoot).Assembly;
    private readonly Dictionary<string, XElement> members;
    private readonly Dictionary<string, ApiPart?> cache = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="ApiReference"/> class.</summary>
    public ApiReference()
    {
        using var stream = typeof(ApiReference).Assembly.GetManifestResourceNames()
            .Where(n => n.Replace('\\', '/') == "api/Iodine.Headless.Blazor.xml")
            .Select(n => typeof(ApiReference).Assembly.GetManifestResourceStream(n))
            .FirstOrDefault()
            ?? throw new InvalidOperationException("The library's XML documentation is not embedded; build the library first.");
        members = XDocument.Load(stream).Descendants("member")
            .Where(m => m.Attribute("name") is not null)
            .GroupBy(m => m.Attribute("name")!.Value)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
    }

    /// <summary>Gets the API reference of a part.</summary>
    /// <param name="part">The part's type name, for example <c>SwitchRoot</c>.</param>
    /// <returns>The reference, or <see langword="null"/> when the library has no such public type.</returns>
    public ApiPart? Find(string part)
    {
        if (!cache.TryGetValue(part, out var result))
        {
            result = Build(part);
            cache[part] = result;
        }

        return result;
    }

    private ApiPart? Build(string part)
    {
        var type = library.GetExportedTypes().FirstOrDefault(t => StripArity(t.Name) == part && typeof(IComponent).IsAssignableFrom(t));
        if (type is null)
        {
            return null;
        }

        var instance = TryCreate(type);
        var parameters = new List<ApiParameter>();
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetCustomAttribute<ParameterAttribute>() is not { CaptureUnmatchedValues: false })
            {
                continue;
            }

            parameters.Add(new ApiParameter(
                property.Name,
                FormatType(property.PropertyType, s_nullability.Create(property)),
                FormatDefault(property, instance),
                Summary(MemberId("P", property.DeclaringType!, property.Name))));
        }

        // The part's own parameters first, then those of the part base (class, style, render), as Base UI orders them.
        parameters = [.. parameters.OrderBy(p => type.GetProperty(p.Name)!.DeclaringType == type ? 0 : 1)];

        return new ApiPart(
            part,
            DisplayName(type),
            Summary(MemberId("T", type, null)),
            parameters,
            Constants($"{part}DataAttributes"),
            Constants($"{part}CssVars"));
    }

    private List<ApiNamedValue> Constants(string typeName)
    {
        var type = library.GetExportedTypes().FirstOrDefault(t => t.Name == typeName);
        if (type is null)
        {
            return [];
        }

        return [.. type.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => new ApiNamedValue((string)f.GetRawConstantValue()!, Summary(MemberId("F", type, f.Name))))];
    }

    private static object? TryCreate(Type type)
    {
        try
        {
            var concrete = type.IsGenericTypeDefinition
                ? type.MakeGenericType([.. type.GetGenericArguments().Select(_ => typeof(object))])
                : type;
            return Activator.CreateInstance(concrete);
        }
        catch (Exception exception) when (exception is ArgumentException or MissingMethodException or TargetInvocationException)
        {
            return null;
        }
    }

    private static string? FormatDefault(PropertyInfo property, object? instance)
    {
        if (instance is null)
        {
            return null;
        }

        var concrete = instance.GetType().GetProperty(property.Name);
        object? value;
        try
        {
            value = concrete?.GetValue(instance);
        }
        catch (TargetInvocationException)
        {
            return null;
        }

        return value switch
        {
            bool b => b ? "true" : "false",
            string s => $"\"{s}\"",
            Enum e => $"{e.GetType().Name}.{e}",
            int or long or double or float or decimal => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture),
            _ => null,
        };
    }

    private static string StripArity(string name)
    {
        var tick = name.IndexOf('`', StringComparison.Ordinal);
        return tick < 0 ? name : name[..tick];
    }

    private static string DisplayName(Type type) =>
        type.IsGenericTypeDefinition
            ? $"{StripArity(type.Name)}<{string.Join(", ", type.GetGenericArguments().Select(a => a.Name))}>"
            : type.Name;

    private static string MemberId(string kind, Type type, string? member)
    {
        var definition = type.IsGenericType ? type.GetGenericTypeDefinition() : type;
        var name = (definition.FullName ?? definition.Name).Replace('+', '.');
        return member is null ? $"{kind}:{name}" : $"{kind}:{name}.{member}";
    }

    private static string FormatType(Type type, NullabilityInfo? nullability)
    {
        var underlying = Nullable.GetUnderlyingType(type);
        if (underlying is not null)
        {
            return FormatType(underlying, null) + "?";
        }

        var name = Keyword(type) ?? (type.IsGenericParameter ? type.Name : StripArity(type.Name));
        if (type.IsArray)
        {
            name = FormatType(type.GetElementType()!, nullability?.ElementType) + "[]";
        }
        else if (type.IsGenericType)
        {
            var arguments = type.GetGenericArguments();
            var argumentNullability = nullability?.GenericTypeArguments;
            name += "<" + string.Join(", ", arguments.Select((a, i) =>
                FormatType(a, argumentNullability is { } n && i < n.Length ? n[i] : null))) + ">";
        }

        if (!type.IsValueType && nullability?.ReadState == NullabilityState.Nullable)
        {
            name += "?";
        }

        return name;
    }

    private static string? Keyword(Type type) => type == typeof(bool) ? "bool"
        : type == typeof(string) ? "string"
        : type == typeof(int) ? "int"
        : type == typeof(double) ? "double"
        : type == typeof(object) ? "object"
        : type == typeof(long) ? "long"
        : type == typeof(float) ? "float"
        : type == typeof(decimal) ? "decimal"
        : null;

    private string Summary(string id)
    {
        if (!members.TryGetValue(id, out var member) || member.Element("summary") is not { } summary)
        {
            return "";
        }

        return ToHtml(summary).Trim();
    }

    private static string ToHtml(XElement element)
    {
        var builder = new StringBuilder();
        foreach (var node in element.Nodes())
        {
            switch (node)
            {
                case XText text:
                    builder.Append(WebUtility.HtmlEncode(Whitespace().Replace(text.Value, " ")));
                    break;
                case XElement { Name.LocalName: "c" } code:
                    builder.Append("<code>").Append(WebUtility.HtmlEncode(code.Value)).Append("</code>");
                    break;
                case XElement { Name.LocalName: "see" or "seealso" } see:
                    var label = see.Attribute("langword")?.Value
                        ?? (see.Value.Length > 0 ? see.Value : CrefLabel(see.Attribute("cref")?.Value ?? see.Attribute("href")?.Value ?? ""));
                    builder.Append("<code>").Append(WebUtility.HtmlEncode(label)).Append("</code>");
                    break;
                case XElement { Name.LocalName: "paramref" or "typeparamref" } reference:
                    builder.Append("<code>").Append(WebUtility.HtmlEncode(reference.Attribute("name")?.Value ?? "")).Append("</code>");
                    break;
                case XElement { Name.LocalName: "para" } para:
                    builder.Append("<br><br>").Append(ToHtml(para));
                    break;
                case XElement other:
                    builder.Append(ToHtml(other));
                    break;
            }
        }

        return builder.ToString();
    }

    private static string CrefLabel(string cref)
    {
        var name = cref.Length > 2 && cref[1] == ':' ? cref[2..] : cref;
        var paren = name.IndexOf('(', StringComparison.Ordinal);
        if (paren >= 0)
        {
            name = name[..paren];
        }

        var segments = name.Split('.');
        var last = segments[^1];
        // A member keeps its type for context (Side.Top); a type shows alone.
        var label = cref.StartsWith("T:", StringComparison.Ordinal) || segments.Length < 2 ? last : $"{segments[^2]}.{last}";
        return GenericArity().Replace(label, "");
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"`+\d+")]
    private static partial Regex GenericArity();
}
