#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Building;

/// <summary>
/// A corridor room that <see cref="CorridorPlanner"/> planned between two rooms: where the new room goes, its size, its flat floor and ceiling, and the
/// portals that join it to both rooms. Heights are world heights (Y up, 256 per click).
/// </summary>
/// <remarks>
/// Rooms that a wall portal joins overlap by two sectors: the border wall of each lies over the last open row of the other. So the corridor overlaps the
/// border of the first room and its last open row, runs over the gap, and overlaps the border and the first open row of the second room.
/// </remarks>
/// <param name="Along">The direction from the first room to the second.</param>
/// <param name="Length">The number of open sectors of the corridor along its way.</param>
/// <param name="Width">The number of open sectors of the corridor across its way.</param>
/// <param name="SectorPosition">The world sector of the corner of the corridor room with the lowest X and Z, border walls included.</param>
/// <param name="SizeX">The size of the corridor room along X, border walls included.</param>
/// <param name="SizeZ">The size of the corridor room along Z, border walls included.</param>
/// <param name="FromStrip">The sectors of the border of the first room that become the portal to the corridor, in the first room.</param>
/// <param name="ToStrip">The sectors of the border of the second room that become the portal to the corridor, in the second room.</param>
/// <param name="FarStrip">The sectors of the border of the corridor that become the portal to the second room, in the corridor room.</param>
/// <param name="Floor">The world height of the flat floor of the corridor.</param>
/// <param name="Ceiling">The world height of the flat ceiling of the corridor.</param>
/// <param name="FromFloor">The world height of the floor of the first room in front of the corridor (the highest corner).</param>
/// <param name="ToFloor">The world height of the floor of the second room in front of the corridor (the highest corner).</param>
/// <param name="FromOpening">The height of the opening between the first room and the corridor: the room between the higher floor and the lower ceiling.</param>
/// <param name="ToOpening">The height of the opening between the corridor and the second room.</param>
/// <param name="Crawl">Whether Lara has to crawl through the corridor, its height being less than her headroom.</param>
/// <param name="Notes">What Lara meets at the ends and what else the agent should know, in words; empty when nothing.</param>
public sealed record CorridorPlan(
    Direction Along,
    int Length,
    int Width,
    VectorInt2 SectorPosition,
    int SizeX,
    int SizeZ,
    RectangleInt2 FromStrip,
    RectangleInt2 ToStrip,
    RectangleInt2 FarStrip,
    int Floor,
    int Ceiling,
    int FromFloor,
    int ToFloor,
    int FromOpening,
    int ToOpening,
    bool Crawl,
    IReadOnlyList<string> Notes)
{
    /// <summary>
    /// Gives every sector of the corridor room, its border walls included, the flat floor and ceiling of the plan, relative to the height of the room. The
    /// geometry of the room is not rebuilt: the caller rebuilds it and records the undo step.
    /// </summary>
    /// <param name="corridor">The corridor room, at the position of the plan.</param>
    public void ShapeCorridor(Room corridor)
    {
        int floor = Floor - corridor.Position.Y;
        int ceiling = Ceiling - corridor.Position.Y;

        foreach (Sector sector in corridor.Sectors)
        {
            sector.Floor.XnZp = sector.Floor.XpZp = sector.Floor.XpZn = sector.Floor.XnZn = floor;
            sector.Ceiling.XnZp = sector.Ceiling.XpZp = sector.Ceiling.XpZn = sector.Ceiling.XnZn = ceiling;
        }
    }
}
