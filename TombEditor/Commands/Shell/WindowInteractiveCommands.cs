#nullable enable

using NLog;
using System;
using TombEditor.Settings;

namespace TombEditor.Commands.Shell;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.Windows"/>: their entries in the command table (<see cref="AddTo"/>) and the bodies that are more than one call. Every caller of an interactive id (the
/// menu, the keys, the host) runs the body of its entry, so every path runs the same code.
/// </summary>
/// <remarks>
/// The tool window toggles and the layout switches are requests of the editor to the main window (<c>IShellCommands</c>), which raise their legacy events first; the flyby timeline and the statistics
/// bar are parts of the current layout, which the settings keep; the pop-outs ask the main window directly.
/// </remarks>
internal static class WindowInteractiveCommands
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Windows"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show: one layout switch for each saved
    /// layout (<see cref="UiStateSettings.MaxSavedLayouts"/>) ends the block.
    /// </summary>
    /// <param name="table">The command table.</param>
    public static void AddTo(InteractiveCommandTable table)
    {
        table.Add("ShowFlybyTimeline", "Flyby timeline", CommandType.Windows, args => ChangeLayout(args.Editor, static layout => layout with { ShowFlybyTimeline = !layout.ShowFlybyTimeline }));
        table.Add("PopOut2DMap", "Pop out 2D map", CommandType.Windows, args => PopOutEditorDocument("view2D"));
        table.Add("PopOut3DView", "Pop out 3D view", CommandType.Windows, args => PopOutEditorDocument("view3D"));
        table.Add("ShowTriggerList", "Show trigger list", CommandType.Windows, args => args.Editor.ToggleToolWindow("TriggerList"));
        table.Add("ShowRoomOptions", "Show room options", CommandType.Windows, args => args.Editor.ToggleToolWindow("RoomOptions"));
        table.Add("ShowItemBrowser", "Show item browser", CommandType.Windows, args => args.Editor.ToggleToolWindow("ItemBrowser"));
        table.Add("ShowImportedGeometryBrowser", "Show imported geometry browser", CommandType.Windows, args => args.Editor.ToggleToolWindow("ImportedGeometryBrowser"));
        table.Add("ShowContentBrowser", "Show content browser", CommandType.Windows, args => args.Editor.ToggleToolWindow("ContentBrowser"));
        table.Add("ShowSectorOptions", "Show sector options", CommandType.Windows, args => args.Editor.ToggleToolWindow("SectorOptions"));
        table.Add("ShowLighting", "Show lighting", CommandType.Windows, args => args.Editor.ToggleToolWindow("Lighting"));
        table.Add("ShowPalette", "Show palette", CommandType.Windows, args => args.Editor.ToggleToolWindow("Palette"));
        table.Add("ShowTexturePanel", "Show texture panel", CommandType.Windows, args => args.Editor.ToggleToolWindow("TexturePanel"));
        table.Add("ShowObjectList", "Show object list", CommandType.Windows, args => args.Editor.ToggleToolWindow("ObjectList"));
        table.Add("ShowToolPalette", "Show tool palette", CommandType.Windows, args => args.Editor.ToggleToolWindow("ToolPalette"));
        table.Add("ShowItemProperties", "Show item properties", CommandType.Windows, args => args.Editor.ToggleToolWindow("ItemProperties"));
        table.Add("ShowStatistics", "Statistics display", CommandType.Windows, args => ChangeLayout(args.Editor, static layout => layout with { ShowStats = !layout.ShowStats }));

        for (int i = 0; i < UiStateSettings.MaxSavedLayouts; i++)
        {
            int currentLayoutIndex = i;
            int visibleLayoutIndex = i + 1;
            table.Add("SwitchLayout" + visibleLayoutIndex, "Switch to layout " + visibleLayoutIndex, CommandType.Windows, args => args.Editor.SwitchLayout(currentLayoutIndex));
        }
    }

    /// <summary>Changes the current layout of the main window and tells the views that the configuration changed.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="change">Makes the new layout from the current one.</param>
    private static void ChangeLayout(Editor editor, Func<LayoutState, LayoutState> change)
    {
        _ = editor.Settings.SetAsync(UiStateSettings.CurrentLayout, change(editor.Settings.Get(UiStateSettings.CurrentLayout)));
        editor.ConfigurationChange();
    }

    /// <summary>Pops a document of the main window (the 2D map or the 3D view) out into a window of its own; without a main window it logs a warning and does nothing.</summary>
    /// <param name="contentId">The id of the document.</param>
    private static void PopOutEditorDocument(string contentId)
    {
        if (System.Windows.Application.Current.MainWindow is not MainWindow mainWindow)
        {
            s_logger.Warn("Cannot pop out '{0}': the main window is not available.", contentId);
            return;
        }

        mainWindow.PopOutEditorDocument(contentId);
    }
}
