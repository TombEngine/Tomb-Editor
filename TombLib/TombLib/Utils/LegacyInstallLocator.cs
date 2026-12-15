#nullable enable

using Microsoft.Win32;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;

namespace TombLib.Utils;

/// <summary>
/// Finds the folders where an install of the suite from before the user data moved kept its settings: the folder of the running executable, the
/// folder of the NSIS installer (its uninstall key), and the default folder of that installer.
/// </summary>
public static class LegacyInstallLocator
{
    /// <summary>The default install folder of the NSIS installer.</summary>
    public const string DefaultNsisFolder = @"C:\Tomb Editor";

    /// <summary>The uninstall key that the NSIS installer writes below <c>HKEY_LOCAL_MACHINE</c>.</summary>
    public const string NsisUninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\TombEditor";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Lists the folders to copy old settings from, in the order they are tried.
    /// </summary>
    /// <param name="programDirectory">The folder of the running executable: a build that was dropped over an old install reads its settings first.</param>
    /// <returns>The folders that exist, without repetition.</returns>
    public static IReadOnlyList<string> FindForCurrentMachine(string programDirectory)
        => Find(programDirectory, ReadNsisUninstallString(), DefaultNsisFolder, Directory.Exists);

    /// <summary>
    /// Lists the folders to copy old settings from, in the order they are tried.
    /// </summary>
    /// <param name="programDirectory">The folder of the running executable.</param>
    /// <param name="nsisUninstallString">The <c>UninstallString</c> of the NSIS uninstall key, or <see langword="null"/> when there is none.</param>
    /// <param name="defaultFolder">The default install folder of the NSIS installer, or <see langword="null"/> to leave it out.</param>
    /// <param name="folderExists">Tells whether a folder exists.</param>
    /// <returns>The folders that exist, without repetition (compared without regard to case or to a trailing separator).</returns>
    public static IReadOnlyList<string> Find(string programDirectory, string? nsisUninstallString, string? defaultFolder, Func<string, bool> folderExists)
        => Collect([programDirectory, GetFolderOfUninstaller(nsisUninstallString), defaultFolder], folderExists);

    /// <summary>
    /// Lists the folders where the NSIS installer of this machine put the suite: the folder of its uninstall key, then its default folder.
    /// </summary>
    /// <returns>The folders that exist, without repetition.</returns>
    public static IReadOnlyList<string> FindNsisFoldersForCurrentMachine()
        => FindNsisFolders(ReadNsisUninstallString(), DefaultNsisFolder, Directory.Exists);

    /// <summary>
    /// Lists the folders where the NSIS installer put the suite: the folder of its uninstall key, then its default folder.
    /// </summary>
    /// <param name="nsisUninstallString">The <c>UninstallString</c> of the NSIS uninstall key, or <see langword="null"/> when there is none.</param>
    /// <param name="defaultFolder">The default install folder of the NSIS installer, or <see langword="null"/> to leave it out.</param>
    /// <param name="folderExists">Tells whether a folder exists.</param>
    /// <returns>The folders that exist, without repetition (compared without regard to case or to a trailing separator).</returns>
    public static IReadOnlyList<string> FindNsisFolders(string? nsisUninstallString, string? defaultFolder, Func<string, bool> folderExists)
        => Collect([GetFolderOfUninstaller(nsisUninstallString), defaultFolder], folderExists);

    private static IReadOnlyList<string> Collect(string?[] candidates, Func<string, bool> folderExists)
    {
        var found = new List<string>();

        foreach (string? candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate) || !Path.IsPathFullyQualified(candidate))
                continue;

            string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidate));

            if (found.Any(existing => existing.Equals(folder, StringComparison.OrdinalIgnoreCase)))
                continue;

            if (folderExists(folder))
                found.Add(folder);
        }

        return found;
    }

    /// <summary>
    /// Gets the install folder from the <c>UninstallString</c> of the NSIS installer, <c>"C:\Tomb Editor\uninstall.exe"</c>, quoted or not.
    /// </summary>
    /// <param name="uninstallString">The value, or <see langword="null"/>.</param>
    /// <returns>The folder of the uninstaller, or <see langword="null"/> when the value names none.</returns>
    public static string? GetFolderOfUninstaller(string? uninstallString)
    {
        if (string.IsNullOrWhiteSpace(uninstallString))
            return null;

        string value = uninstallString.Trim();

        if (value.StartsWith('"'))
        {
            int end = value.IndexOf('"', 1);
            value = end > 1 ? value[1..end] : value.Trim('"');
        }

        try
        {
            return Path.IsPathFullyQualified(value) ? Path.GetDirectoryName(value) : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    // The installer is a 32-bit program, so most of its builds wrote to the 32-bit view; the builds of June 2025 asked for the 64-bit view.
    private static string? ReadNsisUninstallString()
    {
        foreach (RegistryView view in (RegistryView[])[RegistryView.Registry64, RegistryView.Registry32])
        {
            try
            {
                using RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                using RegistryKey? key = baseKey.OpenSubKey(NsisUninstallKey);

                if (key?.GetValue("UninstallString") is string value && !string.IsNullOrWhiteSpace(value))
                    return value;
            }
            catch (Exception exception) when (exception is UnauthorizedAccessException or SecurityException or IOException)
            {
                s_logger.Info(exception, "The uninstall key of the old installer could not be read.");
            }
        }

        return null;
    }
}
