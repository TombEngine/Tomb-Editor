#nullable enable

namespace TombEditor.Undo;

/// <summary>What an entry of the history of a level is (<see cref="LevelChangeLog"/>).</summary>
public enum LevelHistoryEntryKind
{
    /// <summary>An undo step.</summary>
    Step,

    /// <summary>A change that no undo step records, so Undo cannot take it back.</summary>
    Change,

    /// <summary>A save of the level.</summary>
    Save
}
