#nullable enable

namespace TombEditor.Commands.LevelBuild;

/// <summary>
/// The ids of the cores of the Level build group: the compile of the level into the game files without a dialog, its log, and the checks of the level. The interactive ids of the menu
/// (<c>BuildLevel</c>, <c>BuildAndPlay</c> and <c>BuildAndPlayPreview</c>) are not here: they stay the ids of the menu, the toolbar and the keys, and they run the same checks and the same
/// compile after their window opens.
/// </summary>
public static class LevelBuildCommandIds
{
    /// <summary>Compiles the level into its game level file (<see cref="CompileLevelArguments"/>, answering <see cref="CompileLevelResult"/>).</summary>
    public const string Compile = "level.compile";

    /// <summary>Reads a page of the log of the last compile that an agent ran (<see cref="CompileLogArguments"/>, answering <see cref="CompileLogResult"/>).</summary>
    public const string CompileLog = "level.compile-log";

    /// <summary>Runs the checks of the level and lists their findings with room and sector (<see cref="LevelCheckArguments"/>, answering <see cref="LevelCheckResult"/>).</summary>
    public const string Check = "level.check";

    /// <summary>Compiles the level and starts the game with it, as Build and play does (<see cref="PlayLevelArguments"/>, answering <see cref="PlayLevelResult"/>).</summary>
    public const string Play = "level.play";
}
