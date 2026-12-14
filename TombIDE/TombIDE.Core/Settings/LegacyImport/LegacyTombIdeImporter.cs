using NLog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Recents;
using TombLib.Utils;

namespace TombIDE.Core.Settings.LegacyImport;

/// <summary>
/// What the import of the settings of the old TombIDE did.
/// </summary>
/// <param name="AlreadyDone">Whether an earlier start did the import, so nothing was read.</param>
/// <param name="ProjectsRead">How many project paths the old list had.</param>
/// <param name="ProjectsAdded">How many of them were new to the list of the IDE.</param>
/// <param name="ConfigurationFound">Whether a configuration file of the old IDE was read.</param>
/// <param name="Deferred">Whether the copy of the old files into the Legacy folder is not known to be complete (it failed, or another tool is still copying), so what was there is imported but the import is not marked done and runs again on the next start.</param>
/// <param name="NotFirstRun">Whether the new IDE had a list of projects or settings of its own already, so nothing was imported and nothing of the user's was touched.</param>
public sealed record LegacyImportResult(bool AlreadyDone, int ProjectsRead, int ProjectsAdded, bool ConfigurationFound, bool Deferred = false, bool NotFirstRun = false);

/// <summary>
/// Imports the list of projects and the settings of the old TombIDE (<c>TombIDEProjects.xml</c> and <c>TombIDEConfiguration.xml</c>) into the stores of the new IDE on its first start,
/// once, without overwriting anything that the new IDE has already.
/// </summary>
/// <remarks>
/// <para>
/// The suite copies the two files untouched into the <c>Legacy</c> folder of TombIDE in the user data (<see cref="SuiteDataMigration.MigrateTombIdeLegacy"/>) when the first tool of the
/// suite starts, so they survive the removal of the old install, which deletes its <c>Configs</c> folder. They are read from there; when a file is not there, the copy that the removal of
/// the old install kept in the documents of the user (<see cref="OldInstallScanner.BackupFolderName"/>) is the source.
/// </para>
/// <para>
/// It runs only on a true first run of the new IDE: no list of projects and no <c>IdeSettings.json</c> of its own yet. Someone who used the new IDE already keeps exactly what they have
/// (no project that they removed comes back, and the new setting "Open the last project at startup" is not switched on for them). A first run that could not finish (see
/// <see cref="LegacyImportResult.Deferred"/>) leaves <see cref="PendingFileName"/>, so the next start goes on as a first run although the first part is in the stores by then.
/// </para>
/// <para>
/// The projects are merged into the list by their folder, so a project that is on the list stays one entry. A project whose file is not there is still listed: the start page shows it as
/// not available, which is how it shows any project on a drive that is not connected. Each setting is applied only where the new IDE has no value of its own yet.
/// </para>
/// </remarks>
public sealed class LegacyTombIdeImporter
{
	/// <summary>The name of the file in the configuration folder that records that the import was done.</summary>
	public const string MarkerFileName = "LegacyImport.txt";

	/// <summary>The name of the file in the configuration folder that records that a first run began and has not finished.</summary>
	public const string PendingFileName = "LegacyImport.pending";

	private const string ProjectExtension = ".trproj";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IRecentProjectsStore _recents;
	private readonly IIdeSettingsStore _settings;
	private readonly string _marker;
	private readonly string _pending;
	private readonly string _settingsFile;

	/// <summary>
	/// Creates the importer.
	/// </summary>
	/// <param name="recents">The list of projects of the IDE.</param>
	/// <param name="settings">The settings of the IDE.</param>
	/// <param name="configDirectory">The configuration folder, which holds the record that the import was done.</param>
	public LegacyTombIdeImporter(IRecentProjectsStore recents, IIdeSettingsStore settings, string configDirectory)
	{
		_recents = recents;
		_settings = settings;
		_marker = Path.Combine(configDirectory, MarkerFileName);
		_pending = Path.Combine(configDirectory, PendingFileName);
		_settingsFile = Path.Combine(configDirectory, IdeSettingsStore.FileName);
	}

