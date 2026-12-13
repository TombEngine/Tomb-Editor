#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TombLib.Utils;

/// <summary>
/// What the uninstaller of an NSIS install does to a file of its folder, and what the hand-off does about it first.
/// </summary>
public enum OldInstallFileFate
{
    /// <summary>A file of the installer: the uninstaller deletes it, and this version has its own copy.</summary>
    Installed,

    /// <summary>A log of an old tool, which the uninstaller deletes.</summary>
    Log,

    /// <summary>A setting that the first start of this version copied to the user data (<see cref="SuiteDataMigration"/>).</summary>
    CopiedSetting,

    /// <summary>A file the uninstaller does not know, outside the folders it deletes whole: it stays where it is.</summary>
    Kept,

    /// <summary>A file in a folder that the uninstaller deletes whole, which this version does not ship as it is: it is copied away first.</summary>
    Saved
}

/// <summary>
/// An install of the NSIS installer and what its uninstaller would take with it.
/// </summary>
/// <param name="Folder">The install folder.</param>
/// <param name="Uninstaller">The uninstaller in that folder.</param>
/// <param name="Saved">The files to copy away before the uninstaller runs, relative to <paramref name="Folder"/>.</param>
/// <param name="SavedBytes">The size of <paramref name="Saved"/>.</param>
/// <param name="Kept">The files the uninstaller leaves in <paramref name="Folder"/>, relative to it.</param>
public sealed record OldInstallScan(string Folder, string Uninstaller, IReadOnlyList<string> Saved, long SavedBytes, IReadOnlyList<string> Kept);

/// <summary>
/// Reads the folder of an install of the NSIS installer and sorts its files by what the uninstaller of that install does to them, so the user's own
/// files are never lost when it runs.
/// </summary>
/// <remarks>
/// <para>
/// The uninstaller of an old install comes from the release that installed it last, and its builds differed. All of them delete the files they
/// installed by name (a list in the uninstaller, or <c>Uninstall.dat</c> beside it), the logs of the tools and the <c>Configs</c> folder; most of
/// them delete <c>TIDE</c>, and some also <c>Assets</c>, <c>Catalogs</c>, <c>Game</c>, <c>Rendering</c>, <c>Resources</c> and <c>Runtimes</c>,
/// whatever these hold. The install folder itself goes only when nothing is left in it. Every build is assumed to delete all of these folders.
/// </para>
/// <para>
/// A file in one of these folders is lost unless this version ships the same file at the same place, or it is a setting that this version
/// already copied: anything else is <see cref="OldInstallFileFate.Saved"/>. That includes files that an older release shipped and this one does
/// not, since telling them from the user's own files is not possible. A file elsewhere that the installer did not put there stays.
/// </para>
/// </remarks>
public static class OldInstallScanner
{
    /// <summary>The file name of the uninstaller in the install folder.</summary>
    public const string UninstallerFileName = "uninstall.exe";

    /// <summary>The list of the installed files that the newest builds of the installer wrote beside the uninstaller.</summary>
    public const string UninstallerDataFileName = "Uninstall.dat";

    /// <summary>The name of the folder in the documents where the files of the old install are copied before it is removed.</summary>
    public const string BackupFolderName = "Tomb Editor - files of the old install";

    private const string MainExecutableName = "TombEditor.exe";
    private const string ConfigsFolderName = "Configs";
    private const string ConfigurationSuffix = "Configuration.xml";

    /// <summary>Gets the folders that a build of the uninstaller deletes whole, whatever they hold.</summary>
    public static IReadOnlyList<string> FoldersDeletedWhole { get; } =
        ["Assets", "Catalogs", ConfigsFolderName, "Game", "Rendering", "Resources", "Runtimes", "TIDE"];

    private static readonly string[] s_logPrefixes = ["TombEditorLog", "WadToolLog", "SoundToolLog", "TombIDELog", "ScriptEditorLog"];
    private static readonly string[] s_installerRootFiles = [UninstallerFileName, UninstallerDataFileName, "Changes.txt"];
    private static readonly string[] s_toolsWithConfiguration = [SuiteUserData.TombEditor, SuiteUserData.WadTool, SuiteUserData.SoundTool];
    private static readonly string[] s_sharedSettingFolders = ["Themes", "GeometryIO"];

