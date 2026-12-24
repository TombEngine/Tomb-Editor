#nullable enable

using System.Collections.Generic;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// Undo and redo for a change of the colors of the palette of the level, which a snapshot of the level settings leaves out (<see cref="LevelSettingsSnapshot"/>).
/// </summary>
public sealed class PaletteUndoInstance : EditorUndoRedoInstance
{
    /// <summary>Holds the colors that the palette of the level has now. Create it before the palette changes.</summary>
    /// <param name="parent">The undo history of the level.</param>
    public PaletteUndoInstance(EditorUndoManager parent) : base(parent, null)
    {
        List<ColorC> colors = [.. parent.Level.Settings.Palette];

        UndoAction = () =>
        {
            Parent.Level.Settings.Palette = [.. colors];
            Parent.Document.MarkChanged();
            Parent.Changes.RaiseEvent(new Editor.PaletteChangedEvent());
        };

        RedoInstance = () => new PaletteUndoInstance(Parent);
    }
}
