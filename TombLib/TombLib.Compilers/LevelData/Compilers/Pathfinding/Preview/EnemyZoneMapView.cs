#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.Analysis.TextViews;

namespace TombLib.LevelData.Compilers.Pathfinding.Preview;

/// <summary>The zones of a kind of enemy in a room, drawn as a grid of the text map (<see cref="EnemyZoneMap"/>).</summary>
/// <param name="Area">The sectors that the grid shows, in the coordinates of the room.</param>
/// <param name="Cut">Why the grid shows less than was asked, or <see langword="null"/> when it shows all of it.</param>
/// <param name="Layer">The grid and its legend.</param>
/// <param name="Areas">The zones that the grid shows, in the order of their numbers.</param>
public sealed record EnemyZoneMapView(RectangleInt2 Area, string? Cut, TextLayer Layer, IReadOnlyList<EnemyZoneMapArea> Areas);

/// <summary>A zone of a kind of enemy as a grid of the text map shows it.</summary>
/// <param name="Symbol">The symbol of the zone in the grid.</param>
/// <param name="Zone">The zone number, from 1.</param>
/// <param name="Sectors">Rectangles of sectors in the coordinates of the room that together cover the sectors of the zone in the grid, and nothing else.</param>
/// <param name="SectorCount">The number of sectors of the zone in the grid.</param>
/// <param name="LowestFloor">The lowest floor of the boxes of these sectors, in world units, Y up.</param>
/// <param name="HighestFloor">The highest floor of the boxes of these sectors, in world units, Y up.</param>
/// <param name="Slope">Whether one of the boxes is a slope, which the enemies that walk do not enter.</param>
/// <param name="Water">Whether one of the boxes is under water.</param>
/// <param name="Lara">Whether it is the zone of Lara's place.</param>
public sealed record EnemyZoneMapArea(
    char Symbol,
    int Zone,
    IReadOnlyList<RectangleInt2> Sectors,
    int SectorCount,
    int LowestFloor,
    int HighestFloor,
    bool Slope,
    bool Water,
    bool Lara);
