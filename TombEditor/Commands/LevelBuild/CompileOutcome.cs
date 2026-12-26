#nullable enable

namespace TombEditor.Commands.LevelBuild;

/// <summary>How a compile of the level ended.</summary>
public enum CompileOutcome
{
    /// <summary>The game level file was written.</summary>
    Succeeded,

    /// <summary>The compile started and stopped at an error; the game level file is not replaced.</summary>
    Failed,

    /// <summary>The compile did not start, because the level misses what it needs (a wad or a texture that is not loaded, the folder or the extension of the game level file).</summary>
    NotStarted,

    /// <summary>The run was cancelled during the compile; the game level file is not replaced.</summary>
    Cancelled
}
