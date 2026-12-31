#nullable enable

using System;
using System.Globalization;
using System.IO;

namespace TombLib.Utils;

/// <summary>
/// Keeps a file of the user that is damaged: it moves to a name of its own beside the old one, so the program can start a new file and the user can repair the old one.
/// </summary>
public static class UnreadableFile
{
    /// <summary>
    /// Moves a file aside under its name with <c>.corrupt-</c> and the time, never over an older one.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The path that the file has now.</returns>
    /// <exception cref="IOException">The file could not be moved, for example because another program holds it open.</exception>
    /// <exception cref="UnauthorizedAccessException">The file may not be moved.</exception>
    public static string SetAside(string path)
    {
        string name = FindFreeName(path);

        File.Move(path, name, overwrite: false);

        return name;
    }

    // The time makes the name, and a counter breaks a tie.
    private static string FindFreeName(string path)
    {
        string stem = path + ".corrupt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string name = stem;

        for (int counter = 2; File.Exists(name); counter++)
            name = stem + "-" + counter.ToString(CultureInfo.InvariantCulture);

        return name;
    }
}
