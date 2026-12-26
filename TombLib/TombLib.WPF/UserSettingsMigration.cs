using NLog;
using System;
using System.Configuration;
using System.IO;
using System.Linq;
using TombLib.Utils;

namespace TombLib.WPF;

/// <summary>
/// Keeps the user settings of an application (<c>Properties.Settings</c>, such as the list of recent files) across updates and installs.
/// </summary>
/// <remarks>
/// .NET keeps them in <c>%LocalAppData%\&lt;Company&gt;\&lt;Exe&gt;_Url_&lt;hash of the exe path&gt;\&lt;version&gt;\user.config</c>, so every new
/// version and every new install folder starts with none. When this version has no file, the newest file of an earlier version or an earlier
/// install folder of the same executable is copied in, before the settings are first read.
/// </remarks>
public static class UserSettingsMigration
{
    private const string FileName = "user.config";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Copies the newest earlier <c>user.config</c> of this executable when this version has none. A failure is logged and changes nothing. A run
    /// whose user data is isolated (<see cref="SuiteUserData.EnvironmentVariable"/>, a test or a trial run) copies nothing.
    /// </summary>
    /// <returns><see langword="true"/> when a file was copied.</returns>
    public static bool CopyLatestWhenMissing()
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(SuiteUserData.EnvironmentVariable)))
            return false;

        try
        {
            string current = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.PerUserRoamingAndLocal).FilePath;
            string executable = Path.GetFileName(Environment.ProcessPath ?? string.Empty);

            return CopyLatestWhenMissing(current, executable);
        }
        catch (Exception exception) when (exception is ConfigurationErrorsException or IOException or UnauthorizedAccessException)
        {
            s_logger.Warn(exception, "The user settings of an earlier version could not be copied.");

            return false;
        }
    }

    /// <summary>
    /// Copies the newest earlier <c>user.config</c> of an executable when the given one does not exist.
    /// </summary>
    /// <param name="currentFile">The <c>user.config</c> of this version.</param>
    /// <param name="executableName">The file name of the executable, such as <c>TombEditor.exe</c>.</param>
    /// <returns><see langword="true"/> when a file was copied.</returns>
    internal static bool CopyLatestWhenMissing(string currentFile, string executableName)
    {
        if (File.Exists(currentFile))
            return false;

        string? latest = FindLatest(currentFile, executableName);

        if (latest is null)
            return false;

        Directory.CreateDirectory(Path.GetDirectoryName(currentFile) ?? currentFile);
        File.Copy(latest, currentFile);

        s_logger.Info("Copied the user settings of an earlier version from {0}.", latest);

        return true;
    }

    /// <summary>
    /// Finds the newest <c>user.config</c> of an executable in the company folder of the given file, other than the given file itself.
    /// </summary>
    /// <param name="currentFile">The <c>user.config</c> of this version.</param>
    /// <param name="executableName">The file name of the executable.</param>
    /// <returns>The newest file, or <see langword="null"/> when there is none.</returns>
    internal static string? FindLatest(string currentFile, string executableName)
    {
        // <company>\<exe>_Url_<hash>\<version>\user.config
        string? companyFolder = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(currentFile)));

        if (string.IsNullOrEmpty(executableName) || companyFolder is null || !Directory.Exists(companyFolder))
            return null;

        return Directory.EnumerateDirectories(companyFolder, executableName + "_*")
            .SelectMany(folder => Directory.EnumerateFiles(folder, FileName, SearchOption.AllDirectories))
            .Where(file => !string.Equals(Path.GetFullPath(file), Path.GetFullPath(currentFile), StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
    }
}
