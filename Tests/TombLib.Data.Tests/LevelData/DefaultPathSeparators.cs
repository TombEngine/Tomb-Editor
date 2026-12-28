using System.IO;
using TombLib.LevelData;

namespace TombLib.Data.Tests.LevelData;

/// <summary>Makes the default paths of a new level, which are built with the separator of the platform, the same on every platform.</summary>
internal static class DefaultPathSeparators
{
    /// <summary>Writes the default paths of a level with one separator.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="separator">The separator that the paths get.</param>
    public static void Pin(LevelSettings settings, char separator)
    {
        settings.GameDirectory = Pin(settings.GameDirectory);
        settings.GameLevelFilePath = Pin(settings.GameLevelFilePath);
        settings.GameExecutableFilePath = Pin(settings.GameExecutableFilePath);
        settings.TenLuaScriptFile = Pin(settings.TenLuaScriptFile);

        foreach (WadSoundPath soundPath in settings.WadSoundPaths)
            soundPath.Path = Pin(soundPath.Path);

        string Pin(string path)
            => path.Replace(Path.DirectorySeparatorChar, separator);
    }
}
