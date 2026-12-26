#nullable enable

using System.Windows;
using WadTool.Editors;
using WadTool.Features.Dialogs.AnimEditor;

namespace WadTool.Features.DockableViews.AnimationEditor;

/// <summary>Shared behavior of the Animation Editor dockable panels.</summary>
internal static class PanelHelper
{
    /// <summary>Ends the undo step of an edit when the keyboard leaves the field or Enter takes over the value, so the next edit in the panel is a step of its own.</summary>
    /// <param name="panel">The panel. Its fields take over their values before the edit ends.</param>
    public static void EndEditsWithTheirField(FrameworkElement panel)
        => EditorHistory.EndEditsWithTheirField(panel, () => (panel.DataContext as AnimationEditorWindowViewModel)?.ResetUndoCoalescing());
}
