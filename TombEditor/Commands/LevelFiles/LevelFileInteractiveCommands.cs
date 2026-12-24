#nullable enable

using Nickelony.Toolkit.MessageBox;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF;

namespace TombEditor.Commands.LevelFiles;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.File"/>: their entries in the command table (<see cref="AddTo"/>) and the body of New level. The Level files group claims them
/// (<see cref="LevelFilesCommandContributor"/>), but for the three build commands, which the Level build group claims (<see cref="LevelBuild.LevelBuildCommandContributor"/>).
/// </summary>
/// <remarks>
/// The commands ask the user in the middle of their work (a question about unsaved changes, a file dialog, the build window), so a command whose whole body is one call of
/// <see cref="EditorActions"/> has no method here: its entry makes that call. After their dialogs, New, Open and Save run the same steps as the cores of the Level files group
/// (<see cref="LevelFileServices"/>).
/// </remarks>
internal static class LevelFileInteractiveCommands
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.File"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="table">The command table.</param>
    public static void AddTo(InteractiveCommandTable table)
    {
        table.Add("NewLevel", "New level", CommandType.File, NewLevel);
        table.Add("OpenLevel", "Open existing level...", CommandType.File, args => EditorActions.OpenLevel(args.Window));
        table.Add("SaveLevel", "Save level", CommandType.File, args => EditorActions.SaveLevel(args.Window, false));
        table.Add("SaveLevelAs", "Save level as...", CommandType.File, args => EditorActions.SaveLevel(args.Window, true));
        table.Add("ImportPrj", "Import TRLE level...", CommandType.File, args => EditorActions.OpenLevelPrj(args.Window));
        table.Add("ConvertLevelToTombEngine", "Convert level to TombEngine...", CommandType.File, args => EditorActions.ConvertLevelToTombEngine(args.Window));
        table.Add("BuildLevel", "Build level", CommandType.File, args => EditorActions.BuildLevel(false, args.Window));
        table.Add("BuildAndPlay", "Build level and play", CommandType.File, args => EditorActions.BuildLevelAndPlay(args.Window));
        table.Add("BuildAndPlayPreview", "Build level and play in preview mode", CommandType.File, args => EditorActions.BuildLevelAndPlay(args.Window, true));
    }

    /// <summary>Replaces the level with a new level of the default game version of the settings, after the question about the unsaved changes of the level.</summary>
    /// <param name="args">The arguments of the command.</param>
    private static void NewLevel(CommandArgs args)
    {
        if (!EditorActions.ContinueOnFileDrop(args.Window, "New level"))
            return;

        LevelFileServices.For(args.Editor).CreateLevel(args.Editor.Settings.Get(GeneralSettings.DefaultGameVersion));
    }

    /// <summary>Makes a level that Open of the menu has read the level of the editor, and shows the user what was wrong with its file and what was repaired in it.</summary>
    /// <param name="owner">The window that the dialog belongs to.</param>
    /// <param name="editor">The editor.</param>
    /// <param name="level">The level.</param>
    /// <param name="path">The full path of the file that it was read from.</param>
    public static void InstallOpened(IWindowOwner owner, Editor editor, Level level, string path)
    {
        foreach (string warning in LevelFileServices.For(editor).Install(level, path))
            editor.SendMessage(warning, PopupType.Warning);

        // The list of sectors is longer than a popup can hold.
        if (level.RepairMessage is { } repair)
            UserDialogs.Show(owner, repair, "Open level", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
