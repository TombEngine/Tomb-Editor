#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>The top-down text map of a room (<see cref="RoomTextMap"/>).</summary>
/// <param name="Area">The sectors that the map shows, in the coordinates of the room.</param>
/// <param name="Cut">Why the map shows less than was asked, or <see langword="null"/> when it shows all of it.</param>
/// <param name="Layers">The grids that were asked for, in the order of <see cref="RoomMapLayer"/>.</param>
/// <param name="Portals">The portals that cover a sector of the area, in the order of their letters.</param>
/// <param name="Objects">The objects in the area that the objects grid shows, in the order of the object list of the room.</param>
public sealed record RoomMapView(RectangleInt2 Area, string? Cut, IReadOnlyList<TextLayer> Layers, IReadOnlyList<MapPortal> Portals, IReadOnlyList<MapObjectMark> Objects);

/// <summary>An object that the objects grid of a map shows.</summary>
/// <param name="Instance">The object.</param>
/// <param name="Kind">The kind of the object.</param>
/// <param name="Symbol">The symbol of the kind.</param>
/// <param name="X">The column of the sector that the object stands in.</param>
/// <param name="Z">The row of the sector that the object stands in.</param>
public sealed record MapObjectMark(PositionBasedObjectInstance Instance, MapObjectKind Kind, char Symbol, int X, int Z);