	/// <summary>
	/// Imports what the old IDE left, unless an earlier start did.
	/// </summary>
	/// <param name="legacyFolder">The <c>Legacy</c> folder of TombIDE in the user data (<see cref="SuiteDataMigration.GetTombIdeLegacyFolder"/>).</param>
	/// <param name="documentsFolder">The documents of the user, where the removal of an old install keeps the files that it would delete; <see langword="null"/> to look nowhere else.</param>
	/// <param name="cancellationToken">A token that cancels the import before the next store is changed.</param>
	/// <returns>What was imported.</returns>
	/// <exception cref="IOException">A file or a store could not be read or written now; the import is tried again on the next start.</exception>
	public async Task<LegacyImportResult> ImportAsync(string legacyFolder, string? documentsFolder, CancellationToken cancellationToken = default)
	{
		if (File.Exists(_marker))
			return new LegacyImportResult(AlreadyDone: true, 0, 0, ConfigurationFound: false);

		if (!File.Exists(_pending) && !await IsFirstRunAsync(cancellationToken).ConfigureAwait(false))
		{
			await MarkDoneAsync("The new TombIDE had a list of projects or settings already, so nothing of the old one was imported.", cancellationToken).ConfigureAwait(false);

			s_logger.Info("The old TombIDE settings are not imported: the new IDE has its own list of projects or settings already.");

			return new LegacyImportResult(AlreadyDone: false, 0, 0, ConfigurationFound: false, NotFirstRun: true);
		}

		_ = Directory.CreateDirectory(Path.GetDirectoryName(_marker) ?? ".");
		await File.WriteAllTextAsync(_pending, "A first run of the new TombIDE began importing the old settings.", cancellationToken).ConfigureAwait(false);

		IReadOnlyList<string> backups = documentsFolder is null ? [] : FindBackupFolders(documentsFolder);
		string? listFile = FindSource(SuiteDataMigration.TombIdeLegacyFiles[0], legacyFolder, backups);
		string? configFile = FindSource(SuiteDataMigration.TombIdeLegacyFiles[1], legacyFolder, backups);
		IReadOnlyList<string>? projects = listFile is null ? null : LegacyTombIdeReader.ReadProjects(listFile);
		LegacyTombIdeConfiguration? configuration = configFile is null ? null : LegacyTombIdeReader.ReadConfiguration(configFile);

		int added = await AddProjectsAsync(projects ?? [], cancellationToken).ConfigureAwait(false);

		if (configuration is not null)
			_ = await _settings.UpdateAsync(current => Merge(current, configuration, File.Exists), cancellationToken).ConfigureAwait(false);

		// The copy into the Legacy folder is complete when the suite wrote its marker (a failed copy, a locked file or a tool that is still copying leaves none); a file of the documents is a
		// complete source of its own. Otherwise what is there was imported, and the import is not marked, so the next start reads the files that the next copy brings.
		bool complete = File.Exists(Path.Combine(legacyFolder, SuiteDataMigration.MarkerFileName)) || IsFromBackup(listFile, legacyFolder) || IsFromBackup(configFile, legacyFolder);

		if (!complete)
		{
			s_logger.Warn("The copy of the old TombIDE files into {0} is not complete; what is there was imported and the import runs again on the next start.", legacyFolder);

			return new LegacyImportResult(AlreadyDone: false, projects?.Count ?? 0, added, configuration is not null, Deferred: true);
		}

		await MarkDoneAsync("The settings of the old TombIDE were imported.", cancellationToken).ConfigureAwait(false);

		s_logger.Info("Imported the old TombIDE settings: {0} of {1} projects are new, configuration found: {2}.", added, projects?.Count ?? 0, configuration is not null);

		return new LegacyImportResult(AlreadyDone: false, projects?.Count ?? 0, added, configuration is not null);
	}

