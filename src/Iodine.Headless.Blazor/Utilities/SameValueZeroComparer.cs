using System.Runtime.CompilerServices;
using Iodine.Headless.Blazor.Store;

namespace Iodine.Headless.Blazor.Utilities;

// ADR 16 (the Tabs root's lookups, 2026-12-03): Base UI's Tabs root keeps its mounted panels in a Map, whose keys compare by
// SameValueZero (TAB-STA-21); the port's registry was a List scanned on every lookup, and every tab looked its panel up at
// each notification, O(n²) per change. The keys now hash by this comparer, whose hash agrees with Equality.SameValueZero:
// the type's own hash, which already equates 0 with -0 and every NaN with every other for the floating-point types; the
// ordinal hash for a string; the reference's identity for any other reference type. As Equality reads them, the BCL
// primitives and their nullables are read through Unsafe.As, so no lookup boxes them on the WebAssembly interpreter; any
// other value type goes through EqualityComparer<T>.Default, as its comparison does. A Dictionary's key cannot be a type
// that may be null, so a key wraps the value (SameValueZeroKey<T>); the owner keeps a null value's entry beside it.
/// <summary>Compares keys by JavaScript's SameValueZero, the key comparison of a <c>Map</c>.</summary>
/// <typeparam name="T">The type of the values, which decides how they are compared.</typeparam>
internal sealed class SameValueZeroComparer<T> : IEqualityComparer<SameValueZeroKey<T>>
{
    /// <summary>The comparer.</summary>
    public static readonly SameValueZeroComparer<T> Instance = new();

    /// <inheritdoc />
    public bool Equals(SameValueZeroKey<T> x, SameValueZeroKey<T> y) => Equality.SameValueZero(x.Value, y.Value);

    /// <inheritdoc />
    public int GetHashCode(SameValueZeroKey<T> obj) => Hash(obj.Value);

    private static int Hash(T value)
    {
        if (!typeof(T).IsValueType)
        {
            if (value is null)
            {
                return 0;
            }

            return typeof(T) == typeof(string) ? value.GetHashCode() : RuntimeHelpers.GetHashCode(value);
        }

        if (typeof(T) == typeof(int))
        {
            return Unsafe.As<T, int>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(int?))
        {
            return Unsafe.As<T, int?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(long))
        {
            return Unsafe.As<T, long>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(long?))
        {
            return Unsafe.As<T, long?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(bool))
        {
            return Unsafe.As<T, bool>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(bool?))
        {
            return Unsafe.As<T, bool?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(char))
        {
            return Unsafe.As<T, char>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(char?))
        {
            return Unsafe.As<T, char?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(decimal))
        {
            return Unsafe.As<T, decimal>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(decimal?))
        {
            return Unsafe.As<T, decimal?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(byte))
        {
            return Unsafe.As<T, byte>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(byte?))
        {
            return Unsafe.As<T, byte?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(sbyte))
        {
            return Unsafe.As<T, sbyte>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(sbyte?))
        {
            return Unsafe.As<T, sbyte?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(short))
        {
            return Unsafe.As<T, short>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(short?))
        {
            return Unsafe.As<T, short?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(ushort))
        {
            return Unsafe.As<T, ushort>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(ushort?))
        {
            return Unsafe.As<T, ushort?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(uint))
        {
            return Unsafe.As<T, uint>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(uint?))
        {
            return Unsafe.As<T, uint?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(ulong))
        {
            return Unsafe.As<T, ulong>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(ulong?))
        {
            return Unsafe.As<T, ulong?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(nint))
        {
            return Unsafe.As<T, nint>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(nint?))
        {
            return Unsafe.As<T, nint?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(nuint))
        {
            return Unsafe.As<T, nuint>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(nuint?))
        {
            return Unsafe.As<T, nuint?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(double))
        {
            return Unsafe.As<T, double>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(double?))
        {
            return Unsafe.As<T, double?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(float))
        {
            return Unsafe.As<T, float>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(float?))
        {
            return Unsafe.As<T, float?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(Half))
        {
            return Unsafe.As<T, Half>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(Half?))
        {
            return Unsafe.As<T, Half?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(Guid))
        {
            return Unsafe.As<T, Guid>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(Guid?))
        {
            return Unsafe.As<T, Guid?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(DateTime))
        {
            return Unsafe.As<T, DateTime>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(DateTime?))
        {
            return Unsafe.As<T, DateTime?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(DateTimeOffset))
        {
            return Unsafe.As<T, DateTimeOffset>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(DateTimeOffset?))
        {
            return Unsafe.As<T, DateTimeOffset?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(TimeSpan))
        {
            return Unsafe.As<T, TimeSpan>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(TimeSpan?))
        {
            return Unsafe.As<T, TimeSpan?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(DateOnly))
        {
            return Unsafe.As<T, DateOnly>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(DateOnly?))
        {
            return Unsafe.As<T, DateOnly?>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(TimeOnly))
        {
            return Unsafe.As<T, TimeOnly>(ref value).GetHashCode();
        }

        if (typeof(T) == typeof(TimeOnly?))
        {
            return Unsafe.As<T, TimeOnly?>(ref value).GetHashCode();
        }

        return EqualityComparer<T>.Default.GetHashCode(value!);
    }
}

/// <summary>A value as the key of a dictionary that compares by <see cref="SameValueZeroComparer{T}"/>.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <param name="Value">The value, never <see langword="null"/>.</param>
internal readonly record struct SameValueZeroKey<T>(T Value);
