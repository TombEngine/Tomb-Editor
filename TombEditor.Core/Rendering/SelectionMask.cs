using System;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Rendering;

/// <summary>
/// The selected sectors of a selection of any shape as the room shader reads them: one bit per sector of the bounds of the selection, row by row (Z, then X, both from the lowest),
/// 32 sectors to a word, the lowest bit first.
/// </summary>
internal static class SelectionMask
{
    /// <summary>The sectors in one word of the mask.</summary>
    public const int SectorsPerWord = 32;

    /// <summary>
    /// Packs the sectors of a region.
    /// </summary>
    /// <param name="region">The region.</param>
    /// <returns>The words of the mask; at least one, so the buffer that holds them is never empty.</returns>
    public static uint[] Pack(SectorRegion region)
    {
        RectangleInt2 bounds = region.Bounds;

        if (region.IsEmpty)
            return [0u];

        int width = bounds.X1 - bounds.X0 + 1;
        int size = width * (bounds.Y1 - bounds.Y0 + 1);
        uint[] words = new uint[Math.Max(1, (size + SectorsPerWord - 1) / SectorsPerWord)];

        foreach (VectorInt2 sector in region.SectorsWidened())
        {
            int index = (sector.Y - bounds.Y0) * width + (sector.X - bounds.X0);
            words[index / SectorsPerWord] |= 1u << (index % SectorsPerWord);
        }

        return words;
    }
}
