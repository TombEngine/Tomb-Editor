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
    private readonly ScriptCopies _copies;

    // What could not be put back or taken away, with the reason.
    private readonly SortedDictionary<string, string> _failures = new(StringComparer.Ordinal);

    /// <summary>Copies the node scripts of a game folder aside.</summary>
    /// <param name="gameFolder">The full path of the game folder.</param>
    /// <param name="messages">Takes the name of the folder with the copies, and what could not be put back.</param>
    /// <exception cref="InvalidOperationException">Another LevelTimes works with the game folder, or an earlier one has not put the scripts back.</exception>
    public KeptScripts(string gameFolder, TextWriter messages)
    {
        _lock = new GameFolderLock(gameFolder);

        try
        {
            _messages = messages;
            _folder = Path.Combine(gameFolder, ScriptingUtils.GameNodeScriptPath);

            ScriptCopies.ThrowIfLeft(_lock.Key, _folder);

            for (string? missing = _folder; missing is not null && !Directory.Exists(missing); missing = Path.GetDirectoryName(missing))
                _missingFolders.Add(missing);

            _copies = new ScriptCopies(_lock.Key, _folder);
            messages.WriteLine($"Until this program ends, the files of {_folder} are also in {_copies.Folder}.");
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
            PutBack();
            DeleteOthers();

            // On a full disk there may be room only now.
            if (_failures.Count > 0)
                PutBack();

            if (_failures.Count > 0)
            {
                _messages.WriteLine($"Not every file of {_folder} is as it was:");

                foreach ((string file, string reason) in _failures)
                    _messages.WriteLine($"  {file}: {reason}");

                _messages.WriteLine(Directory.Exists(_copies.Folder)
                    ? $"The files as they were are in {_copies.Folder}. Put back by hand what is missing, and delete that folder."
                    : $"The folder with the copies, {_copies.Folder}, is gone.");
                return;
            }

            // From the inner folder outwards. A folder that something else was put into stays.
            foreach (string folder in _missingFolders)
                Try(folder, () =>
                {
                    if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                        Directory.Delete(folder);
                });

            Try(_copies.Folder, _copies.Delete);

            if (_failures.Count > 0)
                _messages.WriteLine($"The node scripts of the game are as they were, but the copies in {_copies.Folder} could not be deleted. Delete them.");
        }
    }

    private void PutBack()
    {
        foreach (string name in _copies.Names)
        {
            string file = Path.Combine(_folder, name);
            string copy = _copies.GetPath(name);

            Try(file, () =>
            {
                // Before anything is deleted: the file in the game folder may still be the one of the user.
                if (!File.Exists(copy))
                    throw new IOException("Its copy is gone. What is there now may be the file of a build.");

                // A build that failed may have left the file, perhaps because nobody can delete it.
                if (IsSame(file, copy))
                    return;

                Directory.CreateDirectory(_folder);
                Delete(file);
                File.Copy(copy, file);
            });
        }
    }

    private void DeleteOthers()
        => Try(_folder, () =>
        {
            foreach (string file in GetFiles(_folder).Where(file => !_copies.Names.Contains(Path.GetFileName(file), s_fileNames)))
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
