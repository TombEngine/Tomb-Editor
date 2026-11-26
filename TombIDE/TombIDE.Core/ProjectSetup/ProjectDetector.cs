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

		if (engine.Outcome == DetectionOutcome.NotFound)
			issues.Add(DetectionIssue.EngineNotFound);
		else if (engine.Outcome == DetectionOutcome.Ambiguous)
			issues.Add(DetectionIssue.EngineAmbiguous);

		EngineDefinition[] engines = [.. EnginesOf(engine)];
		string? levels = FindLevelsDirectory(root);

		if (levels is null)
			issues.Add(DetectionIssue.LevelsFolderNotFound);

		string? scripts = engines.Length == 0 ? null : FindScriptDirectory(engines, structure, issues);

		return new DetectedProject(
			Path.GetFileName(root),
			root,
			engine,
			structure.IsLegacy,
			structure.Launcher ?? engine.ExecutablePath,
			levels,
			scripts,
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

		MainScriptRule rule = engine.Script.MainScript;
		SearchOption search = rule.SearchesSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

		if (!Directory.EnumerateFiles(folder, rule.Pattern, search).Any())
			issues.Add(DetectionIssue.MainScriptMissing);

		return folder;
	}

	// A classic engine lets the user choose the script folder. The default folder is taken as it is, in the project folder before the engine folder. Another folder is found
	// by its main script, when exactly one of the folders of the project has it.
	private static string? FindCustomScriptDirectory(EngineDefinition engine, ProjectStructure structure, List<DetectionIssue> issues)
	{
		string? defaultName = engine.Script.DefaultCustomFolder;

		if (defaultName is not null)
		{
			foreach (string parent in new[] { structure.Root, structure.EngineRoot }.Distinct())
			{
				string folder = Path.Combine(parent, defaultName);

				if (Directory.Exists(folder))
					return folder;
			}
		}

		string mainScript = engine.Script.MainScript.Pattern;
		string[] withMainScript =
		[
			.. Directory.EnumerateDirectories(structure.Root)
				.Where(folder => !string.Equals(Path.GetFileName(folder), ProjectFolderNames.Engine, StringComparison.OrdinalIgnoreCase))
				.Where(folder => Directory.EnumerateFiles(folder, mainScript, SearchOption.TopDirectoryOnly).Any())
		];

		if (withMainScript.Length == 1)
			return withMainScript[0];

		issues.Add(DetectionIssue.ScriptFolderNotFound);

		return null;
	}
}
