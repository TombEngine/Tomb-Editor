#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Seams;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks the room geometry for faces without a texture. The compilers leave such a face out without a word, so the game shows a hole there.
/// </summary>
/// <remarks>
/// A face with the invisible texture is left out on purpose and passes, and so does a hidden room, which the compilers do not write. A room without any texture is one finding, so
/// a level that is not textured yet does not bury the other problems. The face of a portal passes when the other room draws the same surface with a double-sided texture.
/// </remarks>
public sealed class UntexturedCheck : ILevelCheck
{
    /// <summary>The id of the check.</summary>
    public const string CheckId = "untextured";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Untextured faces: faces of the room geometry that have no texture. The compiler leaves them out, so the game shows a hole there through which the sky or another room is seen. "
            + "Faces that were made invisible on purpose pass, and so does the side of a portal whose other side has a double-sided texture.";

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
        => level.Rooms.Where(static room => room is not null && !room.Properties.Hidden).SelectMany(Check);

    private static IEnumerable<LevelFinding> Check(Room room)
    {
        var untextured = new List<(VectorInt2 Sector, SectorFace Face)>();
        int textured = 0;

        foreach (SectorFaceIdentity identity in room.RoomGeometry.VertexRangeLookup.Keys)
        {
            if (room.Sectors[identity.Position.X, identity.Position.Y].GetFaceTexture(identity.Face).Texture is null)
            {
                if (!IsDrawnFromTheOtherRoom(room, identity))
                    untextured.Add((identity.Position, identity.Face));
            }
            else
                textured++;
        }

        if (untextured.Count == 0)
            return [];

        if (textured == 0)
        {
            return [new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, null,
                $"No face of the room has a texture ({untextured.Count} faces), so the game shows nothing of the room.",
                "Texture the floors, the ceilings and the walls of the room.")];
        }

        return untextured
            .GroupBy(static entry => entry.Sector, static entry => entry.Face)
            .OrderBy(static sector => sector.Key.X)
            .ThenBy(static sector => sector.Key.Y)
            .Select(sector => Finding(room, sector.Key, [.. sector.Order()]));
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
                if (room.GetFloorRoomConnectionInfo(position).AnyType != Room.RoomConnectionType.FullPortal)
                    return false;

                portal = sector.FloorPortal;
                others = [SectorFace.Ceiling, SectorFace.Ceiling_Triangle2];
                break;

            case SectorFace.Ceiling or SectorFace.Ceiling_Triangle2:
                if (room.GetCeilingRoomConnectionInfo(position).AnyType != Room.RoomConnectionType.FullPortal)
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

        SectorFace[] drawn = [.. others.Where(face => other.RoomGeometry.VertexRangeLookup.ContainsKey(new SectorFaceIdentity(there.X, there.Y, face)))];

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
}
