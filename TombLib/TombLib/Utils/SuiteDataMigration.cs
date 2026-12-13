#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TombLib.Utils;

/// <summary>
/// Copies the settings of an old install into the user data folders of the suite (<see cref="SuiteUserData"/>) on the first start of each tool.
/// </summary>
/// <remarks>
/// <para>
/// The old installs kept the settings in their install folder: <c>Configs\&lt;Tool&gt;Configuration.xml</c> (and, before version 1.3,
/// <c>&lt;Tool&gt;Configuration.xml</c> beside the executable), <c>Configs\SuiteTheme.json</c>, <c>Configs\Themes</c> and
/// <c>Configs\GeometryIO</c>. The preview of the WPF TombIDE kept its folder in <c>%AppData%\TombIDE\WpfPreview</c>.
/// </para>
/// <para>
/// Each folder is migrated once: a marker file records that it was, so a file that the user deletes later does not come back. A file is
/// copied, never moved, and never written over: the old install may still be in use, and its folder may be read-only.
/// </para>
/// </remarks>
public sealed class SuiteDataMigration
{
    /// <summary>The name of the marker file that records that a folder was migrated.</summary>
    public const string MarkerFileName = "Migrated.txt";

    /// <summary>
    /// The environment variable that names the one old install folder to copy from, in place of the folder of the old installer and its default
    /// folder; the preview of TombIDE is not copied then. Tests and trial runs use it, so they never read a real install.
    /// </summary>
    public const string LegacyInstallEnvironmentVariable = "TOMBEDITOR_LEGACY_INSTALL_DIR";

    private const string ConfigsFolderName = "Configs";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
    private static readonly object s_gate = new();
    private static readonly HashSet<string> s_migratedTools = new(StringComparer.OrdinalIgnoreCase);

    private readonly string _root;
    private readonly IReadOnlyList<string> _legacyInstallFolders;
    private readonly string? _legacyTombIdeFolder;

    /// <summary>
    /// Creates the migration.
    /// </summary>
    /// <param name="root">The root of the user data (<see cref="SuiteUserData.Root"/>).</param>
    /// <param name="legacyInstallFolders">The old install folders, in the order they are tried (<see cref="LegacyInstallLocator"/>).</param>
    /// <param name="legacyTombIdeFolder">The folder of the preview of the WPF TombIDE, or <see langword="null"/>.</param>
    public SuiteDataMigration(string root, IReadOnlyList<string> legacyInstallFolders, string? legacyTombIdeFolder)
    {
        _root = root;
        _legacyInstallFolders = legacyInstallFolders;
        _legacyTombIdeFolder = legacyTombIdeFolder;
    }

    /// <summary>Gets the folder of the preview of the WPF TombIDE, where it kept its settings before they moved below <see cref="SuiteUserData.Root"/>.</summary>
    public static string LegacyTombIdePreviewFolder
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TombIDE", "WpfPreview");

    /// <summary>
    /// Migrates the folder of a tool and the shared folder, once per process, for the user that runs it. A failure is logged and never stops the tool.
    /// </summary>
    /// <param name="tool">The folder name of the tool, such as <see cref="SuiteUserData.TombEditor"/>.</param>
    public static void EnsureMigrated(string tool)
    {
        lock (s_gate)
        {
            if (!s_migratedTools.Add(tool))
                return;

            try
            {
                SuiteDataMigration migration = CreateForCurrentUser();

                migration.MigrateShared();
                migration.MigrateTool(tool);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                s_logger.Warn(exception, "The settings of an old install could not be copied for {0}.", tool);
            }
        }
    }

