using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Extensions;
using TombEditor.Lighting;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.Compilers.Lighting;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Copies the faces that a room draws into the records of the extensions.
/// </summary>
/// <param name="ids">Numbers the rooms and the portals.</param>
public sealed class DrawnRoomReader(LevelIds ids)
{
    /// <summary>
    /// Reads the faces of a room, on the UI thread.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="id">The room.</param>
    /// <param name="revision">The revision of the level.</param>
    /// <param name="lighting">Gives the light of the rooms, also of those that are not lit yet.</param>
    /// <param name="extension">The id of the extension that reads them, to tell its own added faces from others.</param>
    /// <returns>The copy, or <see langword="null"/> when the level does not have the room.</returns>
    public DrawnRoom? Read(Level level, RoomId id, long revision, ILevelLighting lighting, string extension)
    {
        if (level.ExistingRooms.FirstOrDefault(candidate => ids.GetId(candidate) == id) is not { } room)
            return null;

        RoomFaces drawn = room.Drawn;
        var lights = PortalLight.For(level, lighting.GetLight, lighting.GetAddedLight);
        IReadOnlyList<Vector3> light = lights.GetColors(room);
        var textures = new LevelTextures(level.Settings);
        var faces = new List<DrawnFace>(drawn.SortedFaces.Count);

        foreach (RoomFace face in drawn.SortedFaces)
        {
            // The view draws added faces instead of a covered one.
            if (room.Added?.Covers(face.Id) == true || !face.Id.TryGetSector(out SectorFaceIdentity place) || SectorFaces.GetName(drawn, face, place.Face) is not { } name)
                continue;

            var corners = new DrawnCorner[face.VertexCount];

            for (int i = 0; i < corners.Length; i++)
            {
                int vertex = face.FirstVertex + i;

                corners[i] = new DrawnCorner(drawn.Positions[vertex] + room.WorldPos, drawn.TextureCoordinates[vertex], light[vertex]);
            }

            faces.Add(new DrawnFace(place.Position.X, place.Position.Y, name, corners)
            {
                Texture = textures.Create(drawn.TextureOf(face)),
                Portal = GetPortal(room, place, name) is { } portal ? ids.GetId(portal) : null
            });
        }

        if (room.Added is { } added)
        {
            IReadOnlyList<Vector3> addedLight = lights.GetAddedColors(room);

            faces.AddRange(added.Faces.Select(face => Create(room, added, face, addedLight, textures, extension)).OfType<DrawnFace>());
        }

        return new DrawnRoom(id, revision, faces);
    }

    // A face that is added to a surface with a fold lies on one of its two triangles, as its texture does.
    private DrawnFace? Create(Room room, AddedRoomFaces added, in AddedRoomFace face, IReadOnlyList<Vector3> light, LevelTextures textures, string extension)
    {
        if (!room.Drawn.TryGet(face.Plain, out RoomFace plain) || !face.Plain.TryGetSector(out SectorFaceIdentity place) || SectorFaces.GetName(room.Drawn, plain, place.Face) is not { } name)
            return null;

        TextureArea texture = added.TextureOf(face);
        int first = face.FirstCorner;
        int[] triangles = face.CornerCount == 4 ? [0, 1, 2, 0, 2, 3] : [0, 1, 2];

        return new DrawnFace(place.Position.X, place.Position.Y, name, [.. triangles.Select(CreateCorner)])
        {
            Texture = textures.Create(texture),
            Portal = face.Group.CoversFace && GetPortal(room, place, name) is { } portal ? ids.GetId(portal) : null,
            Added = AddedFacesReader.CreateHit(face.Group, face.Number, extension)
        };

        DrawnCorner CreateCorner(int number)
            => new(added.Corners[first + number].Position + room.WorldPos, texture.GetTexCoord(number), light[first + number]);
    }

    private static PortalInstance? GetPortal(Room room, SectorFaceIdentity place, LevelFace face) => face switch
    {
        { Kind: LevelFaceKind.Floor } => GetPortal(PortalConnections.OfFloor(room, place.Position), face.Half),
        { Kind: LevelFaceKind.Ceiling } => GetPortal(PortalConnections.OfCeiling(room, place.Position), face.Half),
        { Part: WallPart.Middle, Side: not SectorSide.Diagonal } => room.Sectors[place.Position.X, place.Position.Y].WallPortal,
        _ => null
    };

    // Where the surfaces of the two rooms meet with one half only, the other half is a floor or a ceiling like any other.
    private static PortalInstance? GetPortal(RoomConnectionInfo connection, SectorCorner half)
    {
        SectorCorner open = connection.AnyType switch
        {
            RoomConnectionType.TriangularPortalXnZp => SectorCorner.NorthWest,
            RoomConnectionType.TriangularPortalXpZp => SectorCorner.NorthEast,
            RoomConnectionType.TriangularPortalXpZn => SectorCorner.SouthEast,
            RoomConnectionType.TriangularPortalXnZn => SectorCorner.SouthWest,
            _ => SectorCorner.None
        };

        bool isOpen = connection.AnyType != RoomConnectionType.NoPortal && (open == SectorCorner.None || half == SectorCorner.None || half == open);

        return isOpen ? connection.Portal : null;
    }
}
