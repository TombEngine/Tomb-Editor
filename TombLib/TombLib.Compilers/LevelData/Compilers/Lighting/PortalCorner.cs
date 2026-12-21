#nullable enable

using static TombLib.LevelData.Room;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// The four sectors of a room that meet at an inner corner of its sector grid, as one floor or ceiling of the room connects them to other rooms. Both
/// compilers read them to decide which vertices of a room lie on an open portal: those move with a water surface or take the mist of a floor portal.
/// </summary>
internal readonly struct PortalCorner
{
    private readonly Room _room;
    private readonly int _x;
    private readonly int _z;

    // The sectors around the corner: at its own position and before it along X, along Z and along both.
    private readonly RoomConnectionInfo _atCorner;
    private readonly RoomConnectionInfo _beforeX;
    private readonly RoomConnectionInfo _beforeZ;
    private readonly RoomConnectionInfo _beforeXZ;

    private PortalCorner(Room room, int x, int z, bool floor)
    {
        _room = room;
        _x = x;
        _z = z;

        _atCorner = ConnectionOf(room, new VectorInt2(x, z), floor);
        _beforeX = ConnectionOf(room, new VectorInt2(x - 1, z), floor);
        _beforeZ = ConnectionOf(room, new VectorInt2(x, z - 1), floor);
        _beforeXZ = ConnectionOf(room, new VectorInt2(x - 1, z - 1), floor);
    }

    /// <summary>Gets whether all four sectors are fully open portals.</summary>
    public bool IsTraversable => _atCorner.TraversableType == RoomConnectionType.FullPortal &&
                                 _beforeX.TraversableType == RoomConnectionType.FullPortal &&
                                 _beforeZ.TraversableType == RoomConnectionType.FullPortal &&
                                 _beforeXZ.TraversableType == RoomConnectionType.FullPortal;

    /// <summary>Gets whether exactly one of the four sectors is a triangular portal, open in the triangle that has its corner here.</summary>
    public bool IsOppositeCorner
    {
        get
        {
            bool atCornerOnly = _atCorner.TraversableType == RoomConnectionType.TriangularPortalXnZn &&
                                !_beforeX.IsTriangularPortal && !_beforeZ.IsTriangularPortal && !_beforeXZ.IsTriangularPortal;
            bool beforeXOnly = !_atCorner.IsTriangularPortal && _beforeX.TraversableType == RoomConnectionType.TriangularPortalXpZn &&
                               !_beforeZ.IsTriangularPortal && !_beforeXZ.IsTriangularPortal;
            bool beforeZOnly = !_atCorner.IsTriangularPortal && !_beforeX.IsTriangularPortal &&
                               _beforeZ.TraversableType == RoomConnectionType.TriangularPortalXnZp && !_beforeXZ.IsTriangularPortal;
            bool beforeXZOnly = !_atCorner.IsTriangularPortal && !_beforeX.IsTriangularPortal && !_beforeZ.IsTriangularPortal &&
                                _beforeXZ.TraversableType == RoomConnectionType.TriangularPortalXpZp;

            return atCornerOnly || beforeXOnly || beforeZOnly || beforeXZOnly;
        }
    }

    /// <summary>
    /// Gets whether a vertex at the corner lies on an open surface: the four sectors are open portals (fully, or the one triangle at the corner) and
    /// none of them is a wall.
    /// </summary>
    public bool IsOpenSurface => (IsTraversable || IsOppositeCorner) &&
                                 _atCorner.AnyType != RoomConnectionType.NoPortal && !_room.Sectors[_x, _z].IsAnyWall &&
                                 _beforeX.AnyType != RoomConnectionType.NoPortal && !_room.Sectors[_x - 1, _z].IsAnyWall &&
                                 _beforeZ.AnyType != RoomConnectionType.NoPortal && !_room.Sectors[_x, _z - 1].IsAnyWall &&
                                 _beforeXZ.AnyType != RoomConnectionType.NoPortal && !_room.Sectors[_x - 1, _z - 1].IsAnyWall;

    /// <summary>Reads the corner of a room's sector grid at an inner grid position.</summary>
    /// <param name="room">The room.</param>
    /// <param name="direction">The direction of the portal: the floor connections are read for a floor portal, the ceiling connections otherwise.</param>
    /// <param name="x">The X position of the corner on the sector grid, from 1 to the room's width less one.</param>
    /// <param name="z">The Z position of the corner on the sector grid, from 1 to the room's depth less one.</param>
    public static PortalCorner Of(Room room, PortalDirection direction, int x, int z)
        => new(room, x, z, direction == PortalDirection.Floor);

    private static RoomConnectionInfo ConnectionOf(Room room, VectorInt2 position, bool floor)
        => floor ? room.GetFloorRoomConnectionInfo(position) : room.GetCeilingRoomConnectionInfo(position);
}
