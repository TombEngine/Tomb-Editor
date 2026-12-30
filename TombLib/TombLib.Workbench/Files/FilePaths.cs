using System;
using System.IO;
using Nickelony.Toolkit.LocalPaths;

namespace TombLib.Workbench.Files;

/// <summary>
/// Compares the paths of files.
/// </summary>
public static class FilePaths
{
    /// <summary>Tells whether two full paths lead to the same file, in the way the file system of the platform compares names, also when one of them goes through a link.</summary>
    /// <param name="first">The first full path, or <see langword="null"/>.</param>
    /// <param name="second">The second full path, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when both are given and lead to the same file, which need not exist.</returns>
    public static bool AreSameFile(string? first, string? second)
    {
        if (first is null || second is null)
            return false;

        StringComparison comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        return string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), comparison)
            || (LocalPath.TryGetFinalPath(first, out string? firstFinal) && LocalPath.TryGetFinalPath(second, out string? secondFinal) && string.Equals(firstFinal, secondFinal, comparison));
    }
}
