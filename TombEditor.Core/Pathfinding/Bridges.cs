using TombLib.LevelData;
using TombLib.LevelData.Triggers;

namespace TombEditor.Pathfinding;

/// <summary>The flat, tilted and custom bridges of a level, which carry an enemy.</summary>
internal static class Bridges
{
    /// <summary>Tells whether a moveable is a bridge.</summary>
    /// <param name="version">The game version of the level; a moveable that was just deleted has no room to ask.</param>
    /// <param name="moveable">The moveable.</param>
    /// <returns><see langword="true"/> when its slot is one of a bridge.</returns>
    public static bool IsBridge(TRVersion.Game version, MoveableInstance moveable)
        => TriggerTypeDefaults.OfMoveable(version, moveable.WadObjectId.TypeId) == TriggerType.Dummy;
}
