#nullable enable

using System.IO;
using System.Linq;
using TombEditor.LevelBuild;
using TombEditor.Statistics;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.Utils;

namespace TombEditor.Commands.LevelBuild;

/// <summary>
/// What Build level of the menu does around the compile itself: the checks before its window opens (<see cref="GetBuildRefusal"/>), what it fills in (<see cref="Prepare"/>) and what it tells the
/// statistics of the level (<see cref="RaiseCompleted"/>).
/// </summary>
/// <remarks>
/// What the compile fills in that the level does not have (the default sound catalog, the sounds, the stock samples, the path of the Tomb Engine executable) is saved with the level, so it
/// is an undo step.
/// </remarks>
public static class LevelBuildServices
{
    /// <summary>
    /// Tells why a level cannot be compiled, with the checks and the words of Build level of the menu: a wad or a texture that is not loaded, a folder of the game level file that does not exist,
    /// or a game level file without an extension.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="fileName">The full path of the game level file from the level settings, which the compile writes, or an empty string when a wad or a texture refuses the compile first.</param>
    /// <returns>The reason, or <see langword="null"/> when the level can be compiled.</returns>
    public static string? GetBuildRefusal(Level level, out string fileName)
    {
        fileName = string.Empty;

        if (!level.Settings.Wads.All(static wad => wad.Wad is not null))
            return "Wads are missing. Can't compile level without wads.";

        if (!level.Settings.Textures.All(static texture => texture.IsAvailable))
            return "Textures are missing. Can't compile level without textures.";

        fileName = level.Settings.MakeAbsolute(level.Settings.GameLevelFilePath);

        if (!Directory.Exists(PathC.GetDirectoryNameTry(fileName)))
            return "Specified folder for level file does not exist.\nPlease specify different folder in level settings.";

        if (string.IsNullOrEmpty(Path.GetExtension(fileName)))
            return "Specified level file name is incorrect.\nPlease add an extension.";

        return null;
    }

    /// <summary>Tells the statistics of the level that a compile succeeded, with its numbers.</summary>
    /// <param name="level">The statistics of the level.</param>
    /// <param name="numbers">The numbers that the compiler gave.</param>
    public static void RaiseCompleted(ILevelStatistics level, CompilerStatistics numbers)
        => level.CompilationCompleted(CountsOf(numbers));

    private static CompiledLevelCounts CountsOf(CompilerStatistics numbers)
        => new(numbers.BoxCount, numbers.OverlapCount, numbers.ObjectTextureCount);

    /// <summary>
    /// Fills in what the level needs to be compiled and does not have, as an undo step of the run: the settings are filled in on a copy,
    /// which replaces them only when something was filled in.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="history">The undo history of the level.</param>
    /// <returns>What was filled in, one line each.</returns>
    /// <exception cref="CommandRefusedException">A resource of the level is still being reloaded.</exception>
    internal static string[] Prepare(Level level, EditorUndoManager history)
    {
        LevelSettings filled = level.Settings.Clone();
        string[] prepared = [.. BuildPreparation.FillIn(filled, level)];

        if (prepared.Length > 0)
        {
            // The late undo step of a change that still runs would land on top of this one.
            if (!history.EnsureNoResourceChangePending())
                throw new CommandRefusedException("A level resource is still being reloaded; try again when it finishes.", PopupType.Info);

            history.UpdateLevelSettingsWithUndo(filled);
        }

        return prepared;
    }
}
