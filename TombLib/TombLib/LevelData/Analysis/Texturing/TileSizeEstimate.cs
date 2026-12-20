#nullable enable

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>The tile size of a texture and how it was found.</summary>
/// <param name="TileSize">The edge of a tile, in pixels.</param>
/// <param name="Source">Where the size comes from.</param>
/// <param name="Contrast">
/// How many times more the color changes across the lines between the tiles than inside the tiles, for the size found; 0 when no grid was looked for. A grid is taken from
/// <see cref="TileSizeDetector.MinContrast"/>.
/// </param>
public sealed record TileSizeEstimate(int TileSize, TileSizeSource Source, double Contrast);
