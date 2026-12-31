using System.Numerics;
using TombLib.LevelData;

namespace TombEditor.Navigation;

/// <summary>
/// What the orbit camera of the editor looks at to show a room: the point that it turns around and its distance from that point, both in world units.
/// </summary>
/// <remarks>
/// The distance grows with the span of what is shown, so a whole room fits the view as the reset of the camera frames it: 0.8 sectors of distance for every sector of the diagonal of the
/// span, and 2.1 sectors more.
/// </remarks>
/// <param name="Target">The point that the camera looks at, in world units.</param>
/// <param name="Distance">The distance of the camera from the point, in world units.</param>
public readonly record struct ViewFocus(Vector3 Target, float Distance)
{
    private const float DistancePerSpanSector = 0.8f;
    private const float ExtraDistanceInSectors = 2.1f;

    /// <summary>Frames a whole room, as the reset of the camera does.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The middle of the room, between its lowest floor and its highest ceiling, and a distance that fits the room.</returns>
    public static ViewFocus OfRoom(Room room)
        => new(room.WorldPos + room.GetLocalCenter(), DistanceFor(room.NumXSectors, room.NumZSectors));

    /// <summary>Gives the distance that fits a span of sectors in the view.</summary>
    /// <param name="widthInSectors">The span along x, in sectors.</param>
    /// <param name="depthInSectors">The span along z, in sectors.</param>
    /// <returns>The distance, in world units.</returns>
    public static float DistanceFor(int widthInSectors, int depthInSectors)
        => (new Vector2(widthInSectors, depthInSectors).Length() * DistancePerSpanSector + ExtraDistanceInSectors) * Level.SectorSizeUnit;
}
