#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>
/// Builds what a blueprint plan says (<see cref="RoomBlueprintPlanner"/>): a new room, or the new shape and size of a room, and the new portals. It changes the
/// level model only; the caller records the undo step, rebuilds the geometry of the rooms it names and tells the views.
/// </summary>
public static class RoomBlueprintBuilder
{
    /// <summary>Makes a new room from a plan. The room is not in the level yet: the caller gives it a slot and a position.</summary>
    /// <param name="level">The level that the room will belong to.</param>
    /// <param name="plan">The plan of a new room.</param>
    /// <param name="name">The name of the room.</param>
    /// <returns>The room.</returns>
    public static Room Create(Level level, RoomBlueprintPlan plan, string name)
    {
        var room = new Room(level, plan.SizeX, plan.SizeZ, level.Settings.DefaultAmbientLight, name, plan.DefaultCeiling);

        Apply(room, plan);
        return room;
    }

    /// <summary>Reshapes a room as a plan says, growing it first when the plan does.</summary>
    /// <param name="level">The level of the room.</param>
    /// <param name="room">The room that the plan was made for.</param>
    /// <param name="plan">The plan.</param>
    /// <returns>The rooms whose geometry must be rebuilt: the room and the rooms that its portals lead to.</returns>
    public static IReadOnlyCollection<Room> Reshape(Level level, Room room, RoomBlueprintPlan plan)
    {
        var changed = new HashSet<Room> { room };

        if (plan.Resizes)
        {
            var neighbors = new HashSet<Room>(room.Portals.Select(static portal => portal.AdjoiningRoom));

            room.Resize(level, plan.Area, plan.DefaultFloor, plan.DefaultCeiling, useFloor: false);
            Room.FixupNeighborPortals(level, [room], [room], ref neighbors);
            changed.UnionWith(neighbors);
        }

        Apply(room, plan);
        changed.UnionWith(room.Portals.Select(static portal => portal.AdjoiningRoom));

        return changed;
    }

    /// <summary>
    /// Adds a new portal of a plan, with the portal back from the other room (and the copies in the flip rooms). A portal in a wall loses the extra splits of
    /// its sectors, as the portals of the editor do; a portal in the floor or the ceiling gives its sectors the heights of the other room there, so it opens.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="room">The room, after <see cref="Create"/> or <see cref="Reshape"/>.</param>
    /// <param name="portal">The portal of the plan.</param>
    /// <param name="destination">The room that the portal leads to.</param>
    /// <returns>The portals added to the rooms.</returns>
    public static IReadOnlyList<PortalInstance> AddPortal(Level level, Room room, BlueprintPortal portal, Room destination)
    {
        List<PortalInstance> added = [.. room.AddObject(level, new PortalInstance(portal.Area, portal.Direction, destination)).Cast<PortalInstance>()];
        int lift = destination.Position.Y - room.Position.Y;

        for (int x = portal.Area.X0; x <= portal.Area.X1; x++)
        {
            for (int z = portal.Area.Y0; z <= portal.Area.Y1; z++)
            {
                Sector sector = room.Sectors[x, z];
                Sector? other = destination.GetSectorTry(new VectorInt2(x, z) + room.SectorPos - destination.SectorPos);

                switch (portal.Direction)
                {
                    case PortalDirection.Floor:
                        if (other is not null)
                            sector.Floor = Moved(other.Ceiling, lift);

                        break;

                    case PortalDirection.Ceiling:
                        if (other is not null)
                            sector.Ceiling = Moved(other.Floor, lift);

                        break;

                    default:
                        sector.ExtraFloorSplits.Clear();
                        sector.ExtraCeilingSplits.Clear();
                        break;
                }
            }
        }

        return added;
    }

    private static void Apply(Room room, RoomBlueprintPlan plan)
    {
        foreach (BlueprintSector change in plan.Sectors)
        {
            Sector sector = room.Sectors[change.X, change.Z];

            if (change.Type is { } type)
                sector.Type = type;

            if (change.Floor is { } floor)
                sector.Floor = floor;

            if (change.Ceiling is { } ceiling)
                sector.Ceiling = ceiling;
        }
    }

    // The surface of the other room, in the heights of this room.
    private static SectorSurface Moved(SectorSurface surface, int lift)
    {
        return new SectorSurface
        {
            XnZp = surface.XnZp + lift,
            XpZp = surface.XpZp + lift,
            XpZn = surface.XpZn + lift,
            XnZn = surface.XnZn + lift,
            SplitDirectionToggled = surface.SplitDirectionToggled
        };
    }
}
