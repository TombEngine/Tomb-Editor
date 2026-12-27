#nullable enable

using NLog;
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace TombEditor.LevelFiles;

/// <summary>
/// Marks the level file of this window for the other windows of Tomb Editor, so that a second window can tell that a level is open already. Two windows with one level replace each other's work: the one that saves last
/// wins.
/// </summary>
/// <remarks>
/// The mark is a named object of the Windows session, which the system removes when the window ends, also after a crash, so no stale mark is left behind as with a file. Its name comes from the full path: a file that is
/// opened through another path (a mapped drive and its network name) is not recognized. The mark locks nothing.
/// </remarks>
internal sealed class OpenLevelMark : IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private string? _path;
    private Mutex? _mark;

    /// <summary>Tells whether another window has a level file open.</summary>
    /// <param name="path">The full path of the file.</param>
    /// <param name="ownPath">The level file of this window, whose mark is not that of another window, or <see langword="null"/> for a level without a file.</param>
    /// <returns><see langword="true"/> when another window has the file open.</returns>
    public static bool IsOpenInAnotherWindow(string path, string? ownPath)
    {
        if (IsSameFile(path, ownPath))
            return false;

        try
        {
            if (!Mutex.TryOpenExisting(GetName(path), out Mutex? mark))
                return false;

            mark.Dispose();
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            // The mark of a window with other rights, such as one that runs as administrator.
            return true;
        }
        catch (IOException exception)
        {
            s_logger.Warn(exception, "It is unknown whether another window has \"{0}\" open.", path);
            return false;
        }
    }

    /// <summary>Marks a level file as open in this window, in place of the one before.</summary>
    /// <param name="path">The full path of the file, or <see langword="null"/> for a level without a file.</param>
    public void Set(string? path)
    {
        if (path == _path)
            return;

        _mark?.Dispose();
        _mark = null;
        _path = path;

        if (string.IsNullOrEmpty(path))
            return;

        try
        {
            _mark = new Mutex(false, GetName(path));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
        {
            // The mark only serves a warning, so the level opens without it.
            s_logger.Warn(exception, "The level \"{0}\" could not be marked as open.", path);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
        => Set(null);

    // Compares the names as the file system of the platform does.
    private static bool IsSameFile(string first, string? second)
        => second is not null && string.Equals(Path.GetFullPath(first), Path.GetFullPath(second),
            OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    // The name of a system object holds no backslash and has a limited length, so the path itself is no name.
    private static string GetName(string path)
    {
        string fullPath = Path.GetFullPath(path);

        if (OperatingSystem.IsWindows())
            fullPath = fullPath.ToUpperInvariant();

        return @"Local\TombEditor.OpenLevel." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fullPath)));
    }
}
