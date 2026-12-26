#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Building;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks that the floors and the ceilings are at whole clicks in the engines whose collision holds heights in clicks (<see cref="SectorRules.HeightGrain"/>). Other heights are drawn as
/// they are but collide at a whole click, so Lara sinks into the floor or floats over it.
/// </summary>
/// <remarks>
/// Such a height can be meant, for deep snow that the feet of Lara sink into for example, so the finding is a warning, one for each room. An opening of a portal has no collision and passes,
/// and so do the extra splits of the walls, which are only drawn.
/// </remarks>
public sealed class WholeClicksCheck : ILevelCheck
{
    private const int MaxListed = 16;

    private static readonly SectorEdge[] s_corners = [SectorEdge.XnZp, SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn];

    /// <summary>The id of the check.</summary>
    public const string CheckId = "wholeClicks";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Whole clicks: floors, ceilings and rooms at heights that are not a multiple of 256 units, in levels of every engine except Tomb Engine. The room is drawn at that height, but the "
            + "collision of these engines knows whole clicks only, so Lara sinks into the floor or floats over it.";

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        int grain = level.Settings.Engine.Sectors.HeightGrain;

        if (grain == 1)
            return [];

        return level.Rooms.Where(static room => room is not null && !room.Properties.Hidden).Select(room => Check(room, grain)).OfType<LevelFinding>();
    }

    private static LevelFinding? Check(Room room, int grain)
    {
        var sectors = new List<VectorInt2>();

        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                if (!IsWhole(room, x, z, floor: true, grain) || !IsWhole(room, x, z, floor: false, grain))
                    sectors.Add(new VectorInt2(x, z));
            }
        }

        bool roomIsWhole = room.Position.Y % grain == 0;

        if (sectors.Count == 0 && roomIsWhole)
            return null;

        string message = string.Empty;

        if (!roomIsWhole)
            message = $"The room stands at y {room.Position.Y}, which is not a whole number of clicks ({grain} units). ";

        if (sectors.Count > 0)
        {
            string listed = string.Join(", ", sectors.Take(MaxListed).Select(static sector => $"({sector.X}, {sector.Y})"));
            string more = sectors.Count > MaxListed ? $" and {sectors.Count - MaxListed} more" : string.Empty;

            message += $"The floor or the ceiling of {sectors.Count} {(sectors.Count == 1 ? "sector" : "sectors")} is not at a whole number of clicks ({grain} units): {listed}{more}. ";
        }

        return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, sectors.Count == 1 ? sectors[0] : null,
            message + "It is drawn there, but the engine of the level collides at whole clicks, so Lara sinks in or floats.",
            "Move the heights to whole clicks (geometry.realign, rooms.move), unless the offset is meant for looks, such as deep snow.");
    }

    private static bool IsWhole(Room room, int x, int z, bool floor, int grain)
    {
        var position = new VectorInt2(x, z);

        if (room.Sectors[x, z].IsFullWall || (floor ? room.GetFloorRoomConnectionInfo(position) : room.GetCeilingRoomConnectionInfo(position)).AnyType == Room.RoomConnectionType.FullPortal)
            return true;

        SectorSurface surface = floor ? room.Sectors[x, z].Floor : room.Sectors[x, z].Ceiling;

        if (SurfaceTriangles.Of(room, x, z, floor) is not { } triangles)
            return true;

        // The solid half of a diagonal wall has no surface, whatever heights its corners hold.
        return IsWholeTriangle(triangles.First) && IsWholeTriangle(triangles.Second);

        bool IsWholeTriangle(SurfaceTriangle triangle)
            => triangle.Kind == TriangleKind.Wall
                || s_corners.Where(corner => corner != SurfaceTriangles.Opposite(triangle.Corner)).All(corner => surface.GetHeight(corner, surface.HalfOf(triangle.Face)) % grain == 0);
    }
}
