using Nickelony.Toolkit.LocalPaths;
using System;
using System.IO;
using System.Linq;
using TombIDE.Core.Projects;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// What becomes of the folder of a level that is deleted. Only a folder that is there, below the levels folder, and of this level alone goes to the recycle bin; otherwise the level only leaves the list.
/// </summary>
/// <param name="Folder">What becomes of the folder.</param>
/// <param name="OtherLevel">The name of the level that is in the folder too, for <see cref="LevelFolderFate.Shared"/>.</param>
public sealed record LevelRemovalPlan(LevelFolderFate Folder, string? OtherLevel = null)
{
	/// <summary>Gets a value indicating whether the folder goes to the recycle bin.</summary>
	public bool RecyclesFolder => Folder == LevelFolderFate.Recycled;

	/// <summary>
	/// Gets a value indicating whether the level is in the list again after the next look at the levels folder (<see cref="LevelFolderScanner"/>), because its folder stays there and no other level has it.
	/// </summary>
	public bool ComesBack { get; init; }

	/// <summary>
	/// Looks at the folder of a level.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="level">The level, as the project lists it.</param>
	/// <returns>What a delete of the level does with the folder.</returns>
	public static LevelRemovalPlan For(Project project, ProjectLevel level)
	{
		if (project.IsExternal(Path.GetFullPath(level.Directory)))
			return new LevelRemovalPlan(LevelFolderFate.External);

		if (!Directory.Exists(level.Directory))
			return new LevelRemovalPlan(LevelFolderFate.Missing);

		if (IsBehindLink(project, level.Directory))
			return new LevelRemovalPlan(LevelFolderFate.Link) { ComesBack = IsFoundAgain(project, level) };

		return FindOtherLevel(project, level) is { } other
			? new LevelRemovalPlan(LevelFolderFate.Shared, other) { ComesBack = IsFoundAgain(project, level) }
			: new LevelRemovalPlan(LevelFolderFate.Recycled);
	}

	/// <summary>
	/// Tells whether a folder below the levels folder is a link, or is in one: its files are then in another place. A link on the way to the levels folder does not count, because the user chose that folder.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="folder">The folder, which is there and is below the levels folder.</param>
	/// <returns><see langword="true"/> when the path goes through a link, or when that cannot be told.</returns>
	internal static bool IsBehindLink(Project project, string folder)
	{
		for (string? current = folder; current is not null && !FolderPaths.IsSame(current, project.LevelsDirectory); current = Path.GetDirectoryName(current))
		{
			if (IsLink(current))
				return true;
		}

		return false;
	}

	// What the scan of the levels folder makes a level of: a folder right in it that has level files and that no level is listed with.
	private static bool IsFoundAgain(Project project, ProjectLevel level)
	{
		int own = LevelRecords.IndexOfFolder(project.Document, project.Root, level.Directory, level.Name);

		return FolderPaths.IsSame(Path.GetDirectoryName(level.Directory) ?? string.Empty, project.LevelsDirectory)
			&& !project.ListLevels().Where((_, index) => index != own).Any(other => FolderPaths.IsSame(other.Directory, level.Directory))
			&& Prj2Files.ListLevelFiles(level.Directory).Count > 0;
	}

	/// <summary>
	/// Finds another level of the project whose folder is the one of a level or is in it, also when a link leads there.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="level">The level, as the project lists it.</param>
	/// <returns>The name of the first such level, or <see langword="null"/> when the folder is of the level alone.</returns>
	internal static string? FindOtherLevel(Project project, ProjectLevel level)
	{
		int own = LevelRecords.IndexOfFolder(project.Document, project.Root, level.Directory, level.Name);

		return project.ListLevels()
			.Where((_, index) => index != own)
			.FirstOrDefault(other => FolderPaths.IsSameOrInside(other.Directory, level.Directory) || LeadsInto(other.Directory, level.Directory))
			?.Name;
	}

	private static bool LeadsInto(string path, string folder)
	{
		try
		{
			return LocalPath.IsFolderOrDescendantThroughLinks(FolderPaths.Normalize(path), FolderPaths.Normalize(folder), LocalPathComparisonPolicy.CaseInsensitive);
		}
		catch (Exception exception) when (exception is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}

	private static bool IsLink(string folder)
	{
		try
		{
			return FileSystemLinkProbe.IsLink(folder, File.GetAttributes(folder));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// What cannot be told is left alone, as a link is.
			return true;
		}
	}
}

/// <summary>
/// What becomes of the folder of a level that is deleted.
/// </summary>
public enum LevelFolderFate
{
	/// <summary>The folder goes to the recycle bin.</summary>
	Recycled,

	/// <summary>The folder is not below the levels folder, so it stays.</summary>
	External,

	/// <summary>The folder is not there.</summary>
	Missing,

	/// <summary>The folder is a link to another folder (a junction or a symbolic link), or is in one, so the link and what it leads to stay.</summary>
	Link,

	/// <summary>Another level of the project is in the folder too, so it stays.</summary>
	Shared
}
