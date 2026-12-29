#nullable enable

using System;
using System.IO;

namespace TombLib.Utils;

/// <summary>
/// Finds the file behind a symbolic link, also when it lies on a network share.
/// </summary>
internal static class FileLink
{
    // What Windows writes in front of a share, after .NET has cut the first four characters of "\\?\UNC\".
    private const string CutSharePrefix = @"UNC\";

    /// <summary>Gives the file that a path finally leads to.</summary>
    /// <param name="path">The path, which need not exist.</param>
    /// <returns>The path as it is when it names no link; otherwise the full path of the file at the end of the links, which need not exist.</returns>
    /// <exception cref="IOException">The links go in a circle, or one of them cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The rights to read a link are missing.</exception>
    public static string Resolve(string path)
    {
        var file = new FileInfo(path);

        return file.LinkTarget is not null && file.ResolveLinkTarget(true) is { } target ? GetPath(target) : path;
    }

    /// <summary>
    /// Gives the full path of what <see cref="FileSystemInfo.ResolveLinkTarget"/> has found. For a file on a share, that method leaves "UNC\server\share\file" on Windows, which would be taken for
    /// a path below the current folder. Every other target is a full path already.
    /// </summary>
    /// <param name="target">The target of a link.</param>
    /// <returns>The full path.</returns>
    internal static string GetPath(FileSystemInfo target)
        => target.ToString() is { } given && given.StartsWith(CutSharePrefix, StringComparison.OrdinalIgnoreCase) ? @"\\" + given[CutSharePrefix.Length..] : target.FullName;
}
