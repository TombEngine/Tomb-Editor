#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Analysis.Statistics;

/// <summary>What <see cref="LevelProportions"/> measured of a level.</summary>
/// <param name="Rooms">The rooms that the numbers come from: those with at least <see cref="LevelProportions.SmallestRoom"/> sectors of floor.</param>
/// <param name="FlipRooms">The flip rooms, which are left out.</param>
/// <param name="FloorSectors">The sectors of floor.</param>
/// <param name="Numbers">The numbers, one for each <see cref="LevelMeasure"/>, in its order.</param>
public sealed record LevelNumbers(int Rooms, int FlipRooms, int FloorSectors, IReadOnlyList<LevelNumber> Numbers);