	/// <summary>
	/// Applies the settings of the old IDE to the settings of the new one, field by field, only where the new one has no value yet.
	/// </summary>
	/// <param name="current">The settings of the IDE now.</param>
	/// <param name="old">The settings of the old IDE.</param>
	/// <param name="fileExists">Tells whether a program or a project file exists.</param>
	/// <returns>The merged settings.</returns>
	public static IdeSettings Merge(IdeSettings current, LegacyTombIdeConfiguration old, Func<string, bool> fileExists)
	{
		IdeSettings result = current;

		// A pinned program that is gone (it lay in an install that was removed) is not carried over.
		string[] pinned = [.. old.PinnedProgramPaths.Where(fileExists)];

		if (current.SidebarShortcuts is null && pinned.Length > 0)
			result = result with { SidebarShortcuts = pinned };

		if (string.IsNullOrWhiteSpace(current.VsCodePath) && old.VsCodePath is { } code && fileExists(code))
			result = result with { VsCodePath = code };

		if (!current.DoNotAskToInstallLuaExtension && old.DoNotAskToInstallLuaExtension)
			result = result with { DoNotAskToInstallLuaExtension = true };

		if (current.GamePreviewShape is null && old.StandardAspectRatioPreviewEnabled)
			result = result with { GamePreviewShape = ScreenShape.FourByThree };

		// The size of the old window is a choice only when it is not the size that the old IDE opened at; the position is not known, so the window is centered by the fit. The size is in the device pixels
		// of the old IDE: the scale of the monitor that the window opens on is not known here, so the first restore converts it to units (WindowPlacement.SizeIsInPixels).
		bool sizeChosen = !old.HasDefaultWindowSize;

		if (current.MainWindow is null && (old.OpenMaximized || sizeChosen))
			result = result with { MainWindow = new WindowPlacement(null, null, old.WindowWidth, old.WindowHeight, old.OpenMaximized, SizeIsInPixels: true) };

		if (!current.OpenLastProjectAtStartup && current.LastProjectFile is null && old.RememberedProject is { } remembered)
			result = result with { OpenLastProjectAtStartup = true, LastProjectFile = remembered };

		return result;
	}

	private async Task<int> AddProjectsAsync(IReadOnlyList<string> projects, CancellationToken cancellationToken)
	{
		int added = 0;

		foreach (string path in projects)
		{
			if (!Path.IsPathFullyQualified(path) || !string.Equals(Path.GetExtension(path), ProjectExtension, StringComparison.OrdinalIgnoreCase))
			{
				s_logger.Warn("The old project list entry {0} is not the full path of a project file and is skipped.", path);

				continue;
			}

			if ((await _recents.AddAsync(path, cancellationToken).ConfigureAwait(false)).Added)
				added++;
		}

		return added;
	}

	private async Task<bool> IsFirstRunAsync(CancellationToken cancellationToken)
		=> !File.Exists(_settingsFile) && (await _recents.LoadAsync(cancellationToken).ConfigureAwait(false)).Count == 0;

	private async Task MarkDoneAsync(string text, CancellationToken cancellationToken)
	{
		_ = Directory.CreateDirectory(Path.GetDirectoryName(_marker) ?? ".");
		await File.WriteAllTextAsync(_marker, text + " " + DateTime.UtcNow.ToString("u", CultureInfo.InvariantCulture) + ".", cancellationToken).ConfigureAwait(false);

		File.Delete(_pending);
	}

	private static bool IsFromBackup(string? file, string legacyFolder)
		=> file is not null && !FolderPaths.IsSame(Path.GetDirectoryName(file) ?? string.Empty, legacyFolder);

	// The copy in the Legacy folder first; when it is not there, the newest folder in the documents that the removal of an old install made (its files keep their place: Configs\<name>).
	private static string? FindSource(string fileName, string legacyFolder, IReadOnlyList<string> backups)
	{
		string inLegacy = Path.Combine(legacyFolder, fileName);

		if (File.Exists(inLegacy))
			return inLegacy;

		return backups.Select(folder => Path.Combine(folder, "Configs", fileName)).FirstOrDefault(File.Exists)
			?? backups.Select(folder => Path.Combine(folder, fileName)).FirstOrDefault(File.Exists);
	}

	// "Tomb Editor - files of the old install", then the same with " (2)", " (3)" when the first name was taken: the highest number is the newest, so it is tried first.
	private static IReadOnlyList<string> FindBackupFolders(string documentsFolder)
	{
		if (!Directory.Exists(documentsFolder))
			return [];

		return [.. Directory.EnumerateDirectories(documentsFolder, OldInstallScanner.BackupFolderName + "*")
			.OrderByDescending(static folder => folder.Length)
			.ThenByDescending(static folder => folder, StringComparer.OrdinalIgnoreCase)];
	}
}
