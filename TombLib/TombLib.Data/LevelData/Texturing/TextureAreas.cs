#nullable enable

using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Texturing;

/// <summary>
/// Makes the texture areas that the editor applies to faces from a rectangle of a texture, as the texture panel makes them from a rectangle that the user drags.
/// </summary>
public static class TextureAreas
{
    /// <summary>
    /// Makes the texture area of a rectangle, turned and mirrored as the Rotate texture and Mirror texture commands of the editor turn and mirror the selected texture.
    /// </summary>
    /// <param name="texture">The texture.</param>
    /// <param name="pixels">The rectangle, in pixels of the texture: <see cref="Rectangle2.Start"/> is the top left corner and <see cref="Rectangle2.End"/> the bottom right.</param>
    /// <param name="quarterTurns">How many times to turn the area, each one step of Rotate texture; any number, taken modulo four.</param>
    /// <param name="mirror">Whether to mirror the area as Mirror texture does, before it is turned.</param>
    /// <param name="blendMode">The blending mode.</param>
    /// <param name="doubleSided">Whether the faces are drawn from both sides.</param>
    /// <returns>The texture area: the first corner is the bottom left of the rectangle, the next ones follow clockwise, as the texture panel orders them.</returns>
    public static TextureArea FromRectangle(Texture texture, Rectangle2 pixels, int quarterTurns, bool mirror, BlendMode blendMode, bool doubleSided)
    {
        var area = new TextureArea
        {
            Texture = texture,
            TexCoord0 = new Vector2(pixels.Start.X, pixels.End.Y),
            TexCoord1 = pixels.Start,
            TexCoord2 = new Vector2(pixels.End.X, pixels.Start.Y),
            TexCoord3 = pixels.End,
            BlendMode = blendMode,
            DoubleSided = doubleSided
        };

        if (mirror)
            area.Mirror();

        area.Rotate((quarterTurns % 4 + 4) % 4);

        return area;
    }
}
