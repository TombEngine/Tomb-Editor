using TombLib.LevelData;

namespace TombLib.Tests.LevelData.Develop;

/// <summary>
/// What differs on purpose from the older version: a part of a recorded level or an edit of rooms, with the reason in plain words. A difference that is not here fails the test, and so does one
/// that is here and does not show.
/// </summary>
internal static class IntendedDifferences
{
    private const string PoolReason = "The height of a portal was the lowest or the highest corner of the whole room, so the marks at the edge of a pool were wrong where another sector is lower or higher (#975). It is that of its own sectors now.";
    private const string MirrorReason = "The texture of a triangular wall kept a fourth corner of the unmirrored one, which no face shows. It follows the third one now.";
    private const string EnlargeReason = "A portal in a wall that moved outwards stayed in the middle of the room. It goes now, on both sides.";

    /// <summary>A part that differs in the level files of some engines.</summary>
    /// <param name="Level">The name of the recorded level, or <see langword="null"/> for every level.</param>
    /// <param name="Part">The name of the part, or its beginning or its end behind or before a star.</param>
    /// <param name="Engines">The engines whose files differ.</param>
    /// <param name="Reason">What the older version did and what is done now.</param>
    public sealed record PartOfLevel(string? Level, string Part, IReadOnlyList<TRVersion.Game> Engines, string Reason)
    {
        /// <summary>Gets whether a part of a level file is meant.</summary>
        public bool Covers(string level, TRVersion.Game engine, string part)
        {
            bool isPart = Part.StartsWith('*') ? part.EndsWith(Part[1..], StringComparison.Ordinal)
                : Part.EndsWith('*') ? part.StartsWith(Part[..^1], StringComparison.Ordinal)
                : part == Part;

            return isPart && (Level is null || Level == level) && Engines.Contains(engine);
        }
    }

    /// <summary>Gets the parts of the recorded levels that differ, with the reasons. What the code makes of them now is in the goldens of the compilers.</summary>
    public static IReadOnlyList<PartOfLevel> Levels { get; } =
    [
        new(null, "TRNG chunk 8002", [TRVersion.Game.TRNG],
            "The list of animated textures had an entry for each sequence of the finished level. It has one for each set now, in the order in which triggers name the sets."),
        new(null, "* backs", [TRVersion.Game.TombEngine],
            "The backs of faces with a texture on both sides had no normals, so moving lights on them changed with the view and bump maps did not show. They have those of the front turned around now."),
        new("Ceilings", "room 0 (Vault) sectors", [TRVersion.Game.TombEngine],
            "The flat half of a diagonal step had the slope of the other half in its collision (#805). It is as flat as it is drawn now."),
        new("Ceilings", "room 0 (Vault) effects", [TRVersion.Game.TombEngine], PoolReason),
        new("Shading", "room 0 (Hall)", [TRVersion.Game.TR2, TRVersion.Game.TR3], PoolReason),
        new("Shading", "room 2 (Pool)", [TRVersion.Game.TR2, TRVersion.Game.TR3], PoolReason),
        new("Shading", "room 0 (Hall) effects", [TRVersion.Game.TombEngine], PoolReason),
        new("Shading", "room 2 (Pool) effects", [TRVersion.Game.TombEngine], PoolReason),
        new("Objects", "cameras and sinks", [TRVersion.Game.TR3], "A camera had flags that this engine does not read. They are left out now.")
    ];

    /// <summary>Gets the edits of rooms (by the name in the golden) that leave something else behind, with the reasons.</summary>
    public static IReadOnlyDictionary<string, string> RoomOperations { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["answers about sectors"] = "Extra splits behind a portal that cover a split of the portal wall were left out of the saved level when nothing is seen of them, and the covered split came up instead. They are saved now.",
        ["join heights that cross"] = "Extra splits of a wall stayed behind when a repair moved the floor or the ceiling away from them. They move along now.",
        ["add splits that are level with the floor and the ceiling in a corner"] = "A wall was drawn twice in one place where a split adds nothing to it. It is drawn once now.",
        ["mirror sectors"] = MirrorReason,
        ["mirror and turn by 180 degrees sectors"] = MirrorReason,
        ["mirror floors"] = MirrorReason,
        ["mirror and turn by 180 degrees floors"] = MirrorReason,
        ["mirror ceilings"] = MirrorReason,
        ["mirror and turn by 180 degrees ceilings"] = MirrorReason,
        ["mirror one room"] = MirrorReason,
        ["mirror and turn by 180 degrees one room"] = MirrorReason,
        ["mirror two rooms"] = MirrorReason,
        ["mirror and turn by 180 degrees two rooms"] = MirrorReason,
        ["enlarge a room"] = EnlargeReason,
        ["enlarge a room with walls"] = EnlargeReason
    };
}
