#nullable enable

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>
/// Keeps the tile analyses of texture pages, so a page is analyzed once until its picture changes: an entry belongs to a texture object and holds the picture it was made from, and
/// a texture that was reloaded (a new picture) is analyzed again. An entry goes with its texture when the texture is no longer used.
/// </summary>
/// <remarks>
/// A picture that is changed in place, pixel by pixel, keeps its entry; the editor replaces the picture of a texture when it reloads it.
/// </remarks>
public sealed class TileAnalysisCache
{
    // The most tile sizes kept for one texture; asking for more starts the list again.
    private const int MaxSizesPerTexture = 4;

    private readonly ConditionalWeakTable<Texture, Entry> _entries = new();

    /// <summary>
    /// Gets the tile size of a texture as <see cref="TileSizeDetector"/> estimates it.
    /// </summary>
    /// <param name="texture">The texture, with its picture loaded.</param>
    /// <returns>The estimate.</returns>
    public TileSizeEstimate EstimateTileSize(Texture texture)
    {
        Entry entry = GetEntry(texture);

        lock (entry)
            return entry.Estimate ??= TileSizeDetector.Estimate(entry.Image);
    }

    /// <summary>
    /// Gets the analysis of the tiles of a texture.
    /// </summary>
    /// <param name="texture">The texture, with its picture loaded.</param>
    /// <param name="tileSize">The edge of a tile, in pixels.</param>
    /// <returns>The analysis.</returns>
    /// <exception cref="System.ArgumentOutOfRangeException">The tile size is outside the range of <see cref="TombLib.LevelData.Texturing.TextureTileGrid"/>.</exception>
    public TextureTileAnalysis Get(Texture texture, int tileSize)
    {
        Entry entry = GetEntry(texture);

        lock (entry)
        {
            if (entry.Analyses.TryGetValue(tileSize, out TextureTileAnalysis? analysis))
                return analysis;

            if (entry.Analyses.Count >= MaxSizesPerTexture)
                entry.Analyses.Clear();

            analysis = new TextureTileAnalysis(entry.Image, tileSize);
            entry.Analyses.Add(tileSize, analysis);

            return analysis;
        }
    }

    private Entry GetEntry(Texture texture)
    {
        lock (_entries)
        {
            if (_entries.TryGetValue(texture, out Entry? entry) && entry.Image == texture.Image)
                return entry;

            entry = new Entry(texture.Image);
            _entries.AddOrUpdate(texture, entry);

            return entry;
        }
    }

    private sealed class Entry(ImageC image)
    {
        public ImageC Image { get; } = image;

        public TileSizeEstimate? Estimate { get; set; }

        public Dictionary<int, TextureTileAnalysis> Analyses { get; } = [];
    }
}
