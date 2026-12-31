using System.Collections.Generic;
using System.Linq;

namespace TombIDE.Core.Projects.Persistence;

/// <summary>
/// The JSON shape of a <c>.trproj</c> file, format version 3. It is only used for serialization; the project code works with <see cref="ProjectDocument"/>. The
/// properties are in the order that the file has. Every member that the format requires is <see langword="required"/>, so that a file that leaves it out is rejected
/// by the deserializer; a value that a file writes as <see langword="null"/> is caught by <see cref="ToDocument"/>.
/// </summary>
internal sealed class TrprojFile
{
	// A decimal, so that a file that writes the version as 3.0 reads like one that writes 3 (the schema says they are the same number).
	public required decimal FormatVersion { get; init; }

	public required string? Name { get; init; }

	public required string? Engine { get; init; }

	public required string? LevelsFolder { get; init; }

	public string? ScriptFolder { get; init; }

	public string? PluginsFolder { get; init; }

	public required string? DefaultLanguage { get; init; }

	public required List<string?>? Languages { get; init; }

	public required List<TrprojLevel?>? Levels { get; init; }

	public List<TrprojExtensionData?>? ExtensionData { get; init; }

	/// <summary>
	/// The shape of a document in a file.
	/// </summary>
	public static TrprojFile From(ProjectDocument document) => new()
	{
		FormatVersion = TrprojFormat.CurrentVersion,
		Name = document.Name,
		Engine = document.Engine,
		LevelsFolder = document.LevelsFolder,
		ScriptFolder = document.ScriptFolder,
		PluginsFolder = document.PluginsFolder,
		DefaultLanguage = document.DefaultLanguage,
		Languages = [.. document.Languages],
		Levels = [.. document.Levels.Select(static level => new TrprojLevel { Name = level.Name, Folder = level.Folder, StartupFile = level.StartupFile })],

		// A project without such data has the file that it always had.
		ExtensionData = document.ExtensionData.Count == 0
			? null
			: [.. document.ExtensionData.Select(static data => new TrprojExtensionData { Id = data.Id, Name = data.Name, Version = data.Version, Data = data.Base64 })]
	};

	/// <summary>
	/// The document that the file describes.
	/// </summary>
	/// <returns>The document, or <see langword="null"/> when a value that the format requires is <see langword="null"/>.</returns>
	public ProjectDocument? ToDocument()
	{
		if (Name is null || Engine is null || LevelsFolder is null || DefaultLanguage is null || Languages is null || Levels is null)
			return null;

		string[] languages = [.. Languages.OfType<string>()];
		var levels = new List<LevelEntry>();

		foreach (TrprojLevel? level in Levels)
		{
			if (level?.Name is not { } name || level.Folder is not { } folder)
				return null;

			levels.Add(new(name, folder, level.StartupFile));
		}

		if (languages.Length != Languages.Count)
			return null;

		var extensionData = new List<ProjectExtensionData>();

		foreach (TrprojExtensionData? data in ExtensionData ?? [])
		{
			if (data?.Id is not { } id || data.Name is not { } name || data.Data is not { } content || data.Version != decimal.Truncate(data.Version) || data.Version is < int.MinValue or > int.MaxValue)
				return null;

			extensionData.Add(new(id, name, (int)data.Version, content));
		}

		return new()
		{
			Name = Name,
			Engine = Engine,
			LevelsFolder = LevelsFolder,
			ScriptFolder = ScriptFolder,
			PluginsFolder = PluginsFolder,
			DefaultLanguage = DefaultLanguage,
			Languages = languages,
			Levels = levels,
			ExtensionData = extensionData
		};
	}
}

/// <summary>
/// The JSON shape of a level in a <c>.trproj</c> file.
/// </summary>
internal sealed class TrprojLevel
{
	public required string? Name { get; init; }

	public required string? Folder { get; init; }

	public string? StartupFile { get; init; }
}

/// <summary>
/// The JSON shape of what an extension keeps in a <c>.trproj</c> file.
/// </summary>
internal sealed class TrprojExtensionData
{
	public required string? Id { get; init; }

	public required string? Name { get; init; }

	// A decimal for the same reason as the format version.
	public required decimal Version { get; init; }

	public required string? Data { get; init; }
}
