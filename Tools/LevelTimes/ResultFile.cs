namespace LevelTimes;

/// <summary>
/// The text file that a comparison writes its result to, beside the console. The program writes it itself: PowerShell ends a program whose output it redirects at once when Ctrl+C is pressed, and the
/// program could not clean up. No result replaces another one.
/// </summary>
internal sealed class ResultFile : IDisposable
{
    private readonly StreamWriter _writer;
    private bool _isKept;

    private ResultFile(string path)
    {
        Path = path;
        _writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
    }

    /// <summary>Gets the path of the file.</summary>
    public string Path { get; }

    /// <summary>Creates the file.</summary>
    /// <param name="path">The path of a file that does not exist yet, or <see langword="null"/> for one beside the level, with the name of the level.</param>
    /// <param name="levelPath">The path of the .prj2 file.</param>
    /// <param name="kind">The end of the name beside the level.</param>
    /// <exception cref="InvalidOperationException">The file exists.</exception>
    public static ResultFile Create(string? path, string levelPath, string kind)
    {
        if (path is not null)
        {
            path = System.IO.Path.GetFullPath(path);
            return File.Exists(path) ? throw new InvalidOperationException($"There is a file {path} already. Name another one, so that no result is lost.") : new ResultFile(path);
        }

        string start = System.IO.Path.ChangeExtension(levelPath, null) + kind;

        for (int number = 1; ; number++)
        {
            path = number == 1 ? start + ".txt" : $"{start}-{number}.txt";

            if (!File.Exists(path))
                return new ResultFile(path);
        }
    }

    /// <summary>Writes a line to the console and to the file.</summary>
    /// <param name="line">The line.</param>
    public void WriteLine(string line)
    {
        Console.WriteLine(line);
        _writer.WriteLine(line);
    }

    /// <summary>Says that the result is complete. A file without this call goes away.</summary>
    public void Keep()
        => _isKept = true;

    /// <inheritdoc/>
    public void Dispose()
    {
        _writer.Dispose();

        if (!_isKept)
            File.Delete(Path);
    }
}
