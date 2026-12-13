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

        // The redo state must be captured before the undo changes anything.
        RedoInstance = () => new LevelSettingsUndoInstance(Parent, _snapshot.CaptureRedo(Parent.Editor.Level));
    }
}
