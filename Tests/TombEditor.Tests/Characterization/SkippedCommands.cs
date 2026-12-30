namespace TombEditor.Tests.Characterization;

/// <summary>Why a command has no golden: the kinds of reasons are the categories that the report counts.</summary>
public enum SkipCategory
{
    /// <summary>The command opens a dialog, a message box or a tool window, which a headless test cannot answer.</summary>
    Dialog,

    /// <summary>The command shows a file dialog, or reads or writes files, builds a level or changes the recent file list.</summary>
    FileSystem,

    /// <summary>The command starts another program.</summary>
    Process,

    /// <summary>The command writes the system clipboard, which belongs to the person who runs the tests.</summary>
    Clipboard,

    /// <summary>The result of the command is random (an unseeded <see cref="Random"/>), so no golden can hold it.</summary>
    Random,

    /// <summary>The command needs the main window of the application, the renderer, or a selection that the fixture cannot give.</summary>
    Shell,

    /// <summary>The command builds the view model of a dialog, which needs a service (localization, messages) that a headless run does not have, and then shows the dialog with DialogHost.Show.</summary>
    DialogService
}

/// <summary>
/// The commands that the characterization tests do not run, each with the reason. A test checks that every command of <see cref="CommandHandler"/> is
/// either here or covered by a case, so a new command needs a decision.
/// </summary>
public static class SkippedCommands
{
    private static readonly Dictionary<string, (SkipCategory Category, string Reason)> s_skipped = Create();

    /// <summary>Gets the skipped commands by name.</summary>
    public static IReadOnlyDictionary<string, (SkipCategory Category, string Reason)> All => s_skipped;

    private static Dictionary<string, (SkipCategory, string)> Create()
    {
        var skipped = new Dictionary<string, (SkipCategory, string)>(StringComparer.OrdinalIgnoreCase);

        void Skip(SkipCategory category, string reason, params string[] names)
        {
            foreach (string name in names)
                skipped.Add(name, (category, reason));
        }

        Skip(SkipCategory.Dialog, "opens the trigger dialog", "AddTrigger", "AddTriggerWithBookmark");
        Skip(SkipCategory.Dialog, "opens the rename, properties or color dialog of the selected object", "RenameObject", "EditObject", "EditObjectColor");
        Skip(SkipCategory.Dialog, "opens the room name input box", "EditRoomName");
        Skip(SkipCategory.Dialog, "asks for a confirmation in a message box before it deletes", "DeleteMissingObjects", "DeleteAllObjects", "DeleteAllTriggers", "DeleteAllLights");
        Skip(SkipCategory.Dialog, "opens a tool or dialog window of the main window", "Search", "ApplyRoomProperties", "EditAnimationRanges", "SearchTextures",
            "EditLevelSettings", "EditOptions", "EditVolumeEventSets", "EditGlobalEventSets", "SearchAndReplaceObjects", "EditAmbientLight");
        Skip(SkipCategory.Dialog, "opens a dialog that asks for a color, or warns that the rooms overlap", "MergeRoomsHorizontally", "SetStaticMeshesColor", "AddBoxVolumeInSelectedArea");
        Skip(SkipCategory.Shell, "needs the main window of the application to pop a document out", "PopOut2DMap", "PopOut3DView");
        Skip(SkipCategory.DialogService, "builds the view model of a dialog (the transform, the crop area, the texture remap, the keyboard layout, the tags) or the command of the level check, which need the localization or message service that a headless run lacks, and then shows it with DialogHost.Show",
            "EditObjectTransform", "CropRoom", "RemapTexture", "EditKeyboardLayout", "SelectRoomsByTags", "CheckLevel");
        Skip(SkipCategory.Dialog, "asks for a confirmation in a message box before it removes the files", "RemoveWads", "RemoveTextures", "UnloadTextures");

        Skip(SkipCategory.FileSystem, "shows a file dialog or opens, saves or imports a level", "OpenLevel", "SaveLevel", "SaveLevelAs", "ImportPrj", "ConvertLevelToTombEngine");
        Skip(SkipCategory.FileSystem, "builds the level and may start the game", "BuildLevel", "BuildAndPlay", "BuildAndPlayPreview");
        Skip(SkipCategory.FileSystem, "shows a file dialog", "ExportRooms", "ImportRooms", "AddWad", "AddTexture");
        Skip(SkipCategory.FileSystem, "reloads the files of the level from disk", "ReloadWads", "ReloadSounds", "ReloadTextures");
        Skip(SkipCategory.FileSystem, "writes a PNG file next to the texture", "ConvertTexturesToPNG");

        Skip(SkipCategory.Process, "starts another program of the suite", "StartWadTool", "StartSoundTool");

        Skip(SkipCategory.Clipboard, "writes or reads the system clipboard", "Cut", "Copy", "Paste", "PasteTextures", "GetObjectStatistics", "AssignAndClipboardScriptId");

        Skip(SkipCategory.Random, "uses an unseeded Random, so no golden can hold its result; RandomCommandTests checks its invariants", "SmoothRandomFloorUp", "SmoothRandomFloorDown", "SmoothRandomCeilingUp", "SmoothRandomCeilingDown",
            "SharpRandomFloorUp", "SharpRandomFloorDown", "SharpRandomCeilingUp", "SharpRandomCeilingDown");

        return skipped;
    }
}
