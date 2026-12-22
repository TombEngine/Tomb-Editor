namespace TombEditor.Statistics;

/// <summary>
/// What a compile of a level made that counts against the limits of the engines.
/// </summary>
/// <param name="Boxes">The pathfinding boxes.</param>
/// <param name="Overlaps">The pathfinding overlaps.</param>
/// <param name="TextureInfos">The texture infos (distinct placements of a texture).</param>
public sealed record CompiledLevelCounts(int Boxes, int Overlaps, int TextureInfos);
