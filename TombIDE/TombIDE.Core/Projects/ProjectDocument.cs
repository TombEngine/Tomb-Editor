using System;
using System.Collections.Generic;
using System.Linq;

namespace TombIDE.Core.Projects;

/// <summary>
/// What a <c>.trproj</c> file says about a project. Every path is in the form that the file stores: relative to the project folder with forward slashes, or absolute for a
/// folder outside of the project folder (see <see cref="StoredPath"/>). Two documents are equal when they say the same, not when they share their lists.
/// </summary>
public sealed record ProjectDocument
{
	/// <summary>The name of the project, as the user typed it. The project file is named after a sanitized form of it.</summary>
	public required string Name { get; init; }

	/// <summary>The id of the engine of the project.</summary>
	public required string Engine { get; init; }

	/// <summary>The levels folder.</summary>
	public string LevelsFolder { get; init; } = ProjectFolderNames.Levels;

	/// <summary>The script folder of an engine whose script folder the user chooses; <see langword="null"/> for the default folder or an engine with a fixed one.</summary>
	public string? ScriptFolder { get; init; }

	/// <summary>The plugins folder, or <see langword="null"/> for the default folder of an engine with plugins, or an engine without them.</summary>
	public string? PluginsFolder { get; init; }

	/// <summary>The language that the project's default strings are in.</summary>
	public string DefaultLanguage { get; init; } = "English";

	/// <summary>The languages of the project.</summary>
	public IReadOnlyList<string> Languages { get; init; } = ["English"];

	/// <summary>The levels of the project, in order.</summary>
	public IReadOnlyList<LevelEntry> Levels { get; init; } = [];

	/// <summary>What the extensions keep in the project file, one entry for each of them.</summary>
	public IReadOnlyList<ProjectExtensionData> ExtensionData { get; init; } = [];

	/// <summary>
	/// Replaces what an extension keeps.
	/// </summary>
	/// <param name="extensionId">The id of the extension.</param>
	/// <param name="data">What it keeps now, or <see langword="null"/> for nothing.</param>
	/// <returns>The document with it. What the other extensions keep stays as it is.</returns>
	public ProjectDocument WithExtensionData(string extensionId, ProjectExtensionData? data)
	{
		List<ProjectExtensionData> all = [.. ExtensionData];
		int place = all.FindIndex(entry => entry.IsOf(extensionId));

		_ = all.RemoveAll(entry => entry.IsOf(extensionId));

		if (data is not null)
			all.Insert(place < 0 ? all.Count : place, data);

		return this with { ExtensionData = all };
	}

	/// <inheritdoc/>
	public bool Equals(ProjectDocument? other)
		=> other is not null
			&& Name == other.Name
			&& Engine == other.Engine
			&& LevelsFolder == other.LevelsFolder
			&& ScriptFolder == other.ScriptFolder
			&& PluginsFolder == other.PluginsFolder
			&& DefaultLanguage == other.DefaultLanguage
			&& Languages.SequenceEqual(other.Languages)
			&& Levels.SequenceEqual(other.Levels)
			&& ExtensionData.SequenceEqual(other.ExtensionData);

	/// <inheritdoc/>
	public override int GetHashCode()
		=> HashCode.Combine(Name, Engine, LevelsFolder, ScriptFolder, PluginsFolder, DefaultLanguage, Languages.Count, HashCode.Combine(Levels.Count, ExtensionData.Count));
}

/// <summary>
/// A level that a project lists.
/// </summary>
/// <param name="Name">The name of the level.</param>
/// <param name="Folder">The level folder, in the form of <see cref="StoredPath"/>.</param>
/// <param name="StartupFile">The name of the <c>.prj2</c> file that the level opens, or <see langword="null"/> for the file that was changed last.</param>
public sealed record LevelEntry(string Name, string Folder, string? StartupFile);
