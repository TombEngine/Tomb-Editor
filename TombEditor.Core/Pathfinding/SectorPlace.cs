using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;

namespace TombEditor.Pathfinding;

/// <summary>A sector of a room, and the one whose floor is seen there. What is shown and what is said both ask the floor that is seen, so they cannot differ.</summary>
/// <param name="Room">The room.</param>
/// <param name="Sector">The sector in the room.</param>
internal readonly record struct SectorPlace(Room Room, VectorInt2 Sector)
{
    /// <summary>Gets the part of the floor that is open to the room below.</summary>
    public RoomConnectionType Opening
        => Room.GetSectorTry(Sector) is { FloorPortal: not null } ? PortalConnections.OfFloor(Room, Sector, includeGhostBlock: true).TraversableType : RoomConnectionType.NoPortal;

    /// <summary>Gets a value indicating whether the floor is open to the room below, in one half at least: the pathfinding takes the floor down there then.</summary>
    public bool IsOpenBelow
        => Opening != RoomConnectionType.NoPortal;

    /// <summary>
    /// Goes to the sector whose floor is seen here: through the doorway when the sector is in the border of its room, and then down through the openings in the floors.
    /// </summary>
    /// <param name="flipped">Whether the flip maps are on.</param>
    /// <returns>The sector, or this one when it has no doorway and no opening.</returns>
    public SectorPlace OnFloor(bool flipped)
    {
        SectorPlace place = BehindDoorway(flipped);

        // The portals of a damaged level can lead round in a circle.
        for (int left = Level.MaxNumberOfRooms; left > 0 && place.IsOpenBelow; left--)
            place = place.Below(flipped);

        return place;
    }

    /// <summary>Goes through the doorway when the sector is in the border of its room, and through more than one where rooms meet at a corner.</summary>
    /// <param name="flipped">Whether the flip maps are on.</param>
    /// <returns>The sector, or this one when it has no doorway.</returns>
    public SectorPlace BehindDoorway(bool flipped)
    {
        SectorPlace place = this;

        for (int left = Level.MaxNumberOfRooms; left > 0 && place.Room.GetSectorTry(place.Sector)?.WallPortal is { IsTraversable: true } portal; left--)
            place = place.In(portal.AdjoiningRoom, flipped);

        return place;
    }

    /// <summary>Goes down to the next room, for a sector that is open below (<see cref="IsOpenBelow"/>).</summary>
    /// <param name="flipped">Whether the flip maps are on.</param>
    /// <returns>The sector below.</returns>
    public SectorPlace Below(bool flipped)
        => In(Room.GetSector(Sector).FloorPortal.AdjoiningRoom, flipped);

    /// <summary>Goes up to the next room.</summary>
    /// <param name="flipped">Whether the flip maps are on.</param>
    /// <returns>The sector above, which need not be open to this one (<see cref="IsOpenBelow"/>), or <see langword="null"/> when there is no room above.</returns>
    public SectorPlace? Above(bool flipped)
        => Room.GetSectorTry(Sector)?.CeilingPortal is { } portal ? In(portal.AdjoiningRoom, flipped) : null;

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
