#nullable enable

using System.Collections.Generic;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// Places pictures on one atlas that grows until they all fit: when a picture does not fit, the atlas grows by a step on both axes and every picture
/// is placed again, in the same order.
/// </summary>
internal static class GrowingAtlas
{
    /// <summary>Places the pictures on the smallest atlas of the growth steps that holds them all.</summary>
    /// <param name="sizes">The sizes of the pictures with their padding, in pixels, in the order they are placed.</param>
    /// <param name="startSize">The size of the atlas before it grows, in pixels.</param>
    /// <param name="step">The growth on both axes when a picture does not fit, in pixels.</param>
    /// <returns>The size of the atlas and the top left corner of each picture on it, in the order of <paramref name="sizes"/>.</returns>
    public static (VectorInt2 Size, VectorInt2[] Positions) Pack(IReadOnlyList<VectorInt2> sizes, VectorInt2 startSize, int step)
    {
        var positions = new VectorInt2[sizes.Count];
        VectorInt2 atlasSize = startSize;

        while (!TryPack(sizes, atlasSize, positions))
            atlasSize = new VectorInt2(atlasSize.X + step, atlasSize.Y + step);

        return (atlasSize, positions);
    }

    private static bool TryPack(IReadOnlyList<VectorInt2> sizes, VectorInt2 atlasSize, VectorInt2[] positions)
    {
        RectPacker packer = new RectPackerTree(atlasSize);

        for (int i = 0; i < sizes.Count; i++)
        {
            VectorInt2? position = packer.TryAdd(sizes[i]);

            if (!position.HasValue)
                return false;

            positions[i] = position.Value;
        }

        return true;
    }
}
