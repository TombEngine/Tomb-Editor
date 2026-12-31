using System;
using System.Globalization;
using System.IO;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace TombEditor.AutoSave;

/// <summary>
/// Writes the backups of the autosave: beside the level file, named after the level and the time, and the oldest beyond the count of the options are deleted. The level
/// file itself is never touched.
/// </summary>
public static class AutoSaveBackups
{
    /// <summary>The end of the file name of every backup.</summary>
    public const string Extension = ".backup.prj2";

    /// <summary>The name that the backups of a level without a file take.</summary>
    public const string UntitledName = "Untitled";

    /// <summary>What the backups of a level add to its name when parts of its file could not be read.</summary>
    public const string DamagedSuffix = " (damaged)";

    /// <summary>
    /// Writes a backup of a level and deletes the oldest backups of the level beyond the count of the options.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="untitledFolder">The folder of the backups of a level that has no file yet; it is made when it does not exist.</param>
    /// <param name="options">How the backups are named and how many are kept.</param>
    /// <param name="time">The time that names the backup.</param>
    /// <returns>The full path of the backup.</returns>
    /// <remarks>
    /// The level is read while it is written, so a backup that is written while the editor changes the level may be broken. Only the files of the folder that are
    /// named after the level and a date in the date format count as its backups; they are ordered by name, which orders them by time when the date format sorts so. At least one is kept.
    /// </remarks>
    public static string Write(Level level, string untitledFolder, AutoSaveOptions options, DateTime time)
    {
        // While a copy of the level is written, the level has the paths of the copy.
        lock (level)
            return WriteNow(level, untitledFolder, options, time);
    }

    private static string WriteNow(Level level, string untitledFolder, AutoSaveOptions options, DateTime time)
    {
        string folder;
        string levelName;
        string levelFile = level.Settings.LevelFilePath;

        if (string.IsNullOrEmpty(levelFile))
        {
            folder = untitledFolder;
            levelName = UntitledName;
            Directory.CreateDirectory(folder);
        }
        else
        {
            folder = Path.GetDirectoryName(levelFile) ?? string.Empty;
            levelName = Path.GetFileNameWithoutExtension(levelFile);
        }

        // Under a name of their own they are counted apart, so they never replace the backups from before the damage, which may be the last whole copies.
        if (level.HasDamagedData)
            levelName += DamagedSuffix;

        string date = time.ToString(options.DateFormat, CultureInfo.CurrentCulture);
        string fileName = Path.Combine(folder, (options.DateFirst ? date + options.Separator + levelName : levelName + options.Separator + date) + Extension);

        Prj2Writer.SaveToPrj2(fileName, level);

        if (options.Cleanup)
            DeleteOldest(folder, levelName, options);

        return fileName;
    }

    private static void DeleteOldest(string folder, string levelName, AutoSaveOptions options)
    {
        string pattern = options.DateFirst ? "*" + options.Separator + levelName + Extension : levelName + options.Separator + "*" + Extension;

        // The wildcard also takes the backups of a level whose name holds the one of this level ("Lost Palace" beside "Palace"); there, more than a date is left of the name.
        bool HasOnlyADateBesideTheLevel(FileInfo file)
        {
            int length = file.Name.Length - levelName.Length - options.Separator.Length - Extension.Length;
            string date = file.Name.Substring(options.DateFirst ? 0 : levelName.Length + options.Separator.Length, length);

            return DateTime.TryParseExact(date, options.DateFormat, CultureInfo.CurrentCulture, DateTimeStyles.None, out _);
        }

        var ordered = new DirectoryInfo(folder)
            .EnumerateFiles(pattern)
            .Where(HasOnlyADateBesideTheLevel)
            .OrderBy(file => file.Name)
            .Select(file => file.Name)
            .ToList();

        for (int i = 0; i < ordered.Count - Math.Max(1, options.MaxCount); i++)
            File.Delete(Path.Combine(folder, ordered[i]));
    }
}
