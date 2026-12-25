#nullable enable

using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>What a face asks a texture packer for.</summary>
/// <param name="Area">The texture area that the face shows.</param>
/// <param name="Destination">The group of pages that the area goes to.</param>
/// <param name="IsForTriangle">Whether the face is a triangle, so only the first three corners of the area count.</param>
public readonly record struct TextureRequest(TextureArea Area, TextureDestination Destination, bool IsForTriangle)
{
    /// <summary>
    /// Gets a value that says whether the area has to lie at the top of its page without a border above it, as the engine of The Last Revelation needs it to scroll the texture of a waterfall. Only the
    /// classic packer asks for it.
    /// </summary>
    public bool TopmostAndUnpadded { get; init; }

    /// <summary>Gets the blend mode by which the area is sorted onto the pages. Only the TombEngine packer asks for it.</summary>
    public BlendMode SortingBlendMode { get; init; }
}
