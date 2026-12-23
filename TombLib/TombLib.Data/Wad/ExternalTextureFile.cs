#nullable enable

using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.Utils;

namespace TombLib.Wad;

/// <summary>
/// Where a wad looks for the file of an external texture. A wad stores the absolute path of the file and its path relative
/// to the wad's folder, so a project that is moved or renamed as a whole still finds its textures.
/// </summary>
internal static class ExternalTextureFile
{
    /// <summary>
    /// Gets the files to try, in order: the absolute path, the relative path from the wad's folder, and the file name in the
    /// wad's folder.
    /// </summary>
    /// <param name="absolutePath">The absolute path stored in the wad.</param>
    /// <param name="relativePath">The path stored in the wad relative to the wad's folder; an absolute path when the file
    /// was on another drive.</param>
    /// <param name="wadFileName">The file of the wad, or <see langword="null"/> when the wad has none.</param>
    public static IEnumerable<string> GetCandidates(string absolutePath, string relativePath, string? wadFileName)
    {
        var candidates = new List<string>();

        if (PathC.IsTrulyAbsolutePath(absolutePath))
            candidates.Add(Path.GetFullPath(absolutePath));

        if (GetWadFolder(wadFileName) is { } wadFolder)
        {
            candidates.Add(Path.GetFullPath(Path.Combine(wadFolder, relativePath)));
            candidates.Add(Path.Combine(wadFolder, Path.GetFileName(relativePath)));
        }

        return candidates.Distinct();
    }

    /// <summary>
    /// Gets the file that the wad keeps as the texture's file when none of the candidates loads: the relative path from
    /// the wad's folder, so that the next save writes the same link and the texture is found again once its file is back.
    /// </summary>
    /// <inheritdoc cref="GetCandidates" path="/param"/>
    public static string GetLinkedPath(string absolutePath, string relativePath, string? wadFileName)
    {
        if (GetWadFolder(wadFileName) is { } wadFolder)
            return Path.GetFullPath(Path.Combine(wadFolder, relativePath));

        return string.IsNullOrEmpty(absolutePath) ? relativePath : absolutePath;
    }

    private static string? GetWadFolder(string? wadFileName)
        => string.IsNullOrEmpty(wadFileName) ? null : Path.GetDirectoryName(Path.GetFullPath(wadFileName));
}
