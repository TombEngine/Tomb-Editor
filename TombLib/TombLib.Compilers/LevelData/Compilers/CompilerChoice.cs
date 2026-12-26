#nullable enable

namespace TombLib.LevelData.Compilers;

/// <summary>Tells which of the two compilers builds a level, for code that shows what the compiler does.</summary>
internal static class CompilerChoice
{
    /// <summary>Tells whether the TombEngine compiler builds a level, and not the classic one.</summary>
    /// <param name="settings">The settings of the level.</param>
    public static bool UsesTombEngineCompiler(LevelSettings settings)
        => settings.GameVersion == TRVersion.Game.TombEngine;
}
