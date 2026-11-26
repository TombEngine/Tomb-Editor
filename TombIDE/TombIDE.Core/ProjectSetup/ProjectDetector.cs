using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;

namespace TombIDE.Core.ProjectSetup;

/// <summary>
/// Looks at a folder that the user wants to import as a project and finds the engine, the launcher, the levels, the scripts and the plugins. It only reads, and it
/// reports what it did not find instead of throwing.
/// </summary>
public sealed class ProjectDetector
{
	private readonly IEngineCatalog _catalog;
	private readonly EngineDetector _engines;

	/// <summary>
	/// Creates a detector.
	/// </summary>
	/// <param name="catalog">The engines to detect.</param>
	public ProjectDetector(IEngineCatalog catalog)
	{
		_catalog = catalog;
		_engines = new EngineDetector(catalog);
	}

	/// <summary>
	/// Detects the project in a folder.
	/// </summary>
	/// <param name="projectFolder">The project folder: the folder with the launcher, or the <c>Engine</c> folder, or the engine files.</param>
	/// <returns>What was found.</returns>
	public DetectedProject Detect(string projectFolder)
	{
		string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(projectFolder));
		ProjectStructure structure = ProjectStructure.Read(root);
		EngineDetection engine = _engines.DetectFromFolder(root);
		var issues = new List<DetectionIssue>();

		// A folder that is there but cannot be listed gives nothing below, and the user is told why, not only that nothing was found.
		if (Directory.Exists(root) && !FolderReader.TryGetFolders(root, out _))
			issues.Add(DetectionIssue.FolderUnreadable);

		if (engine.Outcome == DetectionOutcome.NotFound)
			issues.Add(DetectionIssue.EngineNotFound);
		else if (engine.Outcome == DetectionOutcome.Ambiguous)
			issues.Add(DetectionIssue.EngineAmbiguous);

		EngineDefinition[] engines = [.. EnginesOf(engine)];
		string? levels = FindLevelsDirectory(root);

		if (levels is null)
			issues.Add(DetectionIssue.LevelsFolderNotFound);

		string? scripts = engines.Length == 0 ? null : FindScriptDirectory(engines, structure, issues);

		// The project stores the folder that was found, also when it is the default one: a project that names none resolves the default folder by the same rule, but only the
		// stored folder is certain to be the one that the user saw.
		string? scriptFolder = scripts is not null && engines.All(static candidate => candidate.Script.AllowsCustomFolder) ? StoredPath.From(scripts, root) : null;

		return new DetectedProject(
			Path.GetFileName(root),
			root,
			engine,
			structure.IsLegacy,
			structure.Launcher ?? engine.ExecutablePath,
			levels,
			scripts,
			scriptFolder,
			engines.Length == 1 ? FindPluginsDirectory(engines[0], root) : null,
			issues);
	}

	// The detected engine, or all the engines that the files leave.
	private IEnumerable<EngineDefinition> EnginesOf(EngineDetection engine)
	{
		IEnumerable<string> ids = engine.Engine is { } id ? [id] : engine.Candidates;

		return ids.Select(_catalog.Get);
	}

	// The levels folder is Levels, or maps when there is no Levels folder.
	private static string? FindLevelsDirectory(string root)
	{
		foreach (string name in new[] { ProjectFolderNames.Levels, ProjectFolderNames.Maps })
		{
			string folder = Path.Combine(root, name);

			if (Directory.Exists(folder))
				return folder;
		}

		return null;
	}

	private static string? FindPluginsDirectory(EngineDefinition engine, string root)
		=> engine.Features.PluginsFolder is { } folder ? Path.Combine(root, folder) : null;

	private static string? FindScriptDirectory(EngineDefinition[] engines, ProjectStructure structure, List<DetectionIssue> issues)
	{
		// Engines that are still possible agree on a fixed script folder (the three games of the TRX engine do), or none of them can be asked.
		string?[] fixedFolders = [.. engines.Select(static engine => engine.Script.FixedFolder).Distinct()];

		if (fixedFolders.Length != 1)
			return null;

		if (fixedFolders[0] is { } fixedFolder)
			return FindFixedScriptDirectory(engines[0], Path.Combine(structure.EngineRoot, fixedFolder), issues);

		return FindCustomScriptDirectory(engines[0], structure, issues);
	}

	private static string? FindFixedScriptDirectory(EngineDefinition engine, string folder, List<DetectionIssue> issues)
	{
		if (!Directory.Exists(folder))
		{
			issues.Add(DetectionIssue.ScriptFolderNotFound);

			return null;
		}

		ReportMissingMainScript(engine, folder, issues);

		return folder;
	}

	private static void ReportMissingMainScript(EngineDefinition engine, string folder, List<DetectionIssue> issues)
	{
		MainScriptRule rule = engine.Script.MainScript;

		if (!FolderReader.TryGetFiles(folder, rule.Pattern, rule.SearchesSubfolders, out string[] files))
		{
			// The script folder is there and cannot be read: that is not the same as a main script that is missing.
			if (!issues.Contains(DetectionIssue.FolderUnreadable))
				issues.Add(DetectionIssue.FolderUnreadable);

			return;
		}

		if (files.Length == 0)
			issues.Add(DetectionIssue.MainScriptMissing);
	}

	// A classic engine lets the user choose the script folder. The default folder is taken where a project looks for it (ProjectStructure.FindDefaultScriptFolder), as it is,
	// and like a fixed folder it is reported when it lacks the main script. Another folder is found by its main script, when exactly one of the folders of the project has it.
	private static string? FindCustomScriptDirectory(EngineDefinition engine, ProjectStructure structure, List<DetectionIssue> issues)
	{
		if (structure.FindDefaultScriptFolder(engine.Script) is { } defaultFolder)
		{
			ReportMissingMainScript(engine, defaultFolder, issues);

			return defaultFolder;
		}

		string mainScript = engine.Script.MainScript.Pattern;
		string[] withMainScript =
		[
			.. FolderReader.GetFolders(structure.Root)
				.Where(folder => !string.Equals(Path.GetFileName(folder), ProjectFolderNames.Engine, StringComparison.OrdinalIgnoreCase))
				.Where(folder => FolderReader.GetFiles(folder, mainScript).Length > 0)
		];

		if (withMainScript.Length == 1)
			return withMainScript[0];

		issues.Add(DetectionIssue.ScriptFolderNotFound);

		return null;
	}
}
