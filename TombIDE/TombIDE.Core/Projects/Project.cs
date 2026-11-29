using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using TombIDE.Core.Engines;

namespace TombIDE.Core.Projects;

/// <summary>
/// A project: its <see cref="ProjectDocument"/>, the engine it runs on, and where its files are. The layout of the project folder (<see cref="Structure"/>) is read when
/// the project is created; the files that the methods look for are looked for when they are asked for. Nothing here writes to disk.
/// </summary>
public sealed class Project
{
	/// <summary>
	/// Creates a project.
	/// </summary>
	/// <param name="filePath">The path of the project file. The folder of the file is the project folder.</param>
	/// <param name="document">What the file says.</param>
	/// <param name="engine">The engine of the project, which is the engine that <paramref name="document"/> names.</param>
	public Project(string filePath, ProjectDocument document, EngineDefinition engine)
	{
		FilePath = Path.GetFullPath(filePath);
		Document = document;
		Engine = engine;
		Root = Path.GetDirectoryName(FilePath) ?? throw new ArgumentException("The project file has no folder.", nameof(filePath));
		Structure = ProjectStructure.Read(Root);
	}

	/// <summary>The path of the project file.</summary>
	public string FilePath { get; }

	/// <summary>What the project file says.</summary>
	public ProjectDocument Document { get; }

	/// <summary>The engine of the project.</summary>
	public EngineDefinition Engine { get; }

	/// <summary>The project folder.</summary>
	public string Root { get; }

	/// <summary>The name of the project.</summary>
	public string Name => Document.Name;

	/// <summary>
	/// Makes the project that has another document: the same file, the same folder and the same engine. Nothing is written.
	/// </summary>
	/// <param name="document">The document of the new project. It names the engine of this project.</param>
	/// <returns>The project.</returns>
	public Project WithDocument(ProjectDocument document)
		=> new(FilePath, document, Engine);

	/// <summary>
	/// Makes the project that is saved in another project file, which is in the folder of this project or in the folder that this project was moved to. Nothing is written.
	/// </summary>
	/// <param name="filePath">The path of the project file.</param>
	/// <param name="document">The document of the new project, or <see langword="null"/> for the one of this project.</param>
	/// <returns>The project.</returns>
	public Project WithFile(string filePath, ProjectDocument? document = null)
		=> new(filePath, document ?? Document, Engine);

	/// <summary>The layout of the project folder.</summary>
	public ProjectStructure Structure { get; }

	/// <summary>The folder of the engine files.</summary>
	public string EngineRoot => Structure.EngineRoot;

	/// <summary>The levels folder.</summary>
	public string LevelsDirectory => StoredPath.Resolve(Document.LevelsFolder, Root);

	/// <summary>
	/// The script folder: the fixed one of the engine, or the one that the project file names, or the default one, which is found where
	/// <see cref="ProjectStructure.FindDefaultScriptFolder"/> looks (the detection of a project looks there too).
	/// </summary>
	public string ScriptDirectory
	{
		get
		{
			if (Engine.Script.FixedFolder is { } fixedFolder)
				return StoredPath.Resolve(fixedFolder, EngineRoot);

			if (Document.ScriptFolder is { } stored)
				return StoredPath.Resolve(stored, Root);

			return Structure.ResolveDefaultScriptFolder(Engine.Script) is { } defaultFolder ? StoredPath.Resolve(defaultFolder, Root) : StoredPath.Resolve(string.Empty, Root);
		}
	}

	/// <summary>The plugins folder of an engine with plugins; otherwise <see langword="null"/>.</summary>
	public string? PluginsDirectory
		=> Engine.Features.PluginsFolder is { } defaultFolder ? StoredPath.Resolve(Document.PluginsFolder ?? defaultFolder, Root) : null;

	/// <summary>
	/// Finds the executable of the engine.
	/// </summary>
	/// <returns>The path, or <see langword="null"/> when the engine folder has none.</returns>
	public string? FindEngineExecutable()
		=> EngineExecutables.Find(Engine, EngineRoot);

	/// <summary>
	/// Finds the launcher of the project: <c>PLAY.exe</c>, or the program whose original file name is <c>launch.exe</c> under whatever name the user gave it. The layout of the folder was
	/// read when the project was made, and the launcher can have been renamed since (the Game page does it), so a launcher that is not where it was is looked for again.
	/// </summary>
	/// <returns>The path, or <see langword="null"/> when the project has none (the legacy project structure).</returns>
	public string? FindProjectLauncher()
	{
		// A project that had no launcher has none now; one that had does not read the folder again unless the launcher is gone from where it was.
		if (Structure.Launcher is not { } known)
			return null;

		return File.Exists(known) ? known : ProjectStructure.Read(Root).Launcher;
	}

	/// <summary>
	/// Finds the file that launches the game: the launcher of the project, or the executable of the engine when there is none.
	/// </summary>
	/// <returns>The path, or <see langword="null"/> when there is neither.</returns>
	public string? FindLauncher()
		=> FindProjectLauncher() ?? FindEngineExecutable();

	/// <summary>
	/// Finds the main script of the project. For a pattern with <c>*</c> the first match counts, the ones nearest to the script folder first.
	/// </summary>
	/// <returns>The path, or <see langword="null"/> when the script folder does not have it.</returns>
	public string? FindMainScript()
	{
		string scriptDirectory = ScriptDirectory;
		MainScriptRule rule = Engine.Script.MainScript;

		if (!Directory.Exists(scriptDirectory))
			return null;

		if (!rule.Pattern.Contains('*'))
		{
			string path = Path.Combine(scriptDirectory, rule.Pattern);

			return File.Exists(path) ? path : null;
		}

		return FolderReader.GetFiles(scriptDirectory, rule.Pattern, rule.SearchesSubfolders)
			.OrderBy(file => Path.GetRelativePath(scriptDirectory, file).Count(static character => character == Path.DirectorySeparatorChar))
			.ThenBy(static file => file, StringComparer.OrdinalIgnoreCase)
			.FirstOrDefault();
	}

