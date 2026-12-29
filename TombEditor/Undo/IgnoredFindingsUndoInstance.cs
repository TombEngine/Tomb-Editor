#nullable enable

using System.Linq;
using TombEditor.LevelProblems;

namespace TombEditor;

/// <summary>Undo and redo for a change of the messages of the level checks that are ignored, which a snapshot of the level settings leaves out (<see cref="LevelSettingsSnapshot"/>).</summary>
internal sealed class IgnoredFindingsUndoInstance : EditorUndoRedoInstance
{
    /// <summary>Holds what is ignored now. Create it before that changes.</summary>
    /// <param name="parent">The undo history of the level.</param>
    /// <param name="problems">The problems of the level, through which the messages are ignored.</param>
    /// <param name="change">The change, whose rooms are the ones that the step is about.</param>
    public IgnoredFindingsUndoInstance(EditorUndoManager parent, ILevelProblemList problems, IgnoredFindingsState change) : base(parent, null)
    {
        var before = new IgnoredFindingsState(parent.Level.Settings.IgnoredFindings, change.Rooms.Keys.ToDictionary(static room => room, static room => room.IgnoredFindings));

        Valid = () => before.Rooms.Keys.All(static room => room.ExistsInLevel);
        UndoAction = () => problems.SetIgnored(before);
        RedoInstance = () => new IgnoredFindingsUndoInstance(Parent, problems, before);
    }
}
