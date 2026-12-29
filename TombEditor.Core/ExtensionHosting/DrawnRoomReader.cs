using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Extensions;
using TombEditor.Lighting;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Lighting;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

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
    /// <returns>The copy, or <see langword="null"/> when the level does not have the room.</returns>
    public DrawnRoom? Read(Level level, RoomId id, long revision, ILevelLighting lighting)
    {
        if (level.ExistingRooms.FirstOrDefault(candidate => ids.GetId(candidate) == id) is not { } room)
            return null;

        RoomFaces drawn = room.Drawn;
        var lit = new Dictionary<Room, IReadOnlyList<Vector3>>();
        IReadOnlyList<Vector3> light = PortalLight.For(level, GetLight).GetColors(room);
        var textures = new LevelTextures(level.Settings);
        var faces = new List<DrawnFace>(drawn.SortedFaces.Count);

        foreach (RoomFace face in drawn.SortedFaces)
        {
            if (!face.Id.TryGetSector(out SectorFaceIdentity place) || SectorFaces.GetName(drawn, face, place.Face) is not { } name)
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

        return new DrawnRoom(id, revision, faces);

        // The light of a room that is not lit yet is calculated once for each reading.
        IReadOnlyList<Vector3> GetLight(Room needed)
        {
            if (!lit.TryGetValue(needed, out IReadOnlyList<Vector3>? known))
                lit[needed] = known = lighting.GetLight(needed);

            return known;
        }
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
