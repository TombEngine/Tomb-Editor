namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// A temporary folder for a test, with a folder beside it for what a loader unpacks, both deleted together.
/// </summary>
internal sealed class TempFolder : IDisposable
{
    private readonly string _root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TombLibThemingWpfTests", Guid.NewGuid().ToString("N"));

    public TempFolder()
    {
        Path = System.IO.Path.Combine(_root, "files");
        ExtractionPath = System.IO.Path.Combine(_root, "extracted");

        Directory.CreateDirectory(Path);
    }

    /// <summary>
    /// Gets the folder that holds the files of the test.
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// Gets the folder where an extension is unpacked, outside <see cref="Path"/>; it is created by what unpacks into it.
    /// </summary>
    public string ExtractionPath { get; }

    /// <summary>
    /// Writes a file below <see cref="Path"/>, creating its folders.
    /// </summary>
    /// <param name="relativePath">The path of the file in the folder.</param>
    /// <param name="content">The text of the file.</param>
    public void Write(string relativePath, string content)
    {
        string path = System.IO.Path.Combine(Path, relativePath);

        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path) ?? Path);
        File.WriteAllText(path, content);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // A folder that is still locked is left for the system to clean.
        }
    }
}
