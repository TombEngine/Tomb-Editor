#nullable enable

using System.Windows;
using System.Windows.Input;
using WadTool.Features.Dialogs.AnimEditor;

namespace WadTool.Features.DockableViews.AnimationEditor;

/// <summary>Shared behavior of the Animation Editor dockable panels.</summary>
internal static class PanelHelper
{
    /// <summary>Ends the undo step of an edit when the keyboard leaves the field or Enter takes over the value, so the next edit in the panel is a step of its own.</summary>
    /// <param name="panel">The panel. Its fields take over their values before the edit ends.</param>
    public static void EndEditsWithTheirField(FrameworkElement panel)
    {
        panel.AddHandler(Keyboard.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, _) => EndEdit(panel)), true);
        panel.AddHandler(Keyboard.KeyDownEvent, new KeyEventHandler((_, e) =>
        {
            if (e.Key == Key.Enter)
                EndEdit(panel);
        }), true);
    }

    private static void EndEdit(FrameworkElement panel)
        => (panel.DataContext as AnimationEditorWindowViewModel)?.ResetUndoCoalescing();
}
