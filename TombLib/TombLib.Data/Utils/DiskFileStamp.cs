#nullable enable

using System;
using System.IO;

namespace TombLib.Utils;

/// <summary>
/// A file as it was at one moment, to tell later whether something else wrote it since.
/// </summary>
/// <param name="Path">The path of the file.</param>
/// <param name="LastWriteTimeUtc">When the file was written last.</param>
/// <param name="Length">The size of the file in bytes.</param>
public sealed record DiskFileStamp(string Path, DateTime LastWriteTimeUtc, long Length)
{
    /// <summary>
    /// Reads the stamp of a file that exists.
    /// </summary>
    /// <param name="path">The path of the file. When it is a symbolic link, the time and the size are those of the file behind it.</param>
    /// <returns>The stamp of the file as it is now, with the path as it was given.</returns>
    /// <exception cref="FileNotFoundException">There is no such file, or the link leads to none.</exception>
    /// <exception cref="IOException">The links go in a circle, or the file cannot be reached.</exception>
    /// <exception cref="UnauthorizedAccessException">The rights to look at the file or the link are missing.</exception>
    public static DiskFileStamp Read(string path)
        => Read(path, new FileInfo(FileLink.Resolve(path)));

    /// <summary>
    /// Tells whether a file holds something that was never read here, which a save would replace. A file that is gone holds nothing, and neither does a link that leads to no file.
    /// </summary>
    /// <param name="file">The file that a save would write.</param>
    /// <param name="known">The file as it was read or written here last, or <see langword="null"/> when neither happened.</param>
    /// <returns><see langword="true"/> when something else wrote the file, and also when its links cannot be followed, so that nobody can tell.</returns>
    public static bool IsChanged(string file, DiskFileStamp? known)
    {
        FileInfo found;

        try
        {
            found = new FileInfo(FileLink.Resolve(file));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Links in a circle, for example.
            return true;
        }

        return found.Exists && (known is null || Read(known.Path, found) != known);
    }

    // Looks at the disk without opening the file, which another program can hold.
    private static DiskFileStamp Read(string path, FileInfo file)
        => new(path, file.LastWriteTimeUtc, file.Length);
}
