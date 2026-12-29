using System;
using System.Globalization;

namespace TombLib.Extensions;

/// <summary>
/// Names a slot of a wad.
/// </summary>
/// <param name="Kind">The kind of the object that the slot is for.</param>
/// <param name="Number">The number of the slot among those of the kind.</param>
public readonly record struct WadSlot(WadObjectKind Kind, uint Number)
{
    /// <summary>
    /// Reads a slot from its text, as <see cref="ToString"/> writes it.
    /// </summary>
    /// <param name="text">The text. The case does not count.</param>
    /// <param name="slot">The slot.</param>
    /// <returns><see langword="false"/> when the text is no slot.</returns>
    public static bool TryParse(string? text, out WadSlot slot)
    {
        slot = default;

        if (text?.Split(':') is not [string kindName, string digits] || !uint.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out uint number))
            return false;

        foreach (WadObjectKind kind in Enum.GetValues<WadObjectKind>())
        {
            if (!string.Equals(kindName, kind.ToString(), StringComparison.OrdinalIgnoreCase))
                continue;

            slot = new WadSlot(kind, number);

            return true;
        }

        return false;
    }

    /// <summary>Writes the slot as a text for files and options, which later versions can read: <c>moveable:0</c>, <c>static:5</c> or <c>spriteSequence:3</c>.</summary>
    /// <returns>The text.</returns>
    public override string ToString()
    {
        string kind = Kind.ToString();

        return string.Create(CultureInfo.InvariantCulture, $"{char.ToLowerInvariant(kind[0])}{kind.AsSpan(1)}:{Number}");
    }
}

/// <summary>
/// The kinds of objects in a wad. A later version can add some.
/// </summary>
public enum WadObjectKind
{
    /// <summary>An object with bones and animations.</summary>
    Moveable,

    /// <summary>A static mesh.</summary>
    Static,

    /// <summary>A sequence of sprites.</summary>
    SpriteSequence
}
