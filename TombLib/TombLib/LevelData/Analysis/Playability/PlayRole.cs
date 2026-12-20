#nullable enable

using System;
using TombLib.LevelData.Analysis.Placeables;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>What a moveable is for when the level is played through.</summary>
public enum PlayRole
{
    /// <summary>Nothing that the playability check follows.</summary>
    None,

    /// <summary>A pickup that is no key or puzzle item: ammunition, a medipack, a weapon.</summary>
    Pickup,

    /// <summary>A key, or a piece of one.</summary>
    KeyItem,

    /// <summary>A puzzle item, or a piece of one.</summary>
    PuzzleItem,

    /// <summary>A key hole, which takes a key.</summary>
    KeyHole,

    /// <summary>A puzzle hole, which takes a puzzle item.</summary>
    PuzzleHole,

    /// <summary>A switch.</summary>
    Switch,

    /// <summary>A door that stands closed in the doorway until a trigger opens it.</summary>
    Door,

    /// <summary>A door that Lara opens herself: a push, pull, kick, double or underwater door.</summary>
    InteractiveDoor
}

/// <summary>Tells what a moveable is for when the level is played through, from the catalogs (<see cref="PlaceableCategories"/> and <see cref="QuestItem"/>).</summary>
/// <remarks>
/// A door is an object of the door family that the engines close into the sector in front of it (<c>Door_Initialise</c> in TRX <c>game/objects/general/door.c</c>,
/// <c>InitializeDoor</c> in TombEngine <c>Objects/Generic/Doors/generic_doors.cpp</c>). Trapdoors lie in the floor or the ceiling and close no doorway, so they are none here. Push, pull,
/// kick, double and underwater doors close their doorway too, but Lara opens them herself (<c>M_PushPullKickCollision</c>, <c>M_DoubleDoorsCollision</c> and <c>M_UWDoorCollision</c> in
/// TRX <c>game/objects/general/door_interactive.c</c>).
/// </remarks>
public static class PlayRoles
{
    private static readonly string[] s_interactiveDoors = ["PUSHPULL_DOOR", "KICK_DOOR", "DOUBLE_DOORS", "UNDERWATER_DOOR"];

    /// <summary>Tells what a moveable is for.</summary>
    /// <param name="version">The game version of the level.</param>
    /// <param name="id">The slot id of the moveable.</param>
    /// <returns>The role.</returns>
    public static PlayRole Of(TRVersion.Game version, uint id)
    {
        PlaceableCategory category = PlaceableCategories.OfMoveable(version, id);

        if (QuestItem.Of(version, id) is { } quest)
        {
            return (quest.Family, quest.Role) switch
            {
                (QuestFamily.Key, QuestRole.Item or QuestRole.Piece) => PlayRole.KeyItem,
                (QuestFamily.Puzzle, QuestRole.Item or QuestRole.Piece) => PlayRole.PuzzleItem,
                (QuestFamily.Key, QuestRole.Hole) => PlayRole.KeyHole,
                (QuestFamily.Puzzle, QuestRole.Hole) => PlayRole.PuzzleHole,
                _ => PlayRole.None
            };
        }

        return category switch
        {
            PlaceableCategory.Pickup => PlayRole.Pickup,
            PlaceableCategory.KeyItem => PlayRole.KeyItem,
            PlaceableCategory.PuzzleItem => PlayRole.PuzzleItem,
            PlaceableCategory.KeyHole => PlayRole.KeyHole,
            PlaceableCategory.PuzzleHole => IsFilledHole(version, id) ? PlayRole.None : PlayRole.PuzzleHole,
            PlaceableCategory.Switch => PlayRole.Switch,
            PlaceableCategory.Door => DoorRole(SlotName(version, id)),
            _ => PlayRole.None
        };
    }

    /// <summary>Gets the name that the catalogs give a moveable: its Tomb Engine slot, or its own name when the catalog maps it to none.</summary>
    /// <param name="version">The game version of the level.</param>
    /// <param name="id">The slot id of the moveable.</param>
    /// <returns>The name.</returns>
    public static string SlotName(TRVersion.Game version, uint id)
        => PlaceableCategories.TombEngineSlotOf(version, id) ?? TrCatalog.GetMoveableName(version.Native(), id);

    private static PlayRole DoorRole(string name)
    {
        string upper = name.ToUpperInvariant();

        if (upper.Contains("TRAPDOOR", StringComparison.Ordinal))
            return PlayRole.None;

        foreach (string family in s_interactiveDoors)
        {
            if (upper.Contains(family, StringComparison.Ordinal))
                return PlayRole.InteractiveDoor;
        }

        return PlayRole.Door;
    }

    private static bool IsFilledHole(TRVersion.Game version, uint id)
        => SlotName(version, id).ToUpperInvariant().Contains("DONE", StringComparison.Ordinal);
}
