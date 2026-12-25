#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Lists the static meshes that only one of the two versions of a flip room has. A static mesh belongs to its version, so it is there or gone when the flip map is on; that can be the point of the flip map, so the
/// finding is information, one for each pair of rooms.
/// </summary>
public sealed class FlipRoomsCheck : ILevelCheck
{
    /// <summary>The id of the check.</summary>
    public const string CheckId = "flipRooms";

    private const int MaxNamed = 8;

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Flip rooms: static meshes that only one of the two versions of a room has, so they appear or vanish with the flip map. Information, one finding per pair of rooms: later changes of one version are not copied to the other.";

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        return level.ExistingRooms
            .Where(static room => room.AlternateBaseRoom is null && room.AlternateRoom is not null)
            .Select(static room => Compare(room, room.AlternateRoom))
            .OfType<LevelFinding>();
    }

    private static LevelFinding? Compare(Room room, Room flipped)
    {
        List<StaticInstance> here = [.. room.Objects.OfType<StaticInstance>()];
        List<StaticInstance> there = [.. flipped.Objects.OfType<StaticInstance>()];

        // First the statics that stand at the same place, then those that one version has somewhere else.
        Match(here, there, static (first, second) => first.WadObjectId == second.WadObjectId && first.Position == second.Position);
        Match(here, there, static (first, second) => first.WadObjectId == second.WadObjectId);

        if (here.Count + there.Count == 0)
            return null;

        string only = string.Join("; ", new[] { Describe(room, here), Describe(flipped, there) }.OfType<string>());

        return new LevelFinding(CheckId, LevelFindingSeverity.Information, room, null,
            $"The two versions of the room do not have the same static meshes. {only}.",
            "Copy the static meshes that both versions are meant to have.");
    }

    private static void Match(List<StaticInstance> here, List<StaticInstance> there, Func<StaticInstance, StaticInstance, bool> isSame)
    {
        for (int i = here.Count - 1; i >= 0; i--)
        {
            int other = there.FindIndex(candidate => isSame(here[i], candidate));

            if (other < 0)
                continue;

            here.RemoveAt(i);
            there.RemoveAt(other);
        }
    }

    private static string? Describe(Room room, IReadOnlyList<StaticInstance> statics)
    {
        if (statics.Count == 0)
            return null;

        string names = string.Join(", ", statics.Take(MaxNamed).Select(static mesh => $"{mesh.ItemType} at ({mesh.SectorPosition.X}, {mesh.SectorPosition.Y})"));
        string more = statics.Count > MaxNamed ? $" and {statics.Count - MaxNamed} more" : string.Empty;

        return $"Only in '{room.Name}': {names}{more}";
    }
}
