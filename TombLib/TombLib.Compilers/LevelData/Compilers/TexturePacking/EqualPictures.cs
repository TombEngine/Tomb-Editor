#nullable enable

using System.Collections.Generic;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>Finds the texture areas that hold the same pixels, so that they need one place on the pages only. This saves many pages when objects carry copies of the same pictures.</summary>
internal static class EqualPictures
{
    /// <summary>Gives the children of each area to the first one with the same picture.</summary>
    /// <param name="areas">The areas, in the order in which the first one is chosen.</param>
    /// <returns>The areas with different pictures, which hold all children.</returns>
    public static List<ParentTextureArea> Unite(IEnumerable<ParentTextureArea> areas)
    {
        // The pixels alone do not tell the shape: areas of one color with 64x16 and 32x32 pixels hold the same bytes.
        var firstOnes = new Dictionary<(Hash Pixels, VectorInt2 Size), ParentTextureArea>();
        var result = new List<ParentTextureArea>();

        foreach (ParentTextureArea area in areas)
        {
            var picture = (area.Texture.Image.GetHashOfAreaFast(area.Area), area.Size);

            if (firstOnes.TryGetValue(picture, out ParentTextureArea? first))
            {
                first.TakeChildrenOfCopy(area);
            }
            else
            {
                firstOnes.Add(picture, area);
                result.Add(area);
            }
        }

        return result;
    }
}
