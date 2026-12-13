#nullable enable

namespace TombEditor;

/// <summary>
/// Undoes a change of the level settings: it applies the settings of a snapshot that was captured before the change and puts back the
/// faces and imported geometry models that applying the new settings destroyed. The redo instance holds the state at the moment of the
/// undo, including what the undo destroys.
/// </summary>
public class LevelSettingsUndoInstance : EditorUndoRedoInstance
{
    private readonly LevelSettingsSnapshot _snapshot;

    public LevelSettingsUndoInstance(EditorUndoManager parent, LevelSettingsSnapshot snapshot) : base(parent, null)
    {
        _snapshot = snapshot;

        UndoAction = () => _snapshot.Restore(Parent.Editor);

        RedoInstance = () =>
        {
            var level = Parent.Editor.Level;

            // The redo state must be captured against the settings that the undo is about to apply.
            _snapshot.PrepareTarget(level);

            return new LevelSettingsUndoInstance(Parent, LevelSettingsSnapshot.Capture(level, _snapshot.Settings));
        };
    }
}
