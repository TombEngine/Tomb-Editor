#nullable enable

using TombEditor.Settings;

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
}
