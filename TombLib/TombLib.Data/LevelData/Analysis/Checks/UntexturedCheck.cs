#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Seams;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks the room geometry for faces without a texture. The compilers leave such a face out without a word, so the game draws nothing there.
/// </summary>
/// <remarks>
/// A face with the invisible texture is left out on purpose and passes, and so does a hidden room, which the compilers do not write. A room is one finding, so
/// a level that is not textured yet does not bury the other problems. The face of a portal passes when the other room draws the same surface with a double-sided texture. In a room with an
/// imported geometry and few textured faces the finding is an information, since the geometry can be all that the room shows. A face that added faces cover passes when all of them have
/// textures of their own.
/// <para>
/// A level can have a default texture, which each face gets that the geometry adds (<see cref="LevelSettings.DefaultTexture"/>). In a new level it is the white placeholder
/// (<see cref="PlaceholderTexture"/>), and a face that still has it was never textured; where the default texture is another one, or none, the face got the picture by choice and passes. Another default texture is one that the builder chose, and a face that has it may be meant so: those faces are one
/// information for the level, and only for the rooms where most other faces have another texture.
/// </para>
/// </remarks>
public sealed class UntexturedCheck : ILevelCheck
{
    private static readonly FindingFormat s_nothing = new("Untextured.Nothing", "No face of the room has a texture ({0} faces), so the game draws nothing there.");
    private static readonly FindingFormat s_notYet = new("Untextured.NotYet", "No face of the room is textured yet ({0} faces); {1} of them show the white placeholder {2}.") { Kind = "Untextured.Nothing" };
    private static readonly FindingFormat s_textureRoom = new("Untextured.TextureRoom", "Texture the floors, the ceilings and the walls of the room.");
    private static readonly FindingFormat s_face = new("Untextured.Face", "The {2} of sector ({0}, {1}) has no texture, so the game draws nothing there.");
    private static readonly FindingFormat s_faces = new("Untextured.Faces", "{3} faces of sector ({0}, {1}) have no texture, so the game draws nothing there: {2}.") { Kind = "Untextured.Face" };
    private static readonly FindingFormat s_roomFaces = new("Untextured.RoomFaces", "{0} faces of the room have no texture, so the game draws nothing there.") { Kind = "Untextured.Face" };
    private static readonly FindingFormat s_blankFace = new("Untextured.BlankFace", "The {2} of sector ({0}, {1}) still has the white placeholder {4} that a new face gets.");
    private static readonly FindingFormat s_blankFaces = new("Untextured.BlankFaces", "{3} faces of sector ({0}, {1}) still have the white placeholder {4} that a new face gets: {2}.") { Kind = "Untextured.BlankFace" };
    private static readonly FindingFormat s_blankRoomFaces = new("Untextured.BlankRoomFaces", "{0} faces of the room still have the white placeholder {1} that a new face gets.") { Kind = "Untextured.BlankFace" };
    private static readonly FindingFormat s_textureFace = new("Untextured.TextureFace", "Give each face a texture, or make it invisible if nothing should be seen there.");
    private static readonly FindingFormat s_default = new("Untextured.DefaultTexture", "{0} faces have the default texture of the level in rooms that mostly have other textures. A new face gets it by itself, so nobody may have chosen it there: {1}.");
    private static readonly FindingFormat s_roomWithCount = new("Untextured.RoomWithCount", "{0} ({1})");
    private static readonly FindingFormat s_lookAtFaces = new("Untextured.LookAtFaces", "Look at the faces, and texture those that a change of the shape added.");

    /// <summary>The id of the check.</summary>
    public const string CheckId = "untextured";

    private const int MaxNamedRooms = 10;

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("Untextured.Name", "Faces without a texture");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("Untextured.Description",
        "Looks for faces of rooms that have no texture, so the game draws nothing there, or that still show the white placeholder of a new level. Faces that are invisible on purpose do not count.");

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        Room[] rooms = [.. level.ExistingRooms.Where(static room => !room.Properties.Hidden)];
        bool facesGetThePlaceholder = PlaceholderTexture.IsIn(level.Settings.DefaultTexture);