    /// <summary>
    /// Finds the first old install of the given folders that can be removed, and sorts its files.
    /// </summary>
    /// <param name="candidates">The folders of the NSIS installer (<see cref="LegacyInstallLocator.FindNsisFoldersForCurrentMachine"/>).</param>
    /// <param name="newInstallFolder">The folder of the running executables.</param>
    /// <param name="userDataRoot">The root of the user data (<see cref="SuiteUserData.Root"/>).</param>
    /// <param name="guardedFolders">More folders that the old install must neither be, nor hold, nor lie in, such as the root of the new
    /// install.</param>
    /// <param name="heldFolders">Folders that the old install must neither be nor hold, such as the profile and the documents of the user.</param>
    /// <returns>The install, or <see langword="null"/> when there is none that can be removed.</returns>
    /// <exception cref="IOException">A file of the install could not be read; nothing is offered then.</exception>
    /// <exception cref="UnauthorizedAccessException">A folder of the install could not be read.</exception>
    public static OldInstallScan? FindFirst(IEnumerable<string> candidates, string newInstallFolder, string userDataRoot,
        IEnumerable<string> guardedFolders, IEnumerable<string> heldFolders)
    {
        string[] guarded = [newInstallFolder, userDataRoot, .. guardedFolders];
        string[] held = [.. heldFolders, .. SystemFolders()];

        foreach (string folder in candidates)
        {
            // An install of the suite: its uninstaller and its main executable are there.
            if (!IsRemovableFolder(folder, guarded, held) || !File.Exists(Path.Combine(folder, UninstallerFileName))
                || !File.Exists(Path.Combine(folder, MainExecutableName)))
            {
                continue;
            }

            return Scan(folder, newInstallFolder, userDataRoot);
        }

        return null;
    }

    /// <summary>
    /// Sorts the files of an old install.
    /// </summary>
    /// <param name="folder">The install folder, which holds the uninstaller.</param>
    /// <param name="newInstallFolder">The folder of the running executables, whose files are the ones this version ships.</param>
    /// <param name="userDataRoot">The root of the user data, which holds the settings that were copied.</param>
    /// <returns>The install.</returns>
    /// <exception cref="IOException">A file could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">A folder could not be read.</exception>
    public static OldInstallScan Scan(string folder, string newInstallFolder, string userDataRoot)
    {
        HashSet<string> listed = ReadUninstallerData(folder);
        var saved = new List<string>();
        var kept = new List<string>();
        long savedBytes = 0;

        // Hidden and system files count too, and an unreadable folder stops the scan: a file that is not seen cannot be kept.
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = false, AttributesToSkip = 0 };

        foreach (string file in Directory.EnumerateFiles(folder, "*", options))
        {
            string relative = Path.GetRelativePath(folder, file);

            OldInstallFileFate fate = Classify(relative,
                path => IsSameFile(Path.Combine(folder, path), Path.Combine(newInstallFolder, path)),
                path => listed.Contains(path) || File.Exists(Path.Combine(newInstallFolder, path)) || IsInstallerRootFile(path),
                path => GetCopiedSettingPath(path, userDataRoot) is string copy && IsSameFile(Path.Combine(folder, path), copy));

            if (fate is OldInstallFileFate.Saved)
            {
                saved.Add(relative);
                savedBytes += new FileInfo(file).Length;
            }
            else if (fate is OldInstallFileFate.Kept)
            {
                kept.Add(relative);
            }
        }

        saved.Sort(StringComparer.OrdinalIgnoreCase);
        kept.Sort(StringComparer.OrdinalIgnoreCase);

