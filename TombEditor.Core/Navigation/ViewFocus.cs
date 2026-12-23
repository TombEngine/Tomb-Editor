using System.Numerics;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Navigation;

/// <summary>
/// What the orbit camera of the editor looks at to show a part of the level: the point that it turns around and its distance from that point, both in world units. The camera keeps its
/// angles; only the point and the distance change.
/// </summary>
/// <remarks>
/// The distance grows with the span of what is shown, so a whole room fits the view as the reset of the camera frames it: 0.8 sectors of distance for every sector of the diagonal of the
/// span, and 2.1 sectors more. An object is shown from a fixed distance of <see cref="ObjectDistanceInSectors"/> sectors.
/// </remarks>
/// <param name="Target">The point that the camera looks at, in world units.</param>
/// <param name="Distance">The distance of the camera from the point, in world units.</param>
public readonly record struct ViewFocus(Vector3 Target, float Distance)
{
    /// <summary>The distance of the camera from an object that has a position, in sectors.</summary>
    public const float ObjectDistanceInSectors = 3.0f;

    private const float DistancePerSpanSector = 0.8f;
    private const float ExtraDistanceInSectors = 2.1f;

    /// <summary>Frames a whole room, as the reset of the camera does.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The middle of the room, between its lowest floor and its highest ceiling, and a distance that fits the room.</returns>
    public static ViewFocus OfRoom(Room room)
        => new(room.WorldPos + room.GetLocalCenter(), DistanceFor(room.NumXSectors, room.NumZSectors));

    /// <summary>Frames a rectangle of sectors of a room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The sectors, in the coordinates of the room; the part outside the room is ignored for the heights.</param>
    /// <returns>The middle of the rectangle, between the lowest floor and the highest ceiling of its sectors that are not walls, and a distance that fits the rectangle.</returns>
    public static ViewFocus OfArea(Room room, RectangleInt2 area)
    {
        float floor = room.GetLowestCorner(area);
        float ceiling = room.GetHighestCorner(area);
        int width = area.X1 - area.X0 + 1;
        int depth = area.Y1 - area.Y0 + 1;

        var center = new Vector3(
            (area.X0 + width * 0.5f) * Level.SectorSizeUnit,
            (floor + ceiling) * 0.5f,
            (area.Y0 + depth * 0.5f) * Level.SectorSizeUnit);

        return new ViewFocus(room.WorldPos + center, DistanceFor(width, depth));
    }

    /// <summary>Frames an object: the point of an object that has a position, the sectors of an object that covers sectors (a trigger, a portal, a ghost block), and the room otherwise.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="room">The room of the object.</param>
    /// <returns>The focus.</returns>
    public static ViewFocus OfObject(ObjectInstance instance, Room room)
        => instance switch
        {
            PositionBasedObjectInstance positioned => new ViewFocus(room.WorldPos + positioned.Position, ObjectDistanceInSectors * Level.SectorSizeUnit),
            SectorBasedObjectInstance covering => OfArea(room, covering.Area),
            _ => OfRoom(room)
        };

    /// <summary>Gives the distance that fits a span of sectors in the view.</summary>
    /// <param name="widthInSectors">The span along x, in sectors.</param>
    /// <param name="depthInSectors">The span along z, in sectors.</param>
    /// <returns>The distance, in world units.</returns>
    public static float DistanceFor(int widthInSectors, int depthInSectors)
        => (new Vector2(widthInSectors, depthInSectors).Length() * DistancePerSpanSector + ExtraDistanceInSectors) * Level.SectorSizeUnit;
}
