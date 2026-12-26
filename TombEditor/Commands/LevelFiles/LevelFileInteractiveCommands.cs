#nullable enable

using TombEditor.LevelBuild;
using TombEditor.LevelFiles;

namespace TombEditor.Commands.LevelFiles;

/// <summary>
/// The entries of the type <see cref="CommandType.File"/> in the command table. The Level files group claims them (<see cref="LevelFilesCommandContributor"/>), but for the three build commands, which the Level build
/// group claims (<see cref="LevelBuild.LevelBuildCommandContributor"/>).
/// </summary>
/// <remarks>The commands ask the user in the middle of their work, so their bodies are in <see cref="LevelFileDialogs"/> and <see cref="LevelBuildDialogs"/>. After the dialogs they run the same steps as the cores of the groups.</remarks>
internal static class LevelFileInteractiveCommands
{
    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.File"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="table">The command table.</param>
    public static void AddTo(InteractiveCommandTable table)
    {
        table.Add("NewLevel", "New level", CommandType.File, args => Files(args).CreateNew());
        table.Add("OpenLevel", "Open existing level...", CommandType.File, args => Files(args).Open());
        table.Add("SaveLevel", "Save level", CommandType.File, args => Files(args).Save(false));
        table.Add("SaveLevelAs", "Save level as...", CommandType.File, args => Files(args).Save(true));
        table.Add("ImportPrj", "Import TRLE level...", CommandType.File, args => Files(args).Import());
        table.Add("ConvertLevelToTombEngine", "Convert level to TombEngine...", CommandType.File, args => Files(args).ConvertToTombEngine());
        table.Add("BuildLevel", "Build level", CommandType.File, static (LevelBuildDialogs building, CommandArgs args) => building.Build(false, args.Window));
        table.Add("BuildAndPlay", "Build level and play", CommandType.File, static (LevelBuildDialogs building, CommandArgs args) => building.BuildAndPlay(false, args.Window));
        table.Add("BuildAndPlayPreview", "Build level and play in preview mode", CommandType.File, static (LevelBuildDialogs building, CommandArgs args) => building.BuildAndPlay(true, args.Window));
    }

    private static LevelFileDialogs Files(CommandArgs args) => new(CommandEditor.Of(args), args.Window);
}
