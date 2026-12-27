using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;

namespace LevelTimes;

/// <summary>
/// Keeps the node scripts of the game folder while levels are built. A TombEngine build deletes every file in that folder and copies the scripts of its own program there; this class copies the files
/// aside before and puts them back at the end.
/// </summary>
internal sealed class KeptScripts : IDisposable
{
    private readonly string _folder;
    private readonly List<string> _missingFolders = [];
    private readonly DirectoryInfo _copies;

    private KeptScripts(string folder)
    {
        _folder = folder;

        for (string? missing = folder; missing is not null && !Directory.Exists(missing); missing = Path.GetDirectoryName(missing))
            _missingFolders.Add(missing);

        _copies = Directory.CreateTempSubdirectory("level-times-scripts-");

        foreach (string file in GetFiles(folder))
            File.Copy(file, Path.Combine(_copies.FullName, Path.GetFileName(file)));
    }

    /// <summary>Copies the node scripts of a level aside.</summary>
    /// <param name="levelPath">The path of the .prj2 file.</param>
    /// <returns>The kept scripts, which come back when it is disposed, or <see langword="null"/> when a build of the level copies no scripts.</returns>
    public static KeptScripts? Of(string levelPath)
    {
        LevelRun.LoadCatalogs();

        using FileStream stream = File.OpenRead(levelPath);

        var onlyPaths = new Prj2Loader.Settings { IgnoreWads = true, IgnoreTextures = true, IgnoreSoundsCatalogs = true };
        return Of(Prj2Loader.LoadFromPrj2OnlyObjects(levelPath, null, stream, onlyPaths).Settings);
    }

    /// <summary>Copies the node scripts of an opened level aside.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The kept scripts, which come back when it is disposed, or <see langword="null"/> when a build of the level copies no scripts.</returns>
    public static KeptScripts? Of(LevelSettings settings)
        => settings.GameVersion == TRVersion.Game.TombEngine
            ? new KeptScripts(Path.Combine(settings.MakeAbsolute(settings.GameDirectory), ScriptingUtils.GameNodeScriptPath))
            : null;

    /// <summary>Gets a sentence that names the folder with the copies, for a program that is killed before it can put them back.</summary>
    public string Notice
        => $"Until this program ends, the files of {_folder} are also in {_copies.FullName}.";

    /// <summary>Puts the files back as they were.</summary>
    public void Dispose()
    {
        foreach (string file in GetFiles(_folder))
        {
            File.SetAttributes(file, FileAttributes.Normal);
            File.Delete(file);
        }

        foreach (string copy in GetFiles(_copies.FullName))
        {
            File.Copy(copy, Path.Combine(_folder, Path.GetFileName(copy)));
            File.SetAttributes(copy, FileAttributes.Normal);
        }

        // From the inner folder outwards. A folder that something else was put into stays.
        foreach (string folder in _missingFolders.Where(folder => Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()))
            Directory.Delete(folder);

        _copies.Delete(recursive: true);
    }

    private static string[] GetFiles(string folder)
        => Directory.Exists(folder) ? Directory.GetFiles(folder) : [];
}