    /// <summary>
    /// Creates the migration of the user that runs the process, from the old install folders of this machine (<see cref="LegacyInstallLocator"/>) or the
    /// one that <see cref="LegacyInstallEnvironmentVariable"/> names.
    /// </summary>
    /// <returns>The migration.</returns>
    public static SuiteDataMigration CreateForCurrentUser()
    {
        string? named = Environment.GetEnvironmentVariable(LegacyInstallEnvironmentVariable);

        if (string.IsNullOrWhiteSpace(named))
            return new SuiteDataMigration(SuiteUserData.Root, LegacyInstallLocator.FindForCurrentMachine(AppContext.BaseDirectory), LegacyTombIdePreviewFolder);

        IReadOnlyList<string> folders = LegacyInstallLocator.Find(AppContext.BaseDirectory, null, named.Trim().Trim('"'), Directory.Exists);

        return new SuiteDataMigration(SuiteUserData.Root, folders, null);
    }

    /// <summary>
    /// Migrates the folder of one tool, unless it was migrated before.
    /// </summary>
    /// <param name="tool">The folder name of the tool.</param>
    /// <returns>The files that were copied, as full paths of the copies.</returns>
    public IReadOnlyList<string> MigrateTool(string tool)
    {
        string folder = Path.Combine(_root, tool);

        if (IsMigrated(folder))
            return [];

        Directory.CreateDirectory(folder);

        List<string> copied = [];

        if (tool.Equals(SuiteUserData.TombIDE, StringComparison.OrdinalIgnoreCase))
        {
            if (_legacyTombIdeFolder is not null && Directory.Exists(_legacyTombIdeFolder))
                CopyTree(_legacyTombIdeFolder, folder, copied);
        }
        else
        {
            string configName = tool + "Configuration.xml";
            string? source = FindFirst(installFolder => [Path.Combine(installFolder, ConfigsFolderName, configName), Path.Combine(installFolder, configName)], File.Exists);

            if (source is not null)
                CopyFile(source, Path.Combine(folder, configName), copied);
        }

        WriteMarker(folder, copied);

        return copied;
    }

    /// <summary>
    /// Migrates the shared folder (the suite theme, the user themes and the geometry presets), unless it was migrated before.
    /// </summary>
    /// <returns>The files that were copied, as full paths of the copies.</returns>
    public IReadOnlyList<string> MigrateShared()
    {
        string folder = Path.Combine(_root, SuiteUserData.SharedFolderName);

        if (IsMigrated(folder))
            return [];

        Directory.CreateDirectory(folder);

        List<string> copied = [];

        string? suiteTheme = FindFirst(installFolder => [Path.Combine(installFolder, ConfigsFolderName, "SuiteTheme.json")], File.Exists);

        if (suiteTheme is not null)
            CopyFile(suiteTheme, Path.Combine(folder, "SuiteTheme.json"), copied);

        foreach (string name in new[] { "Themes", "GeometryIO" })
        {
            string? source = FindFirst(installFolder => [Path.Combine(installFolder, ConfigsFolderName, name)], Directory.Exists);

            if (source is not null)
                CopyTree(source, Path.Combine(folder, name), copied);
        }

        WriteMarker(folder, copied);

        return copied;
    }

    private static bool IsMigrated(string folder)
        => File.Exists(Path.Combine(folder, MarkerFileName));

    private string? FindFirst(Func<string, string[]> candidatesOf, Func<string, bool> exists)
        => _legacyInstallFolders.SelectMany(candidatesOf).FirstOrDefault(exists);

    private static void CopyTree(string source, string destination, List<string> copied)
    {
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            CopyFile(file, Path.Combine(destination, Path.GetRelativePath(source, file)), copied);
    }

    private static void CopyFile(string source, string destination, List<string> copied)
    {
        if (File.Exists(destination))
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(destination) ?? destination);
        File.Copy(source, destination);
        copied.Add(destination);

        s_logger.Info("Copied the old setting {0} to {1}.", source, destination);
    }

    private static void WriteMarker(string folder, IReadOnlyList<string> copied)
    {
        var lines = new List<string> { "Settings of an old install copied on " + DateTime.UtcNow.ToString("u") + "." };
        lines.AddRange(copied);

        File.WriteAllLines(Path.Combine(folder, MarkerFileName), lines);
    }
}
