using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding.Preview;

namespace TombEditor.Pathfinding;

/// <summary>A sector of a room, and the sectors that a portal shows in its place.</summary>
/// <param name="Room">The room.</param>
/// <param name="Sector">The sector in the room.</param>
internal readonly record struct SectorPlace(Room Room, VectorInt2 Sector)
{
    /// <summary>Goes through a doorway: a sector in the border of a room with an open portal is the one behind the portal.</summary>
    /// <param name="flipped">Whether the flip maps are on.</param>
    /// <returns>The sector behind the portal, or this one when it has no open portal.</returns>
    public SectorPlace BehindWallPortal(bool flipped)
        => Room.GetSectorTry(Sector)?.WallPortal is { IsTraversable: true } portal ? In(portal.AdjoiningRoom, flipped) : this;

    /// <summary>Goes down through the openings in the floor to the one that an enemy stands on.</summary>
    /// <param name="flipped">Whether the flip maps are on.</param>
    /// <returns>The sector at the bottom, or this one when its floor is closed.</returns>
    public SectorPlace AtBottom(bool flipped)
    {
        SectorPlace place = this;

        // The floor portals of a damaged level can lead round in a circle.
        for (int left = Level.MaxNumberOfRooms; left > 0 && place.IsOpenBelow; left--)
            place = place.In(place.Room.GetSector(place.Sector).FloorPortal.AdjoiningRoom, flipped);

        return place;
    }

    /// <summary>Gets a value indicating whether the floor is open to the room below, in one half at least: the pathfinding takes the floor down there then.</summary>
    public bool IsOpenBelow
        => Room.GetSectorTry(Sector) is { FloorPortal: not null } && PortalConnections.OfFloor(Room, Sector, includeGhostBlock: true).TraversableType != RoomConnectionType.NoPortal;

    private SectorPlace In(Room other, bool flipped)
    {
        Room shown = PathfindingPreview.RoomIn(other, flipped);
        return new SectorPlace(shown, Sector + Room.SectorPos - shown.SectorPos);
    }
}
