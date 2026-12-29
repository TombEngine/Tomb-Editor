#nullable enable

using Nickelony.Toolkit.AtomicFiles;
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
    /// <param name="path">The path of the file.</param>
    /// <returns>The stamp of the file as it is now.</returns>
    /// <exception cref="FileNotFoundException">There is no such file.</exception>
    public static DiskFileStamp Read(string path)
    {
        // The time and the size of a link are its own, not those of the file behind it.
        var file = new FileInfo(SymbolicLinkResolver.Resolve(path));

        return new(path, file.LastWriteTimeUtc, file.Length);
    }

    /// <summary>
    /// Tells whether a file holds something that was never read here, which a save would replace. A file that is gone holds nothing.
    /// </summary>
    /// <param name="file">The file that a save would write.</param>
    /// <param name="known">The file as it was read or written here last, or <see langword="null"/> when neither happened.</param>
    /// <returns><see langword="true"/> when something else wrote the file.</returns>
    public static bool IsChanged(string file, DiskFileStamp? known)
        => File.Exists(file) && (known is null || Read(file) with { Path = known.Path } != known);
}
