#nullable enable

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>A tile that joins a first tile seamlessly when it is laid next to it in an orientation.</summary>
/// <param name="Tile">The index of the tile that is laid next to the first one.</param>
/// <param name="Side">Where it lies: to the right of the first tile or below it. The first tile is laid as it is in the texture.</param>
/// <param name="Orientation">How it is laid.</param>
/// <param name="Join">How well the edges join.</param>
public sealed record TileJoin(int Tile, TileNeighbor Side, TileOrientation Orientation, EdgeJoin Join);