	/// <summary>
	/// Finds the file with the strings of the default language.
	/// </summary>
	/// <returns>The path, or <see langword="null"/> when the script folder does not have it.</returns>
	public string? FindDefaultLanguageFile()
	{
		LanguageFileRule rule = Engine.Script.LanguageFile;

		if (rule.Kind == LanguageFileKind.MainScript)
			return FindMainScript();

		string name = rule.Kind == LanguageFileKind.PerLanguage
			? string.Format(CultureInfo.InvariantCulture, rule.Name ?? string.Empty, Document.DefaultLanguage)
			: rule.Name ?? string.Empty;

		string path = Path.Combine(ScriptDirectory, name);

		return File.Exists(path) ? path : null;
	}

	/// <summary>
	/// Reads the installed version of the engine.
	/// </summary>
	/// <returns>The version; <see cref="InstalledVersionReader.Unknown"/> when it cannot be read.</returns>
	public Version ReadInstalledVersion()
		=> InstalledVersionReader.Read(Engine, EngineRoot);

	/// <summary>
	/// Finds what keeps the project from opening, in the order of the checks: the project folder, its name, the script and levels folders, the engine executable, the main
	/// script and the language file.
	/// </summary>
	/// <returns>The first problem, or <see langword="null"/> when there is none.</returns>
	public ProjectProblem? FindProblem()
	{
		if (!Directory.Exists(Root))
			return ProjectProblem.ProjectFolderMissing;

		if (string.Equals(Path.GetFileName(Root), ProjectFolderNames.Engine, StringComparison.OrdinalIgnoreCase))
			return ProjectProblem.ProjectFolderNamedEngine;

		if (!Directory.Exists(ScriptDirectory))
			return ProjectProblem.ScriptFolderMissing;

		if (!Directory.Exists(LevelsDirectory))
			return ProjectProblem.LevelsFolderMissing;

		if (FindEngineExecutable() is null)
			return ProjectProblem.EngineExecutableMissing;

		if (FindMainScript() is null)
			return ProjectProblem.MainScriptMissing;

		return FindDefaultLanguageFile() is null ? ProjectProblem.LanguageFileMissing : null;
	}

	/// <summary>
	/// Lists the levels of the project: the levels that the project file lists, in order, then the levels that the levels folder has and the file does not list. A level
	/// folder is one with exactly one <c>.trlvl</c> file; a folder with none or several is skipped, and so is a <c>.trlvl</c> file that cannot be read. The files are only read.
	/// </summary>
	/// <returns>The levels.</returns>
	public IReadOnlyList<ProjectLevel> ListLevels()
	{
		string levelsDirectory = LevelsDirectory;
		var levels = new List<ProjectLevel>();

		foreach (LevelEntry entry in Document.Levels)
		{
			string directory = StoredPath.Resolve(entry.Folder, Root);

			levels.Add(new(entry.Name, directory, entry.StartupFile, IsListed: true, IsExternal: IsExternal(directory)));
		}

		if (!Directory.Exists(levelsDirectory))
			return levels;

		var listed = new HashSet<string>(levels.Select(static level => level.Directory), StringComparer.OrdinalIgnoreCase);

		foreach (string directory in FolderReader.GetFolders(levelsDirectory).Order(StringComparer.OrdinalIgnoreCase))
		{
			if (listed.Contains(Path.TrimEndingDirectorySeparator(directory)) || TryReadLevelFile(directory) is not { } file)
				continue;

			levels.Add(new(file.Name, Path.TrimEndingDirectorySeparator(directory), file.StartupFile, IsListed: false, IsExternal: false));
		}

		return levels;

	}
	/// <summary>
	/// Tells whether the folder of a level is outside of the levels folder of the project: such a level is an external level. The levels folder itself is outside too, because a
	/// level lives in a folder below it.
	/// </summary>
	/// <param name="levelFolder">The absolute path of the level folder.</param>
	/// <returns><see langword="true"/> for an external level.</returns>
	public bool IsExternal(string levelFolder)
		=> !FolderPaths.IsSameOrInside(levelFolder, LevelsDirectory) || FolderPaths.IsSame(levelFolder, LevelsDirectory);

	/// <summary>
	/// Tells whether a folder would hold the project folder as a levels folder: a folder above the project (the root of a drive among them). Every <c>.prj2</c> file below the levels
	/// folder counts as a level of the project, so such a folder would give the project the levels of other projects, and an import would change their game settings.
	/// </summary>
	/// <param name="levelsFolder">The levels folder.</param>
	/// <param name="projectRoot">The project folder.</param>
	/// <returns><see langword="true"/> when <paramref name="levelsFolder"/> is above <paramref name="projectRoot"/>; the project folder itself may be the levels folder.</returns>
	public static bool LevelsFolderHoldsProject(string levelsFolder, string projectRoot)
		=> FolderPaths.IsSameOrInside(projectRoot, levelsFolder) && !FolderPaths.IsSameOrInside(levelsFolder, projectRoot);

	private static LevelFile? TryReadLevelFile(string directory)
	{
		string[] files = FolderReader.GetFiles(directory, "*.trlvl");

		if (files.Length != 1)
			return null;

		try
		{
			return LevelFile.Read(files[0]);
		}
		catch (Exception exception) when (exception is IOException or XmlException or UnauthorizedAccessException)
		{
			return null;
		}
	}
}
