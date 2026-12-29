using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// A sprite of a sprite sequence.
/// </summary>
/// <param name="Picture">The picture.</param>
public sealed record SpriteImage(ExtensionPicture Picture)
{
    /// <summary>
    /// Gets where the edges of the sprite are, or <see langword="null"/> for the place that the sprite editor gives a new one: it stands on its point, centered, and a pixel is five units of the world large.
    /// </summary>
    public SpriteEdges? Edges { get; init; }
}

/// <summary>
/// The edges of a sprite, in units of the world from its point.
/// </summary>
/// <param name="Left">The left edge.</param>
/// <param name="Top">The top edge, which is negative above the point.</param>
/// <param name="Right">The right edge.</param>
/// <param name="Bottom">The bottom edge.</param>
public readonly record struct SpriteEdges(int Left, int Top, int Right, int Bottom);
