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
    private static readonly FindingFormat s_found = new("FlipRooms.Found", "The two versions of the room do not have the same static meshes. {0}.");
    private static readonly FindingFormat s_onlyIn = new("FlipRooms.OnlyIn", "Only in '{0}': {1}");
    private static readonly FindingFormat s_staticAt = new("FlipRooms.StaticAt", "{0} at ({1}, {2})");
    private static readonly FindingFormat s_copyThem = new("FlipRooms.CopyThem", "Copy the static meshes that both versions are meant to have.");

    /// <summary>The id of the check.</summary>
    public const string CheckId = "flipRooms";

    private const int MaxNamed = 8;

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("FlipRooms.Name", "Flip rooms");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("FlipRooms.Description",
        "Lists static meshes that only one of the two versions of a flip room has, so they appear or vanish with the flip map. Later changes of one version are not copied to the other.");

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

        FindingText only = FindingText.List(new[] { Describe(room, here), Describe(flipped, there) }.OfType<FindingText>(), separator: "; ");

        return new LevelFinding(CheckId, LevelFindingSeverity.Information, room, null, s_found.With(only), s_copyThem);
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

    private static FindingText? Describe(Room room, IReadOnlyList<StaticInstance> statics)
    {
        return statics.Count == 0
            ? null
            : s_onlyIn.With(room.Name, FindingText.List(statics.Select(static mesh => s_staticAt.With(mesh.ItemType, mesh.SectorPosition.X, mesh.SectorPosition.Y)), MaxNamed));
    }
}
