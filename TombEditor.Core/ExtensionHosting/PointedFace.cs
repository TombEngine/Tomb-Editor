using System.Numerics;
using TombEditor.Extensions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Tells the tools of extensions what is at a place of a face.
/// </summary>
public static class PointedFace
{
    /// <summary>Adds what a face shows at the place of a point.</summary>
    /// <param name="point">The point, with its place in the room.</param>
    /// <param name="room">The room.</param>
    /// <param name="face">The face of the sector.</param>
    /// <param name="added">The added face that was hit instead of it, or <see langword="null"/>.</param>
    /// <param name="direction">The direction of the ray that hit it.</param>
    /// <param name="extension">The id of the extension that gets the point.</param>
    /// <returns>The point with the place on the face, the normal, the texture and the name of the added face.</returns>
    public static ToolPoint Describe(ToolPoint point, Room room, FaceId face, AddedRoomFace? added, Vector3 direction, string extension)
    {
        FaceSpot spot;

        if (added is { } hit && room.Added is { } faces)
            spot = FaceSpot.Of(faces, hit, point.PositionInRoom);
        else if (room.Drawn.TryGet(face, out RoomFace drawn))
            spot = FaceSpot.Of(room.Drawn, drawn, point.PositionInRoom);
        else
            return point;

        return point with
        {
            Place = new FacePlace(spot.Place.X, spot.Place.Y),
            Normal = Vector3.Dot(spot.Normal, direction) > 0.0f ? -spot.Normal : spot.Normal,
            Added = added is { } shown ? AddedFacesReader.CreateHit(shown.Group, shown.Number, extension) : null,
            Texture = new LevelTextures(room.Level.Settings).Create(spot.Texture) is { } texture ? new ShownTexture(texture, spot.TextureCoordinate) : null
        };
    }
}
