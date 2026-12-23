#nullable enable

using TombEditor.Commands.View;
using TombEditor.Modes;
using TombEditor.Settings;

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
internal static class GeneralInteractiveCommands
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.General"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="table">The command table.</param>
    public static void AddTo(InteractiveCommandTable table)
    {
        table.Add("CancelAnyAction", "Cancel any action", CommandType.General, args => CancelAnyAction(args.Editor));
        table.Add("Switch2DMode", "Switch to 2D map", CommandType.General, args => args.Editor.Mode = EditorMode.Map2D);
        table.Add("SwitchGeometryMode", "Switch to Geometry mode", CommandType.General, args => args.Editor.Mode = EditorMode.Geometry);
        table.Add("SwitchFaceEditMode", "Switch to Face Edit mode", CommandType.General, args => args.Editor.Mode = EditorMode.FaceEdit);
        table.Add("SwitchLightingMode", "Switch to Lighting mode", CommandType.General, args => args.Editor.Mode = EditorMode.Lighting);
        table.Add("SwitchObjectPlacementMode", "Switch to Object Placement mode", CommandType.General, args => args.Editor.Mode = EditorMode.ObjectPlacement);
        table.Add("Redo", "Redo", CommandType.General, args => args.Editor.UndoManager.Redo());
        table.Add("Undo", "Undo", CommandType.General, args => args.Editor.UndoManager.Undo());
        table.Add("SwitchTool1", "Switch tool 1", CommandType.General, args => SwitchTool(args.Editor, 0));
        table.Add("SwitchTool2", "Switch tool 2", CommandType.General, args => SwitchTool(args.Editor, 1));
        table.Add("SwitchTool3", "Switch tool 3", CommandType.General, args => SwitchTool(args.Editor, 2));
        table.Add("SwitchTool4", "Switch tool 4", CommandType.General, args => SwitchTool(args.Editor, 3));
        table.Add("SwitchTool5", "Switch tool 5", CommandType.General, args => SwitchTool(args.Editor, 4));
        table.Add("SwitchTool6", "Switch tool 6", CommandType.General, args => SwitchTool(args.Editor, 5));
        table.Add("SwitchTool7", "Switch tool 7", CommandType.General, args => SwitchTool(args.Editor, 6));
        table.Add("SwitchTool8", "Switch tool 8", CommandType.General, args => SwitchTool(args.Editor, 7));
        table.Add("SwitchTool9", "Switch tool 9", CommandType.General, args => SwitchTool(args.Editor, 8));
        table.Add("SwitchTool10", "Switch tool 10", CommandType.General, args => SwitchTool(args.Editor, 9));
        table.Add("SwitchTool11", "Switch tool 11", CommandType.General, args => SwitchTool(args.Editor, 10));
        table.Add("SwitchTool12", "Switch tool 12", CommandType.General, args => SwitchTool(args.Editor, 11));
        table.Add("SwitchTool13", "Switch tool 13", CommandType.General, args => SwitchTool(args.Editor, 12));
        table.Add("SwitchTool14", "Switch tool 14", CommandType.General, args => SwitchTool(args.Editor, 13));
        table.Add("QuitEditor", "Quit editor", CommandType.General, args => args.Editor.Quit());
        table.Add("SamplePaletteFromTextures", "Sample palette from textures", CommandType.General, args => SettingToggle.Toggle(args.Editor, UiStateSettings.PaletteTextureSamplingMode));
        table.Add("ResetPalette", "Reset palette to defaults", CommandType.General, args => args.Editor.RaiseEvent(new Editor.ResetPaletteEvent()));
        table.Add("ToggleFlyMode", "Toggle fly mode", CommandType.General, args => ViewInteractiveCommands.ToggleFlyMode(args.Editor));
        table.Add("InPlaceSearchRooms", "Room in-place search", CommandType.General, args => args.Editor.ActivateDefaultControl("RoomOptions"));
        table.Add("InPlaceSearchItems", "Item in-place search", CommandType.General, args => args.Editor.ActivateDefaultControl("ItemBrowser"));
        table.Add("InPlaceSearchTextures", "Texture in-place search", CommandType.General, args => args.Editor.ActivateDefaultControl("TexturePanel"));
        table.Add("InPlaceSearchImportedGeometry", "Imported geometry in-place search", CommandType.General, args => args.Editor.ActivateDefaultControl("ImportedGeometryBrowser"));
        table.Add(CommandPaletteCommand.Name, "Command palette...", CommandType.General, args => args.Editor.RequestCommandPalette());
        table.Add("IncreaseStepHeight", "Increase step height", CommandType.General, args => ChangeStepHeight(args.Editor, increase: true));
        table.Add("DecreaseStepHeight", "Decrease step height", CommandType.General, args => ChangeStepHeight(args.Editor, increase: false));
        table.Add("HighlightSplit1", "Highlight split 1", CommandType.General, args => args.Editor.HighlightedSplit = 1);
        table.Add("HighlightSplit2", "Highlight split 2", CommandType.General, args => args.Editor.HighlightedSplit = 2);
        table.Add("HighlightSplit3", "Highlight split 3", CommandType.General, args => args.Editor.HighlightedSplit = 3);
        table.Add("HighlightSplit4", "Highlight split 4", CommandType.General, args => args.Editor.HighlightedSplit = 4);
        table.Add("HighlightSplit5", "Highlight split 5", CommandType.General, args => args.Editor.HighlightedSplit = 5);
        table.Add("HighlightSplit6", "Highlight split 6", CommandType.General, args => args.Editor.HighlightedSplit = 6);
        table.Add("HighlightSplit7", "Highlight split 7", CommandType.General, args => args.Editor.HighlightedSplit = 7);
        table.Add("HighlightSplit8", "Highlight split 8", CommandType.General, args => args.Editor.HighlightedSplit = 8);
        table.Add("HighlightSplit9", "Highlight split 9", CommandType.General, args => args.Editor.HighlightedSplit = 9);
    }

    /// <summary>
    /// Ends the action that the user performs; with none under way, drops the selected sectors and the selected object, keeps only the selected room among the selected rooms and ends the
    /// highlighted split.
    /// </summary>
    /// <param name="editor">The editor.</param>
    private static void CancelAnyAction(Editor editor)
    {
        if (editor.Action is not null)
        {
            editor.Action = null;
        }
        else
        {
            editor.SelectedSectors = SectorSelection.None;
            editor.SelectedObject = null;
            editor.SelectedRooms = new[] { editor.SelectedRoom };
            editor.HighlightedSplit = 0;
        }
    }

    /// <summary>
    /// Selects the tool at a place of the tool palette of the mode (<see cref="ToolOrder"/>), with the grid size and the texture fixer of the selected tool; a place that selects nothing in the
    /// mode, and any place on the 2D map, changes nothing.
    /// </summary>
    /// <param name="editor">The editor.</param>
    /// <param name="position">The place in the palette, from 0 for the first.</param>
    private static void SwitchTool(Editor editor, int position)
    {
        if (ToolOrder.ToolAt(editor.Mode, editor.Tool, position) is { } tool)
            editor.Tool = tool;
    }

    /// <summary>
    /// Moves the step height one step up (32, 64, 128, 256 units) or down, and tells the views the step height before and after.
    /// </summary>
    /// <param name="editor">The editor.</param>
    /// <param name="increase"><see langword="true"/> for the next step up; <see langword="false"/> for the next step down.</param>
    private static void ChangeStepHeight(Editor editor, bool increase)
    {
        int previous = editor.Settings.Get(GeneralSettings.StepHeight);
        int next = increase ? StepUp(previous) : StepDown(previous);

        _ = editor.Settings.SetAsync(GeneralSettings.StepHeight, next);

        editor.RaiseEvent(new Editor.StepHeightChangedEvent { Previous = previous, Current = editor.Settings.Get(GeneralSettings.StepHeight) });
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
