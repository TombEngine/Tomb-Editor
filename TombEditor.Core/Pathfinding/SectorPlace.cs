using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;

namespace TombEditor.Pathfinding;

/// <summary>A sector of a room, and the one whose floor is seen there. What is shown, what is said and where an enemy starts all ask the floor that is seen, so they cannot differ.</summary>
/// <param name="Room">The room.</param>
/// <param name="Sector">The sector in the room.</param>
internal readonly record struct SectorPlace(Room Room, VectorInt2 Sector)
{
    /// <summary>Gets a value indicating whether the floor is open to the room below, in one half at least: the pathfinding takes the floor down there then.</summary>
    public bool IsOpenBelow
        => Room.GetSectorTry(Sector) is { FloorPortal: not null } && PortalConnections.OfFloor(Room, Sector, includeGhostBlock: true).TraversableType != RoomConnectionType.NoPortal;

    /// <summary>
    /// Goes to the sector whose floor is seen here: through the doorway when the sector is in the border of its room, through more than one where rooms meet at a corner, and then down through the
    /// openings in the floors.
    /// </summary>
    /// <param name="flipped">Whether the flip maps are on.</param>
    /// <returns>The sector, or this one when it has no doorway and no opening.</returns>
    public SectorPlace OnFloor(bool flipped)
    {
        SectorPlace place = this;

        // The portals of a damaged level can lead round in a circle.
        for (int left = Level.MaxNumberOfRooms; left > 0 && place.Room.GetSectorTry(place.Sector)?.WallPortal is { IsTraversable: true } portal; left--)
            place = place.In(portal.AdjoiningRoom, flipped);

        for (int left = Level.MaxNumberOfRooms; left > 0 && place.IsOpenBelow; left--)
            place = place.In(place.Room.GetSector(place.Sector).FloorPortal.AdjoiningRoom, flipped);

        return place;
    }

    /// <summary>
    /// Gets the box of the floor that is seen here. The box of a sector over an opening can be another one: over a pool the classic engines have one for the dry room too, and over a flip room there is
    /// only one for the level without flips.
    /// </summary>
    /// <param name="preview">The boxes of the level.</param>
    /// <param name="flipped">Whether the flip maps are on.</param>
    /// <returns>The box, or <see cref="PathfindingData.NoBox"/> when no enemy can stand there.</returns>
    public int BoxOnFloor(PathfindingPreview preview, bool flipped)
    {
        SectorPlace floor = OnFloor(flipped);

        return floor.IsOpenBelow ? PathfindingData.NoBox : preview.BoxAt(floor.Room, floor.Sector.X, floor.Sector.Y);
    }

    private SectorPlace In(Room other, bool flipped)
    {
        Room shown = PathfindingPreview.RoomIn(other, flipped);
        return new SectorPlace(shown, Sector + Room.SectorPos - shown.SectorPos);
    }
}