        return [.. rooms.SelectMany(room => Check(room, facesGetThePlaceholder)), .. FacesWithTheDefaultTexture(rooms, level.Settings.DefaultTexture)];
    }

    /// <summary>Gets whether a face of the geometry of a room has no texture and no other room draws its surface, so the game draws nothing there.</summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="identity">The face.</param>
    /// <returns><see langword="true"/> for a face that is missing in the game.</returns>
    public static bool ShowsNothing(Room room, SectorFaceIdentity identity)
        => room.Sectors[identity.Position.X, identity.Position.Y].GetFaceTexture(identity.Face).Texture is null && !IsDrawnFromTheOtherRoom(room, identity);

    private static IEnumerable<LevelFinding> Check(Room room, bool facesGetThePlaceholder)
    {
        var untextured = new List<(VectorInt2 Sector, SectorFace Face)>();
        var blank = new List<(VectorInt2 Sector, SectorFace Face)>();
        int textured = 0;

        foreach (SectorFaceIdentity identity in ShownFacesOf(room))
        {
            TextureArea texture = room.Sectors[identity.Position.X, identity.Position.Y].GetFaceTexture(identity.Face);

            if (texture.Texture is null)
            {
                if (ShowsNothing(room, identity))
                    untextured.Add((identity.Position, identity.Face));
            }
            else if (facesGetThePlaceholder && PlaceholderTexture.IsIn(texture))
            {
                blank.Add((identity.Position, identity.Face));
            }
            else
            {
                textured++;
            }
        }

        if (untextured.Count + blank.Count == 0)
            return [];

        // The geometry can be the look of the room, and its own faces only the collision. Where most faces are textured, they are the look, and the geometry only stands in the room.
        bool isShownByGeometry = textured < untextured.Count && room.Objects.Any(static instance => instance is ImportedGeometryInstance { Model: not null });
        LevelFindingSeverity missing = isShownByGeometry ? LevelFindingSeverity.Information : LevelFindingSeverity.Warning;

        if (textured == 0)
        {
            FindingText problem = blank.Count == 0
                ? s_nothing.With(untextured.Count)
                : s_notYet.With(untextured.Count + blank.Count, blank.Count, PlaceholderTexture.FileName);

            return [new LevelFinding(CheckId, blank.Count == 0 ? missing : LevelFindingSeverity.Warning, room, null, problem, s_textureRoom)];
        }

        List<LevelFinding> findings = [];

        if (untextured.Count > 0)
            findings.Add(Finding(room, untextured, missing, isBlank: false));

        if (blank.Count > 0)
            findings.Add(Finding(room, blank, LevelFindingSeverity.Warning, isBlank: true));

        return findings;
    }

    // Added faces can cover a face and have textures of their own, so nothing of its texture is seen.
    private static IEnumerable<SectorFaceIdentity> ShownFacesOf(Room room)
    {
        if (room.Added is not { } added)
            return SectorFacesOf(room);

        HashSet<FaceId> shownByParts = [.. added.Faces.Where(static face => face.Group.GetTexture(face.Number) == TextureArea.None).Select(static face => face.Plain)];

        return SectorFacesOf(room).Where(identity => new FaceId(identity) is var face && (!added.Covers(face) || shownByParts.Contains(face)));
    }

    // The texture of a face is one of its sector.
    private static IEnumerable<SectorFaceIdentity> SectorFacesOf(Room room)
    {
        foreach (RoomFace face in room.Drawn.SortedFaces)
        {
            if (face.Id.TryGetSector(out SectorFaceIdentity identity))
                yield return identity;
        }
    }

    private static IEnumerable<LevelFinding> FacesWithTheDefaultTexture(IEnumerable<Room> rooms, TextureArea defaultTexture)
    {
        if (defaultTexture.Texture is null || PlaceholderTexture.IsIn(defaultTexture))
            return [];

        var counts = new List<(Room Room, int Faces)>();

        foreach (Room room in rooms)
        {
            int all = SectorFacesOf(room).Count();
            int withDefault = SectorFacesOf(room).Count(face => room.Sectors[face.Position.X, face.Position.Y].GetFaceTexture(face.Face) == defaultTexture);

            // Where it is the look of the room, it was chosen.
            if (withDefault > 0 && withDefault * 2 < all)
                counts.Add((room, withDefault));
        }

        if (counts.Count == 0)
            return [];

        var places = FindingText.List(counts.OrderBy(static entry => entry.Faces).Select(static entry => s_roomWithCount.With(entry.Room.Name, entry.Faces)), MaxNamedRooms);

        return [new LevelFinding(CheckId, LevelFindingSeverity.Information, null, null,
            s_default.With(counts.Sum(static entry => entry.Faces), places), s_lookAtFaces)];
    }

    // Both rooms of a portal with an opacity build its surface. A double-sided texture on one of the two is seen from both rooms. A floor and a ceiling are one surface only where
    // their heights match on the whole sector.
    private static bool IsDrawnFromTheOtherRoom(Room room, SectorFaceIdentity identity)
    {
        Sector sector = room.Sectors[identity.Position.X, identity.Position.Y];
        VectorInt2 position = identity.Position;
        PortalInstance? portal;
        SectorFace[] others;

        switch (identity.Face)
        {
            case SectorFace.Floor or SectorFace.Floor_Triangle2:
                if (PortalConnections.OfFloor(room, position).AnyType != RoomConnectionType.FullPortal)
                    return false;

                portal = sector.FloorPortal;
                others = [SectorFace.Ceiling, SectorFace.Ceiling_Triangle2];
                break;

            case SectorFace.Ceiling or SectorFace.Ceiling_Triangle2:
                if (PortalConnections.OfCeiling(room, position).AnyType != RoomConnectionType.FullPortal)
                    return false;

                portal = sector.CeilingPortal;
                others = [SectorFace.Floor, SectorFace.Floor_Triangle2];
                break;

            // The two rooms of a wall portal overlap: the wall is the far side of this border sector and the near side of the next one, which is a border sector of the other room.
            case SectorFace.Wall_PositiveX_Middle:
                portal = sector.WallPortal;
                position += new VectorInt2(1, 0);
                others = [SectorFace.Wall_NegativeX_Middle];
                break;

            case SectorFace.Wall_NegativeX_Middle:
                portal = sector.WallPortal;
                position += new VectorInt2(-1, 0);
                others = [SectorFace.Wall_PositiveX_Middle];
                break;

            case SectorFace.Wall_PositiveZ_Middle:
                portal = sector.WallPortal;
                position += new VectorInt2(0, 1);
                others = [SectorFace.Wall_NegativeZ_Middle];
                break;

            case SectorFace.Wall_NegativeZ_Middle:
                portal = sector.WallPortal;
                position += new VectorInt2(0, -1);
                others = [SectorFace.Wall_PositiveZ_Middle];
                break;

            default:
                return false;
        }

        if (portal?.AdjoiningRoom is not { Properties.Hidden: false } other)
            return false;

        VectorInt2 there = position + room.SectorPos - other.SectorPos;

        if (there.X < 0 || there.Y < 0 || there.X >= other.NumXSectors || there.Y >= other.NumZSectors)
            return false;

        SectorFace[] drawn = [.. others.Where(face => other.Drawn.Contains(new FaceId(there.X, there.Y, face)))];

        return drawn.Length > 0 && drawn.All(face => other.Sectors[there.X, there.Y].GetFaceTexture(face) is { Texture: not null, DoubleSided: true, TextureIsInvisible: false });
    }

    private static LevelFinding Finding(Room room, IReadOnlyList<(VectorInt2 Sector, SectorFace Face)> faces, LevelFindingSeverity severity, bool isBlank)
    {
        IReadOnlyList<LevelFindingPlace> places = LevelFindingPlace.OfSectors(faces.OrderBy(static entry => entry.Face).Select(static entry => (entry.Sector, PlaceTexts.Face(entry.Face))));
        VectorInt2 first = places.Count == 0 ? faces[0].Sector : places[0].Sector;

        FindingText problem = places.Count == 0
            ? OfOneSector(faces.Count == 1, isBlank).With(first.X, first.Y, PlaceTexts.Faces(faces.Select(static entry => entry.Face).Order()), faces.Count, PlaceholderTexture.FileName)
            : (isBlank ? s_blankRoomFaces : s_roomFaces).With(faces.Count, PlaceholderTexture.FileName);

        return new LevelFinding(CheckId, severity, room, first, problem, s_textureFace) { Places = places };
    }

    private static FindingFormat OfOneSector(bool isOneFace, bool isBlank) => (isBlank, isOneFace) switch
    {
        (false, true) => s_face,
        (false, false) => s_faces,
        (true, true) => s_blankFace,
        _ => s_blankFaces
    };
}
