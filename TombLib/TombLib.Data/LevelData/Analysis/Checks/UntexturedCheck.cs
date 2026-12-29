#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Seams;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks the room geometry for faces without a texture. The compilers leave such a face out without a word, so the game shows a hole there.
/// </summary>
/// <remarks>
/// A face with the invisible texture is left out on purpose and passes, and so does a hidden room, which the compilers do not write. A room without any texture is one finding, so
/// a level that is not textured yet does not bury the other problems. A face that added faces cover passes when all of them have textures of their own. The face of a portal passes when the other room draws the same surface with a double-sided texture.
/// <para>
/// A level can have a default texture, which each face gets that the geometry adds (<see cref="LevelSettings.DefaultTexture"/>). In a new level it is the white placeholder
/// (<see cref="PlaceholderTexture"/>), and a face that still has it was never textured; where the default texture is another one, or none, the face got the picture by choice and passes. Another default texture is one that the builder chose, and a face that has it may be meant so: those faces are one
/// information for the level, and only for the rooms where most other faces have another texture.
/// </para>
/// </remarks>
public sealed class UntexturedCheck : ILevelCheck
{
    /// <summary>The id of the check.</summary>
    public const string CheckId = "untextured";

    private const int MaxNamedRooms = 10;

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Untextured faces: faces of the room geometry that have no texture. The compiler leaves them out, so the game shows a hole there through which the sky or another room is seen. "
            + "Faces that still show the white placeholder of a new level count too while it is the default texture of the level, since a new face then gets it by itself. Faces that were made invisible on purpose pass, and so does the side of a portal whose other side has a "
            + "double-sided texture. Faces with another default texture of the level are one information.";

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        Room[] rooms = [.. level.ExistingRooms.Where(static room => !room.Properties.Hidden)];
        bool facesGetThePlaceholder = PlaceholderTexture.IsIn(level.Settings.DefaultTexture);

        return [.. rooms.SelectMany(room => Check(room, facesGetThePlaceholder)), .. FacesWithTheDefaultTexture(rooms, level.Settings.DefaultTexture)];
    }

    /// <summary>Gets whether a face of the geometry of a room has no texture and no other room draws its surface, so the game shows a hole there.</summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="identity">The face.</param>
    /// <returns><see langword="true"/> for a hole.</returns>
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

        if (textured == 0)
        {
            string problem = blank.Count == 0
                ? $"No face of the room has a texture ({untextured.Count} faces), so the game shows nothing of the room."
                : $"No face of the room is textured yet ({untextured.Count + blank.Count} faces); {blank.Count} of them show the white placeholder {PlaceholderTexture.FileName}.";

            return [new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, null, problem, "Texture the floors, the ceilings and the walls of the room.")];
        }

        return [.. BySector(untextured, (sector, faces) => Finding(room, sector, faces)), .. BySector(blank, (sector, faces) => BlankFinding(room, sector, faces))];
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

    private static IEnumerable<LevelFinding> BySector(IEnumerable<(VectorInt2 Sector, SectorFace Face)> faces, Func<VectorInt2, IReadOnlyList<SectorFace>, LevelFinding> finding)
    {
        return faces
            .GroupBy(static entry => entry.Sector, static entry => entry.Face)
            .OrderBy(static sector => sector.Key.X)
            .ThenBy(static sector => sector.Key.Y)
            .Select(sector => finding(sector.Key, [.. sector.Order()]));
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

        string places = string.Join(", ", counts.OrderBy(static entry => entry.Faces).Take(MaxNamedRooms).Select(static entry => $"{entry.Room.Name} ({entry.Faces})"));

        if (counts.Count > MaxNamedRooms)
            places += $" and {counts.Count - MaxNamedRooms} more rooms";

        return [new LevelFinding(CheckId, LevelFindingSeverity.Information, null, null,
            $"{counts.Sum(static entry => entry.Faces)} faces have the default texture of the level in rooms that mostly have other textures. A new face gets it by itself, so nobody may have chosen it there: {places}.",
            "Look at the faces, and texture those that a change of the shape added.")];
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

    private static LevelFinding Finding(Room room, VectorInt2 sector, IReadOnlyList<SectorFace> faces)
    {
        string names = string.Join(", ", faces.Select(SeamText.FaceName));
        string message = faces.Count == 1
            ? $"The face {names} of sector ({sector.X}, {sector.Y}) has no texture, so the game shows a hole there."
            : $"{faces.Count} faces of sector ({sector.X}, {sector.Y}) have no texture, so the game shows holes there: {names}.";

        return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, sector, message,
            "Give each face a texture, or make it invisible if nothing should be seen there.");
    }

    private static LevelFinding BlankFinding(Room room, VectorInt2 sector, IReadOnlyList<SectorFace> faces)
    {
        string names = string.Join(", ", faces.Select(SeamText.FaceName));
        string subject = faces.Count == 1 ? $"The face {names} of sector ({sector.X}, {sector.Y}) still has" : $"{faces.Count} faces of sector ({sector.X}, {sector.Y}) still have";
        string list = faces.Count == 1 ? string.Empty : $": {names}";

        return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, sector,
            $"{subject} the white placeholder {PlaceholderTexture.FileName} that a new face gets{list}.",
            "Give each face a texture, or make it invisible if nothing should be seen there.");
    }
}
