#nullable enable

using System.Numerics;

namespace TombEditor.Lighting;

/// <summary>
/// Turns the colors of the level into the ones that the editor shows, and back. A level stores the color of a light, of an object and of the ambient light of a room in a range up to 2, where 1 leaves
/// the brightness of a texture as it is, and a swatch or the color picker shows half of it. Neither way clamps.
/// </summary>
public static class LevelColorExtensions
{
    private const float ShownPart = 0.5f;

    /// <summary>Gets the color that a swatch or the color picker shows for a color of the level.</summary>
    /// <param name="stored">The color as the level stores it.</param>
    /// <returns>The color, in which 1 is the full brightness.</returns>
    public static Vector3 ToShownColor(this Vector3 stored)
        => stored * ShownPart;

    /// <summary>Gets the color that the level stores for a color that was picked.</summary>
    /// <param name="shown">The color as the picker shows it, in which 1 is the full brightness.</param>
    /// <returns>The color, in which 2 is the full brightness.</returns>
    public static Vector3 ToStoredColor(this Vector3 shown)
        => shown / ShownPart;
}
