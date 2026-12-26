#nullable enable

using System;
using System.Globalization;
using TombLib.LevelData.Analysis.TextViews;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Blueprints;

/// <summary>
/// A height cell of a floor or ceiling grid read back: <c>h</c> for a flat surface, <c>a&gt;b</c>, <c>a&lt;b</c>, <c>a^b</c> or <c>avb</c> for a plane that
/// rises from <c>a</c> to <c>b</c> toward east, west, north or south, and <c>a~b</c> for an uneven surface, with the heights in clicks (<see cref="ClickText"/>).
/// </summary>
/// <param name="Shape">The shape: <see cref="FlatShape"/> for a flat surface, otherwise the sign of the cell.</param>
/// <param name="From">The height of a flat surface, or the height that a plane rises from, in world units.</param>
/// <param name="To">The height that a plane rises to, in world units; the same as <paramref name="From"/> for a flat surface.</param>
internal readonly record struct BlueprintHeight(char Shape, int From, int To)
{
    /// <summary>The shape of a flat surface.</summary>
    public const char FlatShape = '=';

    /// <summary>The sign of an uneven surface, which a blueprint can keep but not build.</summary>
    public const char UnevenShape = '~';

    /// <summary>The highest height in clicks, up or down, that a cell can give.</summary>
    public const int MaxClicks = 1024;

    private const string Signs = "><^v~";

    /// <summary>Gets whether the surface is flat.</summary>
    public bool IsFlat
        => Shape == FlatShape;

    /// <summary>Reads a height cell.</summary>
    /// <param name="text">The cell.</param>
    /// <param name="height">The height, when the cell is one.</param>
    /// <returns><see langword="true"/> when the cell is a height cell with heights from <c>-1024</c> to <c>1024</c> clicks.</returns>
    public static bool TryParse(string text, out BlueprintHeight height)
    {
        height = default;

        // The sign of a plane follows the first number, which can start with a minus.
        int sign = text.IndexOfAny(Signs.ToCharArray(), 1);

        if (sign < 0)
        {
            if (!TryClicks(text, out int flat))
                return false;

            height = new BlueprintHeight(FlatShape, flat, flat);
            return true;
        }

        if (!TryClicks(text[..sign], out int from) || !TryClicks(text[(sign + 1)..], out int to))
            return false;

        height = new BlueprintHeight(text[sign], from, to);
        return true;
    }

    /// <summary>Makes the surface of a flat or planar cell.</summary>
    /// <returns>The surface, with no diagonal split, or <see langword="null"/> for an uneven cell.</returns>
    public SectorSurface? ToSurface()
    {
        // A plane rises from the edge of From to the edge of To: toward +x for >, -x for <, +z for ^ and -z for v.
        return Shape switch
        {
            FlatShape => Flat(From),
            '>' => new SectorSurface { XnZn = From, XnZp = From, XpZn = To, XpZp = To },
            '<' => new SectorSurface { XpZn = From, XpZp = From, XnZn = To, XnZp = To },
            '^' => new SectorSurface { XnZn = From, XpZn = From, XnZp = To, XpZp = To },
            'v' => new SectorSurface { XnZp = From, XpZp = From, XnZn = To, XpZn = To },
            _ => null
        };
    }

    /// <summary>Makes a flat surface.</summary>
    /// <param name="height">The height in world units.</param>
    /// <param name="split">The diagonal split of the surface.</param>
    /// <returns>The surface.</returns>
    public static SectorSurface Flat(int height, DiagonalSplit split = DiagonalSplit.None)
        => new() { XnZp = height, XpZp = height, XpZn = height, XnZn = height, DiagonalSplit = split };

    private static bool TryClicks(string text, out int units)
    {
        units = 0;

        if (text.Length == 0 || !decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal clicks))
            return false;

        if (Math.Abs(clicks) > MaxClicks)
            return false;

        units = (int)Math.Round(clicks * Level.FullClickHeight, MidpointRounding.AwayFromZero);
        return true;
    }
}
