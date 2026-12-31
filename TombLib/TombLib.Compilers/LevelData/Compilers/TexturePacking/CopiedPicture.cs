#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>Recognizes a picture of a level texture that an object or an imported geometry carries as a copy in its own texture.</summary>
internal static class CopiedPicture
{
    /// <summary>Gets how far the picture in the level texture lies from the one that a face shows.</summary>
    /// <param name="shown">What the face shows.</param>
    /// <param name="parent">The parent area whose children may show the same picture.</param>
    /// <returns>The distance to add to the corners of the face, or <see langword="null"/> when no child has the same size and the same pixels.</returns>
    public static Vector2? FindOffset(TextureArea shown, ParentTextureArea parent)
    {
        if (parent.Texture is not LevelTexture || shown.Texture is not (ImportedGeometryTexture or WadTexture))
            return null;

        ImageC image = shown.Texture.Image;
        ImageC parentImage = parent.Texture.Image;
        Rectangle2 area = shown.GetRect();

        IReadOnlyList<ChildTextureArea> children = parent.Children;

        // An index loop, because this runs for every face and every frame, and an enumerator would need memory each time.
        for (int i = 0; i < children.Count; i++)
        {
            Rectangle2 other = children[i].GetRect();

            // The corners tell most pictures apart, without a look at every pixel.
            if (other.Width == area.Width
                && other.Height == area.Height
                && HaveSameCornerPixels(image, area, parentImage, other)
                && image.GetHashOfAreaFast(area) == parentImage.GetHashOfAreaFast(other))
            {
                return other.Start - area.Start;
            }
        }

        return null;
    }

    private static bool HaveSameCornerPixels(ImageC first, Rectangle2 firstArea, ImageC second, Rectangle2 secondArea)
        => first.GetPixel((int)firstArea.X0, (int)firstArea.Y0) == second.GetPixel((int)secondArea.X0, (int)secondArea.Y0)
            && first.GetPixel((int)firstArea.X1 - 1, (int)firstArea.Y0) == second.GetPixel((int)secondArea.X1 - 1, (int)secondArea.Y0)
            && first.GetPixel((int)firstArea.X1 - 1, (int)firstArea.Y1 - 1) == second.GetPixel((int)secondArea.X1 - 1, (int)secondArea.Y1 - 1)
            && first.GetPixel((int)firstArea.X0, (int)firstArea.Y1 - 1) == second.GetPixel((int)secondArea.X0, (int)secondArea.Y1 - 1);
}
