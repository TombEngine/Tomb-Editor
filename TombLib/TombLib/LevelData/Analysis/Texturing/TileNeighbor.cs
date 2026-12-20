#nullable enable

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>Where a second tile lies next to a first one when their edges are compared.</summary>
public enum TileNeighbor
{
    /// <summary>The second tile is to the right of the first: the right edge of the first meets the left edge of the second.</summary>
    Right,

    /// <summary>The second tile is below the first: the bottom edge of the first meets the top edge of the second.</summary>
    Below
}
