#nullable enable

using TombEditor.Commands.View;
using TombEditor.ExtensionHosting;
using TombEditor.Modes;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Shell;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Settings;

namespace TombEditor.Commands.Modes;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.General"/>: their entries in the command table (<see cref="AddTo"/>) and the bodies of the Modes group (<see cref="ModesCommandContributor"/>)
/// that are more than one call. Every caller of an interactive id (the menu, the toolbar, the keys, the host) runs the body of its entry, so every path runs the same code.
/// </summary>
/// <remarks>
/// The family is split among the groups that own what its commands do: the Modes group claims the switches of the mode, the tool, the highlighted split, the step height and the cancel of the
/// action; the View group the fly mode (<see cref="ViewInteractiveCommands.ToggleFlyMode"/>); the Shell group the quit, the palette panel, the in-place searches of the panels and the command
/// palette; and the undo contributor (<see cref="TombEditorUndoContributor"/>) the undo and the redo.
/// </remarks>
/// <param name="selection">The selection of the user.</param>
/// <param name="modes">The mode, the tool and the action of the editor.</param>
/// <param name="settings">The settings of the editor.</param>
/// <param name="announcer">Tells the views that the settings changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="shell">The requests to the main window.</param>
/// <param name="strokes">The strokes of the tools of extensions.</param>
internal sealed class GeneralInteractiveCommands(
    ISelectionService selection,
    IModeService modes,
    ISettings settings,
    ISettingsAnnouncer announcer,
    EditorUndoManager history,
    IShellCommands shell,
    ToolStrokes strokes)
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.General"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="commands">The command table.</param>
    public static void AddTo(InteractiveCommandTable commands)
    {
        InteractiveCommandTable<GeneralInteractiveCommands> table = commands.For<GeneralInteractiveCommands>();

        table.Add("CancelAnyAction", "Cancel any action", CommandType.General, static (general, _) => general.CancelAnyAction());
        table.Add("Switch2DMode", "Switch to 2D map", CommandType.General, static (general, _) => general.SwitchMode(EditorMode.Map2D));
        table.Add("SwitchGeometryMode", "Switch to Geometry mode", CommandType.General, static (general, _) => general.SwitchMode(EditorMode.Geometry));
        table.Add("SwitchFaceEditMode", "Switch to Face Edit mode", CommandType.General, static (general, _) => general.SwitchMode(EditorMode.FaceEdit));
        table.Add("SwitchLightingMode", "Switch to Lighting mode", CommandType.General, static (general, _) => general.SwitchMode(EditorMode.Lighting));
        table.Add("SwitchObjectPlacementMode", "Switch to Object Placement mode", CommandType.General, static (general, _) => general.SwitchMode(EditorMode.ObjectPlacement));
        table.Add("Redo", "Redo", CommandType.General, static (general, _) => general.Redo());
        table.Add("Undo", "Undo", CommandType.General, static (general, _) => general.Undo());
        table.Add("SwitchTool1", "Switch tool 1", CommandType.General, static (general, _) => general.SwitchTool(0));
        table.Add("SwitchTool2", "Switch tool 2", CommandType.General, static (general, _) => general.SwitchTool(1));
        table.Add("SwitchTool3", "Switch tool 3", CommandType.General, static (general, _) => general.SwitchTool(2));
        table.Add("SwitchTool4", "Switch tool 4", CommandType.General, static (general, _) => general.SwitchTool(3));
        table.Add("SwitchTool5", "Switch tool 5", CommandType.General, static (general, _) => general.SwitchTool(4));
        table.Add("SwitchTool6", "Switch tool 6", CommandType.General, static (general, _) => general.SwitchTool(5));
        table.Add("SwitchTool7", "Switch tool 7", CommandType.General, static (general, _) => general.SwitchTool(6));
        table.Add("SwitchTool8", "Switch tool 8", CommandType.General, static (general, _) => general.SwitchTool(7));
        table.Add("SwitchTool9", "Switch tool 9", CommandType.General, static (general, _) => general.SwitchTool(8));
        table.Add("SwitchTool10", "Switch tool 10", CommandType.General, static (general, _) => general.SwitchTool(9));
        table.Add("SwitchTool11", "Switch tool 11", CommandType.General, static (general, _) => general.SwitchTool(10));
        table.Add("SwitchTool12", "Switch tool 12", CommandType.General, static (general, _) => general.SwitchTool(11));
        table.Add("SwitchTool13", "Switch tool 13", CommandType.General, static (general, _) => general.SwitchTool(12));
        table.Add("SwitchTool14", "Switch tool 14", CommandType.General, static (general, _) => general.SwitchTool(13));
        table.Add("QuitEditor", "Quit editor", CommandType.General, static (general, _) => general.Quit());
        table.Add("SamplePaletteFromTextures", "Sample palette from textures", CommandType.General, static (general, _) => general.TogglePaletteSampling());
        table.Add("ResetPalette", "Reset palette to defaults", CommandType.General, static (general, _) => general.ResetPalette());
        table.Add("ToggleFlyMode", "Toggle fly mode", CommandType.General, static (ViewInteractiveCommands view, CommandArgs _) => view.ToggleFlyMode());
        table.Add("InPlaceSearchRooms", "Room in-place search", CommandType.General, static (general, _) => general.ActivateDefaultControl("RoomOptions"));
        table.Add("InPlaceSearchItems", "Item in-place search", CommandType.General, static (general, _) => general.ActivateDefaultControl("ItemBrowser"));
        table.Add("InPlaceSearchTextures", "Texture in-place search", CommandType.General, static (general, _) => general.ActivateDefaultControl("TexturePanel"));
        table.Add("InPlaceSearchImportedGeometry", "Imported geometry in-place search", CommandType.General, static (general, _) => general.ActivateDefaultControl("ImportedGeometryBrowser"));
        table.Add(CommandPaletteCommand.Name, "Command palette...", CommandType.General, static (general, _) => general.ShowCommandPalette());
        table.Add("IncreaseStepHeight", "Increase step height", CommandType.General, static (general, _) => general.ChangeStepHeight(increase: true));
        table.Add("DecreaseStepHeight", "Decrease step height", CommandType.General, static (general, _) => general.ChangeStepHeight(increase: false));
        table.Add("HighlightSplit1", "Highlight split 1", CommandType.General, static (general, _) => general.HighlightSplit(1));
        table.Add("HighlightSplit2", "Highlight split 2", CommandType.General, static (general, _) => general.HighlightSplit(2));
        table.Add("HighlightSplit3", "Highlight split 3", CommandType.General, static (general, _) => general.HighlightSplit(3));
        table.Add("HighlightSplit4", "Highlight split 4", CommandType.General, static (general, _) => general.HighlightSplit(4));
        table.Add("HighlightSplit5", "Highlight split 5", CommandType.General, static (general, _) => general.HighlightSplit(5));
        table.Add("HighlightSplit6", "Highlight split 6", CommandType.General, static (general, _) => general.HighlightSplit(6));
        table.Add("HighlightSplit7", "Highlight split 7", CommandType.General, static (general, _) => general.HighlightSplit(7));
        table.Add("HighlightSplit8", "Highlight split 8", CommandType.General, static (general, _) => general.HighlightSplit(8));
        table.Add("HighlightSplit9", "Highlight split 9", CommandType.General, static (general, _) => general.HighlightSplit(9));
    }

    private void SwitchMode(EditorMode mode)
        => modes.SwitchMode(mode);

    private void HighlightSplit(int split)
        => modes.HighlightSplit(split);

    private void Redo()
        => history.Redo();

    private void Undo()
        => history.Undo();

    private void TogglePaletteSampling()
        => SettingToggle.Toggle(settings, announcer, UiStateSettings.PaletteTextureSamplingMode);

    private CommandEnd Quit()
        => CommandEnd.FromWindow(shell.Quit());

    private void ResetPalette()
        => shell.ResetPalette();

    private void ActivateDefaultControl(string containerName)
        => shell.ActivateDefaultControl(containerName);

    private void ShowCommandPalette()
        => shell.ShowCommandPalette();

    /// <summary>
    /// Cancels the strokes of the tools of extensions that are not over; with none, ends the action that the user performs; with none under way, drops the selected sectors and the selected object, keeps only the selected room among the selected rooms and ends the
    /// highlighted split.
    /// </summary>
    private void CancelAnyAction()
    {
        if (strokes.CancelAll())
            return;

        if (modes.Action is not null)
        {
            modes.SetAction(null);
        }
        else
        {
            selection.SelectSectors(SectorSelection.None);
            selection.SelectObject(null);

            if (selection.Room is { } room)
                selection.SelectRooms([room]);

            modes.HighlightSplit(0);
        }
    }

    /// <summary>
    /// Selects the tool at a place of the tool palette of the mode (<see cref="ToolOrder"/>), with the grid size and the texture fixer of the selected tool; a place that selects nothing in the
    /// mode, and any place on the 2D map, changes nothing.
    /// </summary>
    /// <param name="position">The place in the palette, from 0 for the first.</param>
    private CommandEnd SwitchTool(int position)
    {
        if (ToolOrder.ToolAt(modes.Mode, modes.Tool, position) is not { } tool)
            return CommandEnd.NotPossible("The tool palette of this mode has no tool at this place.");

        modes.SelectTool(tool);

        return CommandEnd.Done;
    }

    /// <summary>
    /// Moves the step height one step up (32, 64, 128, 256 units) or down, and tells the views the step height before and after.
    /// </summary>
    /// <param name="increase"><see langword="true"/> for the next step up; <see langword="false"/> for the next step down.</param>
    private void ChangeStepHeight(bool increase)
    {
        int previous = settings.Get(GeneralSettings.StepHeight);
        int next = increase ? StepUp(previous) : StepDown(previous);

        _ = settings.SetAsync(GeneralSettings.StepHeight, next);

        announcer.AnnounceStepHeight(previous, settings.Get(GeneralSettings.StepHeight));
    }

    private static int StepUp(int height)
        => height switch
        {
            32 => 64,
            64 => 128,
            _ => 256
        };

    private static int StepDown(int height)
        => height switch
        {
            256 => 128,
            128 => 64,
            _ => 32
        };
}
