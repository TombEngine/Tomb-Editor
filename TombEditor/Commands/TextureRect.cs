#nullable enable

using System.ComponentModel;
using TombLib;

namespace TombEditor.Commands;

/// <summary>A rectangle of a texture, in pixels: the box around the texture coordinates of a face or of a frame of an animated texture set.</summary>
/// <param name="X0">The left edge.</param>
/// <param name="Y0">The top edge.</param>
/// <param name="X1">The right edge.</param>
/// <param name="Y1">The bottom edge.</param>
public sealed record TextureRect(
    [property: Description("The left edge, in pixels of the texture.")] float X0,
    [property: Description("The top edge, in pixels of the texture.")] float Y0,
    [property: Description("The right edge, in pixels of the texture.")] float X1,
    [property: Description("The bottom edge, in pixels of the texture.")] float Y1)
{
    /// <summary>Makes the rectangle of a rectangle of the editor.</summary>
    /// <param name="rectangle">The rectangle, in pixels.</param>
    /// <returns>The rectangle.</returns>
    internal static TextureRect From(Rectangle2 rectangle)
        => new(rectangle.Start.X, rectangle.Start.Y, rectangle.End.X, rectangle.End.Y);
}
