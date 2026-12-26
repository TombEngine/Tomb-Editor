namespace TombEditor.Texturing;

/// <summary>
/// The size of the tile that a click selects in the texture map, in pixels of the texture: the key that changes it doubles it, and a size above the largest starts over at the smallest.
/// </summary>
public static class TileSelectionSize
{
    /// <summary>The smallest size, in pixels.</summary>
    public const float Smallest = 32.0f;

    /// <summary>The largest size, in pixels.</summary>
    public const float Largest = 256.0f;

    /// <summary>Gets the size that a requested size becomes: the request, or the smallest size when it is above the largest.</summary>
    /// <param name="size">The requested size, in pixels.</param>
    /// <returns>The size, in pixels.</returns>
    public static float Wrap(float size)
        => size > Largest ? Smallest : size;

    /// <summary>Gets the size that follows a size when the key changes it: twice the size, or the smallest size after the largest.</summary>
    /// <param name="size">The size, in pixels.</param>
    /// <returns>The next size, in pixels.</returns>
    public static float Next(float size)
        => Wrap(size * 2.0f);
}
