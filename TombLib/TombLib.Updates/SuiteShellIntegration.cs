using Nickelony.Toolkit.FileAssociation;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace TombLib.Updates;

/// <summary>
/// What an install of the suite tells Windows, for the current user only and without administrator rights: the file types the tools open, and the
/// Start menu shortcuts of the tools other than Tomb Editor (Velopack makes the shortcuts of the main executable itself).
/// </summary>
/// <remarks>
/// The install hook registers them and so does every update hook, so the paths follow the install. The uninstall hook removes them. A failure is
/// logged and never fails the install.
/// </remarks>
public static class SuiteShellIntegration
{
    /// <summary>
    /// The environment variable that turns the registration off: when it is set to anything, the hooks write nothing to the registry or the Start
    /// menu. A trial install on a developer machine sets it, so it never changes the file types of the user.
    /// </summary>
    public const string SkipEnvironmentVariable = "TOMBEDITOR_SKIP_SHELL_INTEGRATION";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static bool IsSkipped
        => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(SkipEnvironmentVariable));

    /// <summary>
    /// Gets the file types of the suite: the extension, the tool that opens it, the description and the icon in <c>Resources</c>.
    /// </summary>
    public static IReadOnlyList<(string Extension, SuiteApp App, string Description, string IconFile)> FileTypes { get; } =
    [
        (".prj2", SuiteApp.TombEditor, "TombEditor Project File", "te_file.ico"),
        (".wad2", SuiteApp.WadTool, "Wad2 Object File", "wt_file.ico"),
        (".trproj", SuiteApp.TombIDE, "TombIDE Project File", "tide_file.ico")
    ];

    /// <summary>Gets the tools that get a Start menu shortcut from the suite.</summary>
    public static IReadOnlyList<SuiteApp> ShortcutApps { get; } = [SuiteApp.WadTool, SuiteApp.SoundTool, SuiteApp.TombIDE];

    /// <summary>
    /// Registers the file types and the shortcuts for the install folder.
    /// </summary>
    /// <param name="installFolder">The folder of the executables.</param>
    public static void Register(string installFolder)
    {
        if (IsSkipped)
            return;

        var service = new FileAssociationService();

        foreach (var (extension, app, description, iconFile) in FileTypes)
        {
            try
            {
                FileAssociationResult result = service.Set(new FileAssociationRequest
                {
                    Extension = extension,
                    ExecutablePath = Path.Combine(installFolder, app.ExecutableName),
                    Description = description,
                    IconPath = Path.Combine(installFolder, "Resources", iconFile)
                });

                if (result.Outcome is FileAssociationOutcome.Failed)
                    s_logger.Warn(result.Exception, "{0} could not be associated with {1}: {2}", extension, app.DisplayName, result.Message);
            }
            catch (Exception exception) when (IsShellFailure(exception))
            {
                s_logger.Warn(exception, "{0} could not be associated with {1}.", extension, app.DisplayName);
            }
        }

        foreach (SuiteApp app in ShortcutApps)
        {
            string shortcut = GetShortcutPath(app);

            try
            {
                // A shortcut of the same name that another install made stays as it is.
                if (File.Exists(shortcut) && !IsOwnShortcut(shortcut, installFolder))
                {
                    s_logger.Info("The shortcut {0} belongs to another program and stays.", shortcut);
                    continue;
                }

                ShellShortcut.Create(shortcut, Path.Combine(installFolder, app.ExecutableName), installFolder, app.DisplayName, app.AppUserModelId);
            }
            catch (Exception exception) when (IsShellFailure(exception))
            {
                s_logger.Warn(exception, "The shortcut of {0} could not be created.", app.DisplayName);
            }
        }
    }

    /// <summary>
    /// Removes the file types and the shortcuts of the install folder. A file type that another program took is left alone.
    /// </summary>
    /// <param name="installFolder">The folder of the executables.</param>
    public static void Unregister(string installFolder)
    {
        if (IsSkipped)
            return;

        var service = new FileAssociationService();

        foreach (var (extension, app, _, _) in FileTypes)
        {
            try
            {
                FileAssociationResult result = service.Clear(extension, Path.Combine(installFolder, app.ExecutableName), null);

                if (result.Outcome is FileAssociationOutcome.Failed)
                    s_logger.Warn(result.Exception, "{0} could not be released by {1}: {2}", extension, app.DisplayName, result.Message);
            }
            catch (Exception exception) when (IsShellFailure(exception))
            {
                s_logger.Warn(exception, "{0} could not be released by {1}.", extension, app.DisplayName);
            }
        }

        foreach (SuiteApp app in ShortcutApps)
        {
            string shortcut = GetShortcutPath(app);

            try
            {
                if (File.Exists(shortcut) && IsOwnShortcut(shortcut, installFolder))
                    File.Delete(shortcut);
            }
            catch (Exception exception) when (IsShellFailure(exception))
            {
                s_logger.Warn(exception, "The shortcut of {0} could not be deleted.", app.DisplayName);
            }
        }
    }

    /// <summary>
    /// Gets the Start menu shortcut of a tool, in the Programs folder of the current user, beside the one Velopack makes for Tomb Editor.
    /// </summary>
    /// <param name="app">The tool.</param>
    /// <returns>The path of the <c>.lnk</c> file.</returns>
    public static string GetShortcutPath(SuiteApp app)
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), app.DisplayName + ".lnk");

    /// <summary>
    /// Tells whether a shortcut starts a program of the install folder.
    /// </summary>
    /// <param name="target">The target of the shortcut, or <see langword="null"/>.</param>
    /// <param name="installFolder">The folder of the executables.</param>
    /// <returns><see langword="true"/> when the target lies in the install folder.</returns>
    internal static bool IsInFolder(string? target, string installFolder)
    {
        if (string.IsNullOrEmpty(target))
            return false;

        string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installFolder)) + Path.DirectorySeparatorChar;

        return Path.GetFullPath(target).StartsWith(folder, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsOwnShortcut(string shortcut, string installFolder)
        => IsInFolder(ShellShortcut.GetTarget(shortcut), installFolder);

    // The failures of the registry, the file system and the shell objects, which never stop the other entries.
    private static bool IsShellFailure(Exception exception)
        => exception is IOException or UnauthorizedAccessException or COMException or InvalidCastException or ArgumentException;
}
