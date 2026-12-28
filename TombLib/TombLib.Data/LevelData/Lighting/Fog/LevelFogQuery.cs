#nullable enable

using System;
using System.IO;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Lighting.Fog;

/// <summary>Which level the fog is wanted of, and where the files of its game are. It holds no level, so it can be read on any thread.</summary>
/// <param name="Rules">The fog of the engine.</param>
/// <param name="GameDirectory">The folder of the game.</param>
/// <param name="ExecutableDirectory">The folder of its program.</param>
/// <param name="LevelFilePath">The full path of the compiled level.</param>
public sealed record LevelFogQuery(FogRules Rules, string GameDirectory, string ExecutableDirectory, string LevelFilePath)
{
    /// <summary>Gives the query for a level.</summary>
    /// <param name="settings">The settings of the level.</param>
    public static LevelFogQuery Create(LevelSettings settings)
        => new(
            settings.Engine.Fog,
            settings.MakeAbsolute(settings.GameDirectory) ?? string.Empty,
            Path.GetDirectoryName(settings.MakeAbsolute(settings.GameExecutableFilePath)) ?? string.Empty,
            settings.MakeAbsolute(settings.GameLevelFilePath) ?? string.Empty);

    /// <summary>Gets the file name of the compiled level, without its extension. The scripts name a level by its file.</summary>
    public string LevelName
        => GetName(LevelFilePath);

    /// <summary>Gets a value indicating whether a path in a script names the level.</summary>
    /// <param name="path">The path, with slashes of either kind.</param>
    internal bool IsNamedBy(string path)
        => LevelName.Length > 0 && string.Equals(GetName(path), LevelName, StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets a value indicating whether a path without an extension names the level, as in the scripts of TR4 and TRNG. A dot in it belongs to the name.</summary>
    /// <param name="path">The path, with slashes of either kind.</param>
    internal bool IsNamedWithoutExtension(string path)
        => LevelName.Length > 0 && string.Equals(Path.GetFileName(path.Replace('\\', '/')), LevelName, StringComparison.OrdinalIgnoreCase);

    private static string GetName(string path)
        => Path.GetFileNameWithoutExtension(path.Replace('\\', '/'));
}