        return new OldInstallScan(folder, Path.Combine(folder, UninstallerFileName), saved, savedBytes, kept);
    }

    /// <summary>
    /// Tells what the uninstaller does to a file and what happens to it first.
    /// </summary>
    /// <param name="relativePath">The path of the file in the install folder.</param>
    /// <param name="isSameAsNewInstall">Tells whether this version ships the same file at the same place.</param>
    /// <param name="isInstallerFile">Tells whether the installer put the file there (its list, or a file of the same name that this version
    /// ships).</param>
    /// <param name="isCopiedSetting">Tells whether the file is a setting that this version already copied to the user data.</param>
    /// <returns>The fate of the file.</returns>
    public static OldInstallFileFate Classify(string relativePath, Func<string, bool> isSameAsNewInstall, Func<string, bool> isInstallerFile,
        Func<string, bool> isCopiedSetting)
    {
        if (IsLog(relativePath))
            return OldInstallFileFate.Log;

        if (isCopiedSetting(relativePath))
            return OldInstallFileFate.CopiedSetting;

        if (IsDeletedWhole(relativePath))
            return isSameAsNewInstall(relativePath) ? OldInstallFileFate.Installed : OldInstallFileFate.Saved;

        return isInstallerFile(relativePath) ? OldInstallFileFate.Installed : OldInstallFileFate.Kept;
    }

    /// <summary>
    /// Tells whether a build of the uninstaller deletes a file whatever it is: it lies in one of <see cref="FoldersDeletedWhole"/>, or it is a
    /// settings file of the WinForms TombIDE beside the executables.
    /// </summary>
    /// <param name="relativePath">The path of the file in the install folder.</param>
    /// <returns><see langword="true"/> when the file goes with its folder.</returns>
    public static bool IsDeletedWhole(string relativePath)
    {
        string[] parts = Split(relativePath);

        if (parts.Length > 1)
            return FoldersDeletedWhole.Contains(parts[0], StringComparer.OrdinalIgnoreCase);

        return parts[0].StartsWith("TombIDE", StringComparison.OrdinalIgnoreCase) && parts[0].EndsWith(".xml", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Tells whether a file is a log of an old tool beside the executables, such as <c>TombEditorLog.txt</c>.
    /// </summary>
    /// <param name="relativePath">The path of the file in the install folder.</param>
    /// <returns><see langword="true"/> for a log.</returns>
    public static bool IsLog(string relativePath)
    {
        string[] parts = Split(relativePath);

        return parts.Length == 1 && parts[0].EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
            && s_logPrefixes.Any(prefix => parts[0].StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Gets where the first start of this version copied a setting of the old install (<see cref="SuiteDataMigration"/>).
    /// </summary>
    /// <param name="relativePath">The path of the file in the install folder.</param>
    /// <param name="userDataRoot">The root of the user data.</param>
    /// <returns>The path of the copy, or <see langword="null"/> when the file is not a setting that is copied.</returns>
    public static string? GetCopiedSettingPath(string relativePath, string userDataRoot)
    {
        string[] parts = Split(relativePath);
        bool inConfigs = parts.Length > 1 && parts[0].Equals(ConfigsFolderName, StringComparison.OrdinalIgnoreCase);

        // <Tool>Configuration.xml, in Configs or (before version 1.3) beside the executables.
        if (parts.Length == 1 || (inConfigs && parts.Length == 2))
        {
            string name = parts[^1];
            string? tool = s_toolsWithConfiguration
                .FirstOrDefault(candidate => name.Equals(candidate + ConfigurationSuffix, StringComparison.OrdinalIgnoreCase));

            if (tool is not null)
                return Path.Combine(userDataRoot, tool, tool + ConfigurationSuffix);
        }

        if (!inConfigs)
            return null;

        if (parts.Length == 2 && parts[1].Equals(Path.GetFileName(SuiteUserData.SuiteThemeFile), StringComparison.OrdinalIgnoreCase))
            return Path.Combine(userDataRoot, SuiteUserData.SharedFolderName, parts[1]);

        if (parts.Length > 2 && s_sharedSettingFolders.Contains(parts[1], StringComparer.OrdinalIgnoreCase))
            return Path.Combine([userDataRoot, SuiteUserData.SharedFolderName, .. parts[1..]]);

        return null;
    }

    /// <summary>
    /// Tells whether an install folder may be handed to its uninstaller: a full path that is not the root of a drive, that is neither one of the
    /// guarded folders, nor holds one, nor lies in one, and that is neither one of the held folders nor holds one.
    /// </summary>
    /// <param name="folder">The install folder.</param>
    /// <param name="guardedFolders">The folders to keep away from, such as the folder of the running executables and the user data.</param>
    /// <param name="heldFolders">The folders it may lie in but must not be or hold, such as Program Files or the profile of the user.</param>
    /// <returns><see langword="true"/> when the folder may be handed over.</returns>
    public static bool IsRemovableFolder(string folder, IEnumerable<string> guardedFolders, IEnumerable<string>? heldFolders = null)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathFullyQualified(folder))
            return false;

        string full = Normalize(folder);

        if (full.Equals(Normalize(Path.GetPathRoot(full) ?? full), StringComparison.OrdinalIgnoreCase))
            return false;

        foreach (string guarded in guardedFolders)
        {
            if (string.IsNullOrWhiteSpace(guarded) || !Path.IsPathFullyQualified(guarded))
                continue;

            string other = Normalize(guarded);

            if (IsSameOrInside(full, other) || IsSameOrInside(other, full))
                return false;
        }

        foreach (string held in heldFolders ?? [])
        {
            if (!string.IsNullOrWhiteSpace(held) && Path.IsPathFullyQualified(held) && IsSameOrInside(Normalize(held), full))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Gets a folder for the copies that does not exist yet: <see cref="BackupFolderName"/> in the given folder, with a number when it is taken.
    /// </summary>
    /// <param name="parentFolder">The folder that holds it, the documents of the user.</param>
    /// <param name="exists">Tells whether a folder or a file of that name exists.</param>
    /// <returns>The folder.</returns>
    public static string GetBackupFolder(string parentFolder, Func<string, bool> exists)
    {
        string folder = Path.Combine(parentFolder, BackupFolderName);

        for (int number = 2; exists(folder); number++)
            folder = Path.Combine(parentFolder, BackupFolderName + " (" + number + ")");

        return folder;
    }

    /// <summary>
    /// Lists files for a message: a file beside the executables by its name, and the files of a folder as that folder and their number.
    /// </summary>
    /// <param name="relativePaths">The files, relative to the install folder.</param>
    /// <param name="maxLines">The most lines; the rest is counted on the last one.</param>
    /// <returns>The lines.</returns>
    public static IReadOnlyList<string> Summarize(IReadOnlyList<string> relativePaths, int maxLines)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLines, 2);

        List<string> lines = relativePaths
            .Select(Split)
            .GroupBy(parts => parts.Length > 1 ? parts[0] + Path.DirectorySeparatorChar : parts[0], StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.Key.EndsWith(Path.DirectorySeparatorChar) ? $"{group.Key} ({Count(group.Count())})" : group.Key)
            .ToList();

        if (lines.Count <= maxLines)
            return lines;

        int shown = maxLines - 1;

        return [.. lines.Take(shown), $"and {lines.Count - shown} more"];
    }

    /// <summary>
    /// Reads the list of the installed files that the newest builds of the installer wrote beside the uninstaller: a header line, then one full
    /// path for each file and folder.
    /// </summary>
    /// <remarks>
    /// The installer wrote the list in the code page of the system, read here as UTF-8. A path with other letters then names no file, which only
    /// makes the file count as one of the user's: it is kept or copied, never lost.
    /// </remarks>
    /// <param name="folder">The install folder.</param>
    /// <returns>The paths of the listed files, relative to the folder; empty when there is no list.</returns>
    internal static HashSet<string> ReadUninstallerData(string folder)
    {
        var listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string file = Path.Combine(folder, UninstallerDataFileName);

        if (!File.Exists(file))
            return listed;

        string root = Normalize(folder) + Path.DirectorySeparatorChar;

        foreach (string line in File.ReadLines(file))
        {
            string entry = line.Trim();

            if (entry.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                listed.Add(entry[root.Length..]);
        }

        return listed;
    }

    /// <summary>
    /// Tells whether two files have the same content.
    /// </summary>
    /// <param name="first">A file that exists.</param>
    /// <param name="second">A file that may not exist.</param>
    /// <returns><see langword="true"/> when both exist and hold the same bytes.</returns>
    internal static bool IsSameFile(string first, string second)
    {
        var secondInfo = new FileInfo(second);

        if (!secondInfo.Exists || new FileInfo(first).Length != secondInfo.Length)
            return false;

        const int BufferSize = 81920;
        byte[] firstBuffer = new byte[BufferSize];
        byte[] secondBuffer = new byte[BufferSize];

        using FileStream firstStream = File.OpenRead(first);
        using FileStream secondStream = File.OpenRead(second);

        while (true)
        {
            int read = firstStream.ReadAtLeast(firstBuffer, BufferSize, throwOnEndOfStream: false);

            if (read == 0)
                return true;

            if (secondStream.ReadAtLeast(secondBuffer, read, throwOnEndOfStream: false) != read
                || !firstBuffer.AsSpan(0, read).SequenceEqual(secondBuffer.AsSpan(0, read)))
            {
                return false;
            }
        }
    }

    // The folders of the system that hold other programs: an install may lie in them, never be one of them or hold one.
    private static IEnumerable<string> SystemFolders()
    {
        Environment.SpecialFolder[] folders =
        [
            Environment.SpecialFolder.ProgramFiles,
            Environment.SpecialFolder.ProgramFilesX86,
            Environment.SpecialFolder.Windows,
            Environment.SpecialFolder.CommonApplicationData,
            Environment.SpecialFolder.UserProfile
        ];

        return folders.Select(Environment.GetFolderPath).Where(path => !string.IsNullOrEmpty(path));
    }

    private static bool IsInstallerRootFile(string relativePath)
        => Split(relativePath) is [string name] && s_installerRootFiles.Contains(name, StringComparer.OrdinalIgnoreCase);

    private static string[] Split(string relativePath)
        => relativePath.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

    private static string Count(int files)
        => files == 1 ? "1 file" : files + " files";

    private static string Normalize(string folder)
        => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

    private static bool IsSameOrInside(string folder, string other)
    {
        if (folder.Equals(other, StringComparison.OrdinalIgnoreCase))
            return true;

        return folder.StartsWith(other + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}
