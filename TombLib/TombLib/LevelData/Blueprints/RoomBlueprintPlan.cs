#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Blueprints;

/// <summary>What a blueprint changes in a room, worked out and checked before anything changes (<see cref="RoomBlueprintPlanner"/>).</summary>
/// <param name="Area">
/// The sectors of the room after the change, in the coordinates of the blueprint (the coordinates of the room before the change; from 0, 0 for a new room).
/// </param>
/// <param name="IsNew">Whether the blueprint builds a new room.</param>
/// <param name="Resizes">Whether the room changes its size: the blueprint covers the whole room and reaches beyond it.</param>
/// <param name="DefaultFloor">The floor height, in units, of the sectors that a new room or a larger room gains.</param>
/// <param name="DefaultCeiling">The ceiling height, in units, of the sectors that a new room or a larger room gains.</param>
/// <param name="Sectors">The sectors that change, in the coordinates of the room after the change.</param>
/// <param name="Portals">The new portals, in the coordinates of the room after the change.</param>
public sealed record RoomBlueprintPlan(
    RectangleInt2 Area,
    bool IsNew,
    bool Resizes,
    int DefaultFloor,
    int DefaultCeiling,
    IReadOnlyList<BlueprintSector> Sectors,
    IReadOnlyList<BlueprintPortal> Portals)
{
    /// <summary>Gets the number of sectors of the room on x after the change.</summary>
    public int SizeX
        => Area.Width + 1;

    /// <summary>Gets the number of sectors of the room on z after the change.</summary>
    public int SizeZ
        => Area.Height + 1;

    /// <summary>Gets the move from the coordinates of the blueprint to the coordinates of the room after the change, which is not zero when the room grows west or south.</summary>
    public VectorInt2 Offset
        => -Area.Start;

    /// <summary>
    /// Counts the sectors that building the plan changes: the sectors of <see cref="Sectors"/> and the sectors of the new portals, which a portal changes
    /// even where the plan keeps their shape (a wall portal clears their extra splits, a floor or ceiling opening takes the surface of the other room).
    /// </summary>
    /// <returns>The number of sectors, each counted once.</returns>
    public int CountChangedSectors()
    {
        var sectors = new HashSet<VectorInt2>(Sectors.Select(static sector => new VectorInt2(sector.X, sector.Z)));

        foreach (BlueprintPortal portal in Portals)
        {
            for (int x = portal.Area.X0; x <= portal.Area.X1; x++)
            {
                for (int z = portal.Area.Y0; z <= portal.Area.Y1; z++)
                    sectors.Add(new VectorInt2(x, z));
            }
        }

        return sectors.Count;
    }
}

/// <summary>A sector that a blueprint changes.</summary>
/// <param name="X">The x of the sector, in the room after the change.</param>
/// <param name="Z">The z of the sector, in the room after the change.</param>
/// <param name="Type">The new type of the sector, or <see langword="null"/> to keep it.</param>
/// <param name="Floor">The new floor, or <see langword="null"/> to keep it.</param>
/// <param name="Ceiling">The new ceiling, or <see langword="null"/> to keep it.</param>
public sealed record BlueprintSector(int X, int Z, SectorType? Type, SectorSurface? Floor, SectorSurface? Ceiling);

/// <summary>A portal that a blueprint adds: a letter that no portal of the room has, on a rectangle of sectors.</summary>
/// <param name="Letter">The letter that the blueprint marks the portal with. The map gives the portal its own letter once it exists.</param>
/// <param name="Direction">The side of the room that the portal is on.</param>
/// <param name="Area">The sectors of the portal, in the room after the change.</param>
/// <param name="Line">The line of the first cell of the portal in the blueprint.</param>
/// <param name="Column">The column of the first cell of the portal in the blueprint.</param>
public sealed record BlueprintPortal(char Letter, PortalDirection Direction, RectangleInt2 Area, int Line, int Column);
