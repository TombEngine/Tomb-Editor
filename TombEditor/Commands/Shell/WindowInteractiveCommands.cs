#nullable enable

using NLog;
using System;
using TombEditor.Settings;
using TombEditor.Shell;
using TombLib.Workbench.Settings;

namespace TombEditor.Commands.Shell;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.Windows"/>: their entries in the command table (<see cref="AddTo"/>) and the bodies that are more than one call. Every caller of an interactive id (the
/// menu, the keys, the host) runs the body of its entry, so every path runs the same code.
/// </summary>
/// <remarks>
/// The tool window toggles and the layout switches are requests to the main window (<see cref="IShellCommands"/>); the flyby timeline and the statistics
/// bar are parts of the current layout, which the settings keep; the pop-outs ask the main window directly.
/// </remarks>
/// <param name="settings">The settings of the editor.</param>
/// <param name="announcer">Tells the views that the settings changed.</param>
/// <param name="shell">The requests to the main window.</param>
internal sealed class WindowInteractiveCommands(ISettings settings, ISettingsAnnouncer announcer, IShellCommands shell)
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Windows"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show: one layout switch for each saved
    /// layout (<see cref="UiStateSettings.MaxSavedLayouts"/>) ends the block.
    /// </summary>
    /// <param name="commands">The command table.</param>
    public static void AddTo(InteractiveCommandTable commands)
    {
        InteractiveCommandTable<WindowInteractiveCommands> table = commands.For<WindowInteractiveCommands>();

        table.Add("ShowFlybyTimeline", "Flyby timeline", CommandType.Windows, static (windows, _) => windows.ChangeLayout(static layout => layout with { ShowFlybyTimeline = !layout.ShowFlybyTimeline }));
        table.Add("PopOut2DMap", "Pop out 2D map", CommandType.Windows, static _ => PopOutEditorDocument("view2D"));
        table.Add("PopOut3DView", "Pop out 3D view", CommandType.Windows, static _ => PopOutEditorDocument("view3D"));
        table.Add("ShowTriggerList", "Show trigger list", CommandType.Windows, static (windows, _) => windows.ToggleToolWindow("TriggerList"));
        table.Add("ShowRoomOptions", "Show room options", CommandType.Windows, static (windows, _) => windows.ToggleToolWindow("RoomOptions"));
        table.Add("ShowItemBrowser", "Show item browser", CommandType.Windows, static (windows, _) => windows.ToggleToolWindow("ItemBrowser"));
        table.Add("ShowImportedGeometryBrowser", "Show imported geometry browser", CommandType.Windows, static (windows, _) => windows.ToggleToolWindow("ImportedGeometryBrowser"));
        table.Add("ShowContentBrowser", "Show content browser", CommandType.Windows, static (windows, _) => windows.ToggleToolWindow("ContentBrowser"));
        table.Add("ShowSectorOptions", "Show sector options", CommandType.Windows, static (windows, _) => windows.ToggleToolWindow("SectorOptions"));
        table.Add("ShowLighting", "Show lighting", CommandType.Windows, static (windows, _) => windows.ToggleToolWindow("Lighting"));
        table.Add("ShowPalette", "Show palette", CommandType.Windows, static (windows, _) => windows.ToggleToolWindow("Palette"));
        table.Add("ShowTexturePanel", "Show texture panel", CommandType.Windows, static (windows, _) => windows.ToggleToolWindow("TexturePanel"));
        table.Add("ShowObjectList", "Show object list", CommandType.Windows, static (windows, _) => windows.ToggleToolWindow("ObjectList"));
        table.Add("ShowToolPalette", "Show tool palette", CommandType.Windows, static (windows, _) => windows.ToggleToolWindow("ToolPalette"));
        table.Add("ShowItemProperties", "Show item properties", CommandType.Windows, static (windows, _) => windows.ToggleToolWindow("ItemProperties"));
        table.Add("ShowLevelProblems", "Show level problems", CommandType.Windows, static (windows, _) => windows.ToggleToolWindow("LevelProblems"));
        table.Add("ShowStatistics", "Statistics display", CommandType.Windows, static (windows, _) => windows.ChangeLayout(static layout => layout with { ShowStats = !layout.ShowStats }));

        for (int i = 0; i < UiStateSettings.MaxSavedLayouts; i++)
        {
            int currentLayoutIndex = i;
            int visibleLayoutIndex = i + 1;
            table.Add("SwitchLayout" + visibleLayoutIndex, "Switch to layout " + visibleLayoutIndex, CommandType.Windows, (windows, _) => windows.SwitchLayout(currentLayoutIndex));
        }
    }

    // Shows a tool window that is hidden, or hides one that is shown.
    private void ToggleToolWindow(string name)
        => shell.ToggleToolWindow(name);

    private void SwitchLayout(int layoutIndex)
        => shell.SwitchLayout(layoutIndex);

    /// <summary>Changes the current layout of the main window and tells the views that the configuration changed.</summary>
    /// <param name="change">Makes the new layout from the current one.</param>
    private void ChangeLayout(Func<LayoutState, LayoutState> change)
    {
        _ = settings.SetAsync(UiStateSettings.CurrentLayout, change(settings.Get(UiStateSettings.CurrentLayout)));
        announcer.AnnounceApplied();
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
