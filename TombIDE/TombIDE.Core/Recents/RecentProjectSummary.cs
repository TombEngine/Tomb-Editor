using System;
using System.IO;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;

namespace TombIDE.Core.Recents;

/// <summary>
/// What a list of projects shows about a project that is not open: its name and its engine, read from the project file without opening the project.
/// </summary>
/// <param name="Name">The name of the project as the user typed it; the name of the file when the file cannot be read.</param>
/// <param name="EngineId">The id of the engine, or <see langword="null"/> when the file cannot be read or names an engine that is not known.</param>
/// <param name="EngineName">The display name of the engine, or <see langword="null"/> when <see cref="EngineId"/> is.</param>
/// <param name="LevelBadge">The name of the picture of the level badge of the engine, or <see langword="null"/> when <see cref="EngineId"/> is.</param>
/// <param name="LauncherPath">The file that launches the game (the launcher of the project, or the engine executable), whose icon the list shows; <see langword="null"/> when there is none or the file cannot be read.</param>
/// <param name="IsLegacyStructure">Whether the project folder has the legacy project structure (no <c>Engine</c> folder and no launcher).</param>
public sealed record RecentProjectSummary(string Name, string? EngineId, string? EngineName, string? LevelBadge, string? LauncherPath = null, bool IsLegacyStructure = false);

/// <summary>
/// Reads the summary of a project file.
/// </summary>
public interface IRecentProjectSummaryReader
{
	/// <summary>
	/// Reads the summary of a project file. Nothing is written, not even for a project file of the XML format, which only a project that is opened is migrated.
	/// </summary>
	/// <param name="projectFile">The path of the project file.</param>
	/// <returns>The summary; a file that is gone or cannot be read gives the name of the file and no engine.</returns>
	RecentProjectSummary Read(string projectFile);
}

/// <summary>
/// Reads the summary of a project file with <see cref="ProjectFileReader"/>.
/// </summary>
public sealed class RecentProjectSummaryReader : IRecentProjectSummaryReader
{
	private readonly IEngineCatalog _catalog;
	private readonly ProjectFileReader _reader;

	/// <summary>
	/// Creates the reader.
	/// </summary>
	/// <param name="catalog">The engines that a project can name.</param>
	public RecentProjectSummaryReader(IEngineCatalog catalog)
	{
		_catalog = catalog;
		_reader = new ProjectFileReader(catalog);
	}

	/// <inheritdoc/>
	public RecentProjectSummary Read(string projectFile)
	{
		string fallback = Path.GetFileNameWithoutExtension(projectFile);

		try
		{
			ProjectDocument document = _reader.Read(projectFile).Document;

			if (!_catalog.TryGet(document.Engine, out EngineDefinition? engine))
				return new RecentProjectSummary(document.Name, null, null, null);

			// The folder is read for the icon and the legacy mark; a project whose folder is away has neither.
			string root = Path.GetDirectoryName(Path.GetFullPath(projectFile)) ?? string.Empty;
			ProjectStructure structure = ProjectStructure.Read(root);
			string? launcher = structure.Launcher ?? EngineExecutables.Find(engine, structure.EngineRoot);

			return new RecentProjectSummary(document.Name, engine.Id, engine.DisplayName, engine.LevelBadge, launcher, structure.IsLegacy);
		}
		catch (Exception exception) when (exception is ProjectFileException or IOException or UnauthorizedAccessException)
		{
			return new RecentProjectSummary(fallback, null, null, null);
		}
	}
}
