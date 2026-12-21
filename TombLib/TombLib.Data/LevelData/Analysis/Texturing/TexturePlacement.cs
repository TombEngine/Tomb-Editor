#nullable enable

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>A whole rectangle of a texture laid on a face in an orientation, as <c>textures.apply</c> lays a tile or an area with its quarter turns and mirror.</summary>
/// <param name="Area">The rectangle, in pixels of the texture.</param>
/// <param name="Orientation">How the rectangle is turned and mirrored.</param>
public sealed record TexturePlacement(Rectangle2 Area, TileOrientation Orientation);
