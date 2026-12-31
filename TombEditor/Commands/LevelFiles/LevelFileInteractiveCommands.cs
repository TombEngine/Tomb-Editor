#nullable enable

using TombEditor.LevelBuild;
using TombEditor.LevelFiles;
using TombEditor.LevelProblems;

namespace TombEditor.Commands.LevelFiles;

/// <summary>
/// The entries of the type <see cref="CommandType.File"/> in the command table. The Level files group claims them (<see cref="LevelFilesCommandContributor"/>), but for those that build or check the level, which the Level build
/// group claims (<see cref="LevelBuild.LevelBuildCommandContributor"/>).
/// </summary>
/// <remarks>Most of the commands ask the user in the middle of their work, so their bodies are in <see cref="LevelFileDialogs"/> and <see cref="LevelBuildDialogs"/>. After the dialogs they run the same steps as the cores of the groups. The check goes on in the background (<see cref="LevelCheckCommand"/>).</remarks>
internal static class LevelFileInteractiveCommands
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.File"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="table">The command table.</param>
    public static void AddTo(InteractiveCommandTable table)
    {
        table.Add("NewLevel", "New level", CommandType.File, static (LevelFileDialogs files, CommandArgs args) => files.CreateNew(args.Window, args.Values.Engine));
        table.Add("OpenLevel", "Open existing level...", CommandType.File, static (LevelFileDialogs files, CommandArgs args) => files.Open(args.Window, args.Values.Path));
        table.Add("SaveLevel", "Save level", CommandType.File, static (LevelFileDialogs files, CommandArgs args) => files.Save(args.Window, false));
        table.Add("SaveLevelAs", "Save level as...", CommandType.File, static (LevelFileDialogs files, CommandArgs args) => files.SaveAs(args.Window, args.Values.Path, args.Values.Replace));
        table.Add("ImportPrj", "Import TRLE level...", CommandType.File, static (LevelFileDialogs files, CommandArgs args) => files.Import(args.Window, args.Values));
        table.Add("ConvertLevelToTombEngine", "Convert level to TombEngine...", CommandType.File, static (LevelFileDialogs files, CommandArgs args) => files.ConvertToTombEngine(args.Window));
        table.Add("BuildLevel", "Build level", CommandType.File, static (LevelBuildDialogs building, CommandArgs args) => building.Build(false, args.Window));
        table.Add("BuildAndPlay", "Build level and play", CommandType.File, static (LevelBuildDialogs building, CommandArgs args) => building.BuildAndPlay(false, args.Window));
        table.Add("BuildAndPlayPreview", "Build level and play in preview mode", CommandType.File, static (LevelBuildDialogs building, CommandArgs args) => building.BuildAndPlay(true, args.Window));
        table.Add("CheckLevel", "Check level", CommandType.File, static (LevelCheckCommand checks, CommandArgs _) => checks.Run());
    }
}
