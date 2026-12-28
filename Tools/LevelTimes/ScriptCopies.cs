namespace LevelTimes;

/// <summary>
/// The copies of the node scripts of one game folder, in the folder for temporary files. A list of the files is written after the last copy and deleted before the first one, so a folder that has it holds
/// everything that a run which was ended by force has not put back.
/// </summary>
internal sealed class ScriptCopies
{
    private const string FolderStart = "level-times-scripts-";
    private const string ListName = "files.txt";

    private readonly string _root;

    /// <summary>Copies all files of a folder.</summary>
    /// <param name="key">The key of the game folder, which nobody else may use now.</param>
    /// <param name="folder">The folder with the node scripts. It does not have to exist.</param>
    public ScriptCopies(string key, string folder)
    {
        _root = Directory.CreateTempSubdirectory(GetFolderStart(key)).FullName;
        Folder = GetCopiesFolder(_root);
        Directory.CreateDirectory(Folder);

        string[] files = GetFiles(folder);

        foreach (string file in files)
            File.Copy(file, GetPath(Path.GetFileName(file)));

        Names = [.. files.Select(file => Path.GetFileName(file))];
        File.WriteAllLines(Path.Combine(_root, ListName), [folder, .. Names]);
    }

    /// <summary>Gets the folder that has the copies.</summary>
    public string Folder { get; }

    /// <summary>Gets the names of the files that were copied.</summary>
    public IReadOnlyList<string> Names { get; }

    /// <summary>Gets the path of the copy of a file, which may be gone: something else can clean up the folder for temporary files.</summary>
    /// <param name="name">The name of the file.</param>
    public string GetPath(string name)
        => Path.Combine(Folder, name);

    /// <summary>Stops when copies of an earlier run are left, since the files in the game folder may be those of a build then.</summary>
    /// <param name="key">The key of the game folder, which nobody else may use now.</param>
    /// <param name="folder">The folder with the node scripts.</param>
    /// <exception cref="InvalidOperationException">There are copies of an earlier run. The message says what to do with them.</exception>
    public static void ThrowIfLeft(string key, string folder)
    {
        string? root = Directory.GetDirectories(Path.GetTempPath(), GetFolderStart(key) + "*").FirstOrDefault(left => File.Exists(Path.Combine(left, ListName)));

        if (root is null)
            return;

        string copies = GetCopiesFolder(root);
        string[] missing = [.. File.ReadLines(Path.Combine(root, ListName)).Skip(1).Where(name => !File.Exists(Path.Combine(copies, name)))];
        string gone = missing.Length > 0 ? $"\nThese copies are gone, so do not delete the files with these names in the game folder: {string.Join(", ", missing)}" : string.Empty;

        throw new InvalidOperationException($"""
            An earlier LevelTimes ended before it had put the node scripts of the game back. This one has changed nothing.
              The files as they were: {copies}
              The folder of the game: {folder}{gone}
            1. In the folder of the game, delete the scripts that a build left there. Keep what you have put there since.
            2. Copy the files as they were into the folder of the game.
            3. Delete the folder {root}, and start LevelTimes again.
            """);
    }

    /// <summary>Deletes the copies.</summary>
    public void Delete()
    {
        File.Delete(Path.Combine(_root, ListName));

        foreach (string copy in GetFiles(Folder))
            File.SetAttributes(copy, FileAttributes.Normal);

        Directory.Delete(_root, recursive: true);
    }

    private static string GetFolderStart(string key)
        => $"{FolderStart}{key}-";

    private static string GetCopiesFolder(string root)
        => Path.Combine(root, "NodeCatalogs");

    private static string[] GetFiles(string folder)
        => Directory.Exists(folder) ? Directory.GetFiles(folder) : [];
}
