#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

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
/// <para>
/// Whichever tool starts first migrates what every tool needs (the shared folder, the folder of each tool, and the raw settings files of the old
/// TombIDE, which TombIDE imports into its own stores on its first start): Tomb Editor's offer to remove an old install deletes its <c>Configs</c>
/// folder, so nothing may wait for a tool that has not run yet (<see cref="FindIncompleteMigrations"/> tells which folders are not done).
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

    /// <summary>
    /// The name of the folder below the folder of TombIDE (<see cref="SuiteUserData.TombIDE"/>) that holds the raw settings files of the old
    /// TombIDE (<see cref="TombIdeLegacyFiles"/>), copied as they were, until TombIDE imports them into its own stores.
    /// </summary>
    public const string TombIdeLegacyFolderName = "Legacy";

    private const string ConfigsFolderName = "Configs";
    private const string ThemesFolderName = "Themes";
    private const string GeometryIOFolderName = "GeometryIO";
    private const string CacheFolderName = "Cache";
    private const string SuiteThemeFileName = "SuiteTheme.json";
    private const string MutexName = @"Local\TombEditor.SuiteDataMigration";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();
    private static readonly object s_gate = new();
    private static readonly string[] s_tools = [SuiteUserData.TombEditor, SuiteUserData.WadTool, SuiteUserData.SoundTool, SuiteUserData.TombIDE];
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

    /// <summary>Gets the settings files of the old TombIDE that <see cref="MigrateTombIdeLegacy"/> copies: the list of projects and the configuration.</summary>
    public static IReadOnlyList<string> TombIdeLegacyFiles { get; } = ["TombIDEProjects.xml", "TombIDEConfiguration.xml"];

    /// <summary>Gets the folder of the preview of the WPF TombIDE, where it kept its settings before they moved below <see cref="SuiteUserData.Root"/>.</summary>
    public static string LegacyTombIdePreviewFolder
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TombIDE", "WpfPreview");

    /// <summary>
    /// Migrates the folder of a tool and the shared folder, once per process, for the user that runs it. A failure is logged and never stops the tool.
    /// </summary>
    /// <remarks>
    /// Tools that start together (TombIDE starts Tomb Editor and WadTool) take turns through a lock of the user session, so they never copy one file
    /// at once.
    /// </remarks>
    /// <param name="tool">The folder name of the tool, such as <see cref="SuiteUserData.TombEditor"/>, or <see langword="null"/> for the shared folder only.</param>
    public static void EnsureMigrated(string? tool)
    {
        lock (s_gate)
        {
            if (!s_migratedTools.Add(tool ?? string.Empty))
                return;

            using var mutex = new Mutex(false, MutexName);
            bool owned = false;

            try
            {
                try
                {
                    owned = mutex.WaitOne(TimeSpan.FromSeconds(30));
                }
                catch (AbandonedMutexException)
                {
                    owned = true;
                }

                CreateForCurrentUser().MigrateAll(tool);
            }
            finally
            {
                if (owned)
                    mutex.ReleaseMutex();
            }
        }
    }

    /// <summary>
    /// Creates the migration of the user that runs the process, from the old install folders of this machine (<see cref="LegacyInstallLocator"/>).
    /// </summary>
    /// <remarks>
    /// A root that <see cref="SuiteUserData.EnvironmentVariable"/> names is a test or a trial run: it copies from the program folder and from the folder
    /// that <see cref="LegacyInstallEnvironmentVariable"/> names, and never from the installs of the machine or the preview of TombIDE.
    /// </remarks>
    /// <returns>The migration.</returns>
    public static SuiteDataMigration CreateForCurrentUser()
    {
        string? named = Environment.GetEnvironmentVariable(LegacyInstallEnvironmentVariable);
        bool isolated = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(SuiteUserData.EnvironmentVariable));

        if (string.IsNullOrWhiteSpace(named) && !isolated)
            return new SuiteDataMigration(SuiteUserData.Root, LegacyInstallLocator.FindForCurrentMachine(AppContext.BaseDirectory), LegacyTombIdePreviewFolder);

        IReadOnlyList<string> folders = LegacyInstallLocator.Find(AppContext.BaseDirectory, null, named?.Trim().Trim('"'), Directory.Exists);

        return new SuiteDataMigration(SuiteUserData.Root, folders, null);
    }

    /// <summary>
    /// Migrates everything that the tools of the suite need, each part unless it was migrated before: the shared folder, the folder of the given tool, then
    /// the folders of the other tools and the settings files of the old TombIDE. The tool that starts first does the work of the others too, because the
    /// old install may be removed before they ever start. A part that fails is logged and tried again on the next start; the others still run.
    /// </summary>
    /// <param name="tool">The folder name of the tool that starts, or <see langword="null"/> for the shared folder and the other tools only.</param>
    public void MigrateAll(string? tool)
    {
        RunStep(() => MigrateShared(), "the shared folder");

        if (tool is not null)
            RunStep(() => MigrateTool(tool), tool);

        foreach (string other in s_tools.Where(name => !name.Equals(tool, StringComparison.OrdinalIgnoreCase)))
            RunStep(() => MigrateTool(other), other);

        RunStep(() => MigrateTombIdeLegacy(), "the settings files of the old TombIDE");
    }

    /// <summary>
    /// Migrates the folder of one tool, unless it was migrated before.
    /// </summary>
    /// <param name="tool">The folder name of the tool.</param>
    /// <returns>The files that were copied, as full paths of the copies.</returns>
    /// <exception cref="IOException">A file could not be copied; the folder is tried again on the next start.</exception>
    public IReadOnlyList<string> MigrateTool(string tool)
    {
        string folder = Path.Combine(_root, tool);

        if (IsMigrated(folder))
            return [];

        Directory.CreateDirectory(folder);

        var copy = new CopyRun();

        if (tool.Equals(SuiteUserData.TombIDE, StringComparison.OrdinalIgnoreCase))
        {
            // The preview kept its own themes; they join the themes that the tools share. Its cache of extracted themes is made again.
            if (_legacyTombIdeFolder is not null && Directory.Exists(_legacyTombIdeFolder))
            {
                copy.CopyTree(_legacyTombIdeFolder, folder, skippedFolders: [ThemesFolderName, CacheFolderName]);
                copy.CopyTree(Path.Combine(_legacyTombIdeFolder, ThemesFolderName), Path.Combine(_root, SuiteUserData.SharedFolderName, ThemesFolderName));
            }
        }
        else
        {
            string configName = tool + "Configuration.xml";
            string? source = FindFirst(installFolder => [Path.Combine(installFolder, ConfigsFolderName, configName), Path.Combine(installFolder, configName)], File.Exists);

            if (source is not null)
                copy.CopyFile(source, Path.Combine(folder, configName));
        }

        copy.Finish(folder);

        return copy.Copied;
    }

    /// <summary>
    /// Copies the settings files of the old TombIDE (<see cref="TombIdeLegacyFiles"/>) as they are into the <see cref="TombIdeLegacyFolderName"/> folder
    /// of TombIDE, unless that was done before. TombIDE imports them from there, so they survive the removal of the old install.
    /// </summary>
    /// <returns>The files that were copied, as full paths of the copies.</returns>
    /// <exception cref="IOException">A file could not be copied; the folder is tried again on the next start.</exception>
    public IReadOnlyList<string> MigrateTombIdeLegacy()
    {
        string folder = GetTombIdeLegacyFolder(_root);

        if (IsMigrated(folder))
            return [];

        Directory.CreateDirectory(folder);

        var copy = new CopyRun();

        foreach (string name in TombIdeLegacyFiles)
        {
            string? source = FindFirst(installFolder => [Path.Combine(installFolder, ConfigsFolderName, name), Path.Combine(installFolder, name)], File.Exists);

            if (source is not null)
                copy.CopyFile(source, Path.Combine(folder, name));
        }

        copy.Finish(folder);

        return copy.Copied;
    }

    /// <summary>
    /// Gets the folder that holds the raw settings files of the old TombIDE.
    /// </summary>
    /// <param name="root">The root of the user data (<see cref="SuiteUserData.Root"/>).</param>
    /// <returns>The folder; it is not created.</returns>
    public static string GetTombIdeLegacyFolder(string root)
        => Path.Combine(root, SuiteUserData.TombIDE, TombIdeLegacyFolderName);

    /// <summary>
    /// Migrates the shared folder (the suite theme, the user themes and the geometry presets), unless it was migrated before.
    /// </summary>
    /// <returns>The files that were copied, as full paths of the copies.</returns>
    /// <exception cref="IOException">A file could not be copied; the folder is tried again on the next start.</exception>
    public IReadOnlyList<string> MigrateShared()
    {
        string folder = Path.Combine(_root, SuiteUserData.SharedFolderName);

        if (IsMigrated(folder))
            return [];

        Directory.CreateDirectory(folder);

        var copy = new CopyRun();
        string? suiteTheme = FindFirst(installFolder => [Path.Combine(installFolder, ConfigsFolderName, SuiteThemeFileName)], File.Exists);

        if (suiteTheme is not null)
            copy.CopyFile(suiteTheme, Path.Combine(folder, SuiteThemeFileName));

        foreach (string name in (string[])[ThemesFolderName, GeometryIOFolderName])
        {
            string? source = FindFirst(installFolder => [Path.Combine(installFolder, ConfigsFolderName, name)], IsFolderWithFiles);

            if (source is not null)
                copy.CopyTree(source, Path.Combine(folder, name));
        }

        copy.Finish(folder);

        return copy.Copied;
    }

    private static void RunStep(Action step, string what)
    {
        try
        {
            step();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Warn(exception, "The settings of an old install could not all be copied for {0}; the next start tries again.", what);
        }
    }

    /// <summary>
    /// Tells whether the settings of an old install were copied for a tool and for the shared folder: their markers are in the user data.
    /// </summary>
    /// <param name="root">The root of the user data (<see cref="SuiteUserData.Root"/>).</param>
    /// <param name="tool">The folder name of the tool.</param>
    /// <returns><see langword="true"/> when both folders were migrated.</returns>
    public static bool HasMigrated(string root, string tool)
        => IsMigrated(Path.Combine(root, SuiteUserData.SharedFolderName)) && IsMigrated(Path.Combine(root, tool));

    /// <summary>
    /// Lists the folders of the user data whose migration is not done: the shared folder, the folder of each tool and the settings files of the old
    /// TombIDE. Tomb Editor offers to remove an old install only when the list is empty, because the removal deletes what has not been copied.
    /// </summary>
    /// <param name="root">The root of the user data (<see cref="SuiteUserData.Root"/>).</param>
    /// <returns>The folders, relative to <paramref name="root"/>; empty when every migration is done.</returns>
    public static IReadOnlyList<string> FindIncompleteMigrations(string root)
    {
        string[] relative = [SuiteUserData.SharedFolderName, .. s_tools, Path.Combine(SuiteUserData.TombIDE, TombIdeLegacyFolderName)];

        return [.. relative.Where(name => !IsMigrated(Path.Combine(root, name)))];
    }

    private static bool IsMigrated(string folder)
        => File.Exists(Path.Combine(folder, MarkerFileName));

    private static bool IsFolderWithFiles(string folder)
        => Directory.Exists(folder) && Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Any();

    private string? FindFirst(Func<string, string[]> candidatesOf, Func<string, bool> exists)
        => _legacyInstallFolders.SelectMany(candidatesOf).FirstOrDefault(exists);

    // The files of one folder: what was copied, and whether a file failed, which keeps the marker away so the next start tries again.
    private sealed class CopyRun
    {
        private Exception? _failure;

        public List<string> Copied { get; } = [];

        public void CopyTree(string source, string destination, IReadOnlyCollection<string>? skippedFolders = null)
        {
            if (!Directory.Exists(source))
                return;

            foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(source, file);
                string top = relative.Split(Path.DirectorySeparatorChar)[0];

                if (skippedFolders is not null && relative.Contains(Path.DirectorySeparatorChar) && skippedFolders.Contains(top, StringComparer.OrdinalIgnoreCase))
                    continue;

                CopyFile(file, Path.Combine(destination, relative));
            }
        }

        public void CopyFile(string source, string destination)
        {
            // A file that is already there is the user's (or another tool copied it first): it is never written over.
            if (File.Exists(destination))
                return;

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(destination) ?? destination);
                File.Copy(source, destination);
                Copied.Add(destination);

                s_logger.Info("Copied the old setting {0} to {1}.", source, destination);
            }
            catch (IOException) when (File.Exists(destination))
            {
                // Another tool copied it in the same instant.
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                s_logger.Warn(exception, "The old setting {0} could not be copied.", source);
                _failure ??= exception;
            }
        }

        public void Finish(string folder)
        {
            if (_failure is not null)
                throw new IOException("Not every old setting could be copied to " + folder + ".", _failure);

            var lines = new List<string> { "Settings of an old install copied on " + DateTime.UtcNow.ToString("u", CultureInfo.InvariantCulture) + "." };
            lines.AddRange(Copied);

            File.WriteAllLines(Path.Combine(folder, MarkerFileName), lines);
        }
    }
}
