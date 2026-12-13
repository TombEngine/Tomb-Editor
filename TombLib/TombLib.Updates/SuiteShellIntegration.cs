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

        foreach (SuiteApp app in ShortcutApps)
        {
            try
            {
                ShellShortcut.Create(GetShortcutPath(app), Path.Combine(installFolder, app.ExecutableName), installFolder, app.DisplayName, app.AppUserModelId);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or COMException)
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
            FileAssociationResult result = service.Clear(extension, Path.Combine(installFolder, app.ExecutableName), null);

            if (result.Outcome is FileAssociationOutcome.Failed)
                s_logger.Warn(result.Exception, "{0} could not be released by {1}: {2}", extension, app.DisplayName, result.Message);
        }

        foreach (SuiteApp app in ShortcutApps)
        {
            try
            {
                File.Delete(GetShortcutPath(app));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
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
}
