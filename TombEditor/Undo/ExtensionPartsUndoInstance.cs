#nullable enable

using TombLib.IO;

namespace TombEditor;

/// <summary>
/// Undo and redo for a change of what the extensions keep in the level file.
/// </summary>
public sealed class ExtensionPartsUndoInstance : EditorUndoRedoInstance
{
    /// <summary>Holds what the extensions keep in the level now. Create it before that changes.</summary>
    /// <param name="parent">The undo history of the level.</param>
    public ExtensionPartsUndoInstance(EditorUndoManager parent) : base(parent, null)
    {
        ExtensionParts parts = parent.Level.ExtensionParts;

        UndoAction = () =>
        {
            Parent.Level.ExtensionParts = parts;
            Parent.Document.MarkChanged();
        };

        RedoInstance = () => new ExtensionPartsUndoInstance(Parent);
    }
}
