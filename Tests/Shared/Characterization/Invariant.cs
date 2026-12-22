using System;
using System.Globalization;
using System.Numerics;

namespace TestSupport;

/// <summary>
/// The one formatter of the text that goldens are made of: the invariant culture for every number (some cultures write the minus
/// sign as U+2212 or use another decimal separator), a fixed number of decimals for floats, and no negative zero.
/// </summary>
public static class Invariant
{
    /// <summary>Formats a whole number.</summary>
    public static string I(long value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Formats a float with <paramref name="decimals"/> decimals (four by default) and no negative zero.</summary>
    public static string F(float value, int decimals = 4)
    {
        string text = value.ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

        return IsNegativeZero(text) ? text[1..] : text;
    }

    /// <summary>Formats a vector as (x,y).</summary>
    public static string V(Vector2 value, int decimals = 4) => "(" + F(value.X, decimals) + "," + F(value.Y, decimals) + ")";

    /// <summary>Formats a vector as (x,y,z).</summary>
    public static string V(Vector3 value, int decimals = 4) => "(" + F(value.X, decimals) + "," + F(value.Y, decimals) + "," + F(value.Z, decimals) + ")";

    /// <summary>
    /// Runs <paramref name="describe"/> with the invariant current culture, for text that code under test formats itself (for
    /// example a warning that concatenates a <see cref="Vector2"/>, whose list separator follows the current culture).
    /// </summary>
    public static T InInvariantCulture<T>(Func<T> describe)
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        try
        {
            return describe();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static bool IsNegativeZero(string text)
    {
        if (text.Length < 2 || text[0] != '-')
            return false;

        foreach (char c in text.AsSpan(1))
        {
            if (c != '0' && c != '.')
                return false;
        }

        return true;
    }
}
