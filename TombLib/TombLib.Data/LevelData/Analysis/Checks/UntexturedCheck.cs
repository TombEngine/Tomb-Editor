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
/// a level that is not textured yet does not bury the other problems.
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
            + "Faces that were made invisible on purpose pass.";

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
                untextured.Add((identity.Position, identity.Face));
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
