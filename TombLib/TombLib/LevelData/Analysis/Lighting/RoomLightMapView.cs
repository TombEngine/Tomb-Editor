#nullable enable

using TombLib.LevelData.Analysis.TextViews;

namespace TombLib.LevelData.Analysis.Lighting;

/// <summary>The estimated light of a room drawn as text (<see cref="RoomLightMap"/>).</summary>
/// <param name="Area">The sectors that the grids show, in the coordinates of the room.</param>
/// <param name="Cut">Why the grids show less than was asked, or <see langword="null"/> when they show all of it.</param>
/// <param name="Light">The grid of the brightness of the floors.</param>
/// <param name="Depth">The grid of the depth of the sectors.</param>
public sealed record RoomLightMapView(RectangleInt2 Area, string? Cut, TextLayer Light, TextLayer Depth);
