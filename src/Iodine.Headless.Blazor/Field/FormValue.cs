using System.Globalization;
using Iodine.Headless.Blazor.Utilities;

namespace Iodine.Headless.Blazor;

// FFI-ALG-11, RAD-FRM-02 (internals/serializeValue.ts): the text a hidden form input submits for a value-typed part (Radio,
// and from M5 Select, Combobox and Autocomplete). Moved from Radio/RadioValues.cs by M5 track 4 (chosen by the user
// 2026-11-03, plan decision 10 (a); design point 1 settled by the orchestrator 2026-11-04). A string is submitted as is; any
// other value as its text under the invariant culture, built by an interpolated string.Create, which takes the value unboxed,
// except a bool, which is `true`/`false` as JavaScript gives it (FFI-ALG-11's note of 2026-11-11), and a date or time, which is
// ISO 8601 as JSON.stringify gives a Date (FFI-ALG-11's note of 2026-12-01). Enum names and record
// text differ from JSON.stringify, which would need reflection (radio.md's dated deviation note, ADR 16 rule 1).
// FFI-EDGE-05 holds by construction: there is no JSON, so nothing throws.
/// <summary>Provides the text a hidden form input submits for a value.</summary>
internal static class FormValue
{
    /// <summary>Gets the text a hidden form input submits for a value.</summary>
    /// <typeparam name="TValue">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <returns>
    /// The string itself, the value's invariant text for any other type, or <see langword="null"/> for a
    /// <see langword="null"/> value, which renders no <c>value</c> attribute.
    /// </returns>
    public static string? Serialize<TValue>(TValue value)
    {
        if (ValueNull.IsNull(value))
        {
            return null;
        }

        if (typeof(TValue) == typeof(string))
        {
            return (string)(object)value!;
        }

        // JavaScript's String(): a boolean is "true" or "false", where C# formats "True" or "False" (CMB-API-68; FormValue.cs
        // granted and the change settled by the orchestrator 2026-11-11).
        if (typeof(TValue) == typeof(bool) || typeof(TValue) == typeof(bool?))
        {
            return (bool)(object)value! ? "true" : "false";
        }

        // FFI-ALG-11 (audit F14): JSON.stringify writes a Date in ISO 8601, which a form model binder reads in any culture;
        // the round-trip format is ISO 8601 for each of the four (a date alone is `yyyy-MM-dd`).
        if (typeof(TValue) == typeof(DateTime) || typeof(TValue) == typeof(DateTime?))
        {
            return ((DateTime)(object)value!).ToString("O", CultureInfo.InvariantCulture);
        }

        if (typeof(TValue) == typeof(DateTimeOffset) || typeof(TValue) == typeof(DateTimeOffset?))
        {
            return ((DateTimeOffset)(object)value!).ToString("O", CultureInfo.InvariantCulture);
        }

        if (typeof(TValue) == typeof(DateOnly) || typeof(TValue) == typeof(DateOnly?))
        {
            return ((DateOnly)(object)value!).ToString("O", CultureInfo.InvariantCulture);
        }

        if (typeof(TValue) == typeof(TimeOnly) || typeof(TValue) == typeof(TimeOnly?))
        {
            return ((TimeOnly)(object)value!).ToString("O", CultureInfo.InvariantCulture);
        }

        return string.Create(CultureInfo.InvariantCulture, $"{value}");
    }
}
