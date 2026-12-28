using System.Security.Cryptography;
using System.Text;

namespace LevelTimes;

/// <summary>
/// Keeps every other LevelTimes away from the node scripts of a game folder. The lock is a file in the folder for temporary files that is held open, so it also ends when the program is killed.
/// </summary>
internal sealed class GameFolderLock : IDisposable
{
    private readonly FileStream _file;

    /// <summary>Takes the lock of a game folder.</summary>
    /// <param name="gameFolder">The full path of the game folder. It does not have to exist.</param>
    /// <exception cref="InvalidOperationException">Another program holds the lock.</exception>
    public GameFolderLock(string gameFolder)
    {
        Key = GetKey(gameFolder);
        string path = Path.Combine(Path.GetTempPath(), $"level-times-{Key}.lock");

        try
        {
            _file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, bufferSize: 1, FileOptions.DeleteOnClose);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException(
                $"Another LevelTimes works with the game folder {gameFolder}. Nothing was changed. Start this one again when the other one is done. (The lock is {path}: {exception.Message})", exception);
        }
    }

    /// <summary>Gets a short text that stands for the game folder and is the same for each way to write its path.</summary>
    public string Key { get; }

    /// <inheritdoc/>
    public void Dispose()
        => _file.Dispose();

    private static string GetKey(string gameFolder)
    {
        string path = Path.TrimEndingDirectorySeparator(ResolveLinks(Path.GetFullPath(gameFolder)));

        if (OperatingSystem.IsWindows())
            path = path.ToUpperInvariant();

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)))[..16];
    }

    // One folder can have several paths when it, or a folder above it, is a link.
    private static string ResolveLinks(string path)
    {
        if (Path.GetDirectoryName(path) is not { } parent)
            return path;

        string resolved = Path.Combine(ResolveLinks(parent), Path.GetFileName(path));
        return Directory.Exists(resolved) && Directory.ResolveLinkTarget(resolved, returnFinalTarget: true) is { } target ? ResolveLinks(target.FullName) : resolved;
    }
}
