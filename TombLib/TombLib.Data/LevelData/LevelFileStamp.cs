#nullable enable

using System;
using System.IO;

namespace TombLib.LevelData;

/// <summary>
/// A level file as it was at one moment, to tell later whether something else wrote it since.
/// </summary>
/// <param name="Path">The path of the file.</param>
/// <param name="LastWriteTimeUtc">When the file was written last.</param>
/// <param name="Length">The size of the file in bytes.</param>
public sealed record LevelFileStamp(string Path, DateTime LastWriteTimeUtc, long Length)
{
    /// <summary>
    /// Reads the stamp of a file that exists.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The stamp of the file as it is now.</returns>
    /// <exception cref="FileNotFoundException">There is no such file.</exception>
    public static LevelFileStamp Read(string path)
    {
        var file = new FileInfo(path);

        return new(path, file.LastWriteTimeUtc, file.Length);
    }
}
