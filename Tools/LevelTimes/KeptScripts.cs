using TombLib.LevelData;
using TombLib.Utils;

namespace LevelTimes;

/// <summary>
/// Keeps the node scripts of the game folder while levels are built. A TombEngine build deletes every file in that folder and copies the scripts of its own program there; this class copies the files
/// aside before and puts them back at the end. No other LevelTimes can work with the same game folder in between, as it would take the scripts of a build for those of the user.
/// </summary>
internal sealed class KeptScripts : IDisposable
{
    private static readonly StringComparer s_fileNames = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private readonly GameFolderLock _lock;
    private readonly TextWriter _messages;
    private readonly string _folder;
    private readonly List<string> _missingFolders = [];
    private readonly DirectoryInfo _copies;

    // What could not be put back or taken away, with the reason.
    private readonly SortedDictionary<string, string> _failures = new(StringComparer.Ordinal);

    /// <summary>Copies the node scripts of a game folder aside.</summary>
    /// <param name="gameFolder">The full path of the game folder.</param>
    /// <param name="messages">Takes the name of the folder with the copies, and what could not be put back.</param>
    /// <exception cref="InvalidOperationException">Another LevelTimes works with the game folder.</exception>
    public KeptScripts(string gameFolder, TextWriter messages)
    {
        _lock = new GameFolderLock(gameFolder);

        try
        {
            _messages = messages;
            _folder = Path.Combine(gameFolder, ScriptingUtils.GameNodeScriptPath);

            for (string? missing = _folder; missing is not null && !Directory.Exists(missing); missing = Path.GetDirectoryName(missing))
                _missingFolders.Add(missing);

            _copies = Directory.CreateTempSubdirectory("level-times-scripts-");

            foreach (string file in GetFiles(_folder))
                File.Copy(file, GetCopy(file));

            messages.WriteLine($"Until this program ends, the files of {_folder} are also in {_copies.FullName}.");
        }
        catch
        {
            _lock.Dispose();
            throw;
        }
    }

    /// <summary>Copies the node scripts of a level aside.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="messages">Takes the name of the folder with the copies, and what could not be put back.</param>
    /// <returns>The kept scripts, which come back when it is disposed, or <see langword="null"/> when a build of the level copies no scripts.</returns>
    public static KeptScripts? Of(LevelSettings settings, TextWriter messages)
        => settings.GameVersion == TRVersion.Game.TombEngine ? new KeptScripts(settings.MakeAbsolute(settings.GameDirectory), messages) : null;

    /// <summary>Puts the files back as they were. What cannot be put back is named, and its copy stays.</summary>
    public void Dispose()
    {
        using (_lock)
        {
            string[] copies = GetFiles(_copies.FullName);

            PutBack(copies);
            DeleteOthers([.. copies.Select(copy => Path.GetFileName(copy))]);

            // On a full disk there may be room only now.
            if (_failures.Count > 0)
                PutBack(copies);

            if (_failures.Count > 0)
            {
                _messages.WriteLine($"Not every file of {_folder} is as it was:");

                foreach ((string file, string reason) in _failures)
                    _messages.WriteLine($"  {file}: {reason}");

                _messages.WriteLine($"The files as they were are in {_copies.FullName}. Put back by hand what is missing.");
                return;
            }

            // From the inner folder outwards. A folder that something else was put into stays.
            foreach (string folder in _missingFolders)
                Try(folder, () =>
                {
                    if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                        Directory.Delete(folder);
                });

            foreach (string copy in copies)
                File.SetAttributes(copy, FileAttributes.Normal);

            _copies.Delete(recursive: true);
        }
    }

    private void PutBack(string[] copies)
    {
        foreach (string copy in copies)
        {
            string file = Path.Combine(_folder, Path.GetFileName(copy));

            Try(file, () =>
            {
                // A build that failed may have left the file, perhaps because nobody can delete it.
                if (IsSame(file, copy))
                    return;

                Directory.CreateDirectory(_folder);
                Delete(file);
                File.Copy(copy, file);
            });
        }
    }

    private void DeleteOthers(HashSet<string> kept)
        => Try(_folder, () =>
        {
            foreach (string file in GetFiles(_folder).Where(file => !kept.Contains(Path.GetFileName(file), s_fileNames)))
                Try(file, () => Delete(file));
        });

    // One file that fails must not keep the others from their place.
    private void Try(string path, Action change)
    {
        try
        {
            change();
            _failures.Remove(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _failures[path] = exception.Message;
        }
    }

    private string GetCopy(string file)
        => Path.Combine(_copies.FullName, Path.GetFileName(file));

    private static void Delete(string file)
    {
        if (File.Exists(file))
            File.SetAttributes(file, FileAttributes.Normal);

        File.Delete(file);
    }

    private static bool IsSame(string file, string copy)
        => File.Exists(file)
            && File.GetLastWriteTimeUtc(file) == File.GetLastWriteTimeUtc(copy)
            && File.GetAttributes(file) == File.GetAttributes(copy)
            && File.ReadAllBytes(file).AsSpan().SequenceEqual(File.ReadAllBytes(copy));

    private static string[] GetFiles(string folder)
        => Directory.Exists(folder) ? Directory.GetFiles(folder) : [];
}
