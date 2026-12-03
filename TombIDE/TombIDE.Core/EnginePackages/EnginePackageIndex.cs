using Nickelony.Toolkit.ArchiveExtraction;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Extraction;

namespace TombIDE.Core.EnginePackages;

/// <summary>
/// The index of a folder of packages (<c>packages.json</c>): which packages there are and the SHA-256 hash of each. A remote source reads the same format from a server. A
/// package that names an engine that this version does not know is left out, so that an index can list engines of a newer release.
/// </summary>
/// <remarks>
/// The format: <c>{ "formatVersion": 1, "packages": [ { "id": "ten", "version": "1.7.2", "file": "TEN.zip", "sha256": "...", "about": "Markdown" } ] }</c>. The id is the id
/// of the engine, the file is a path relative to the index, and the version and the text are optional.
/// </remarks>
public static class EnginePackageIndex
{
	/// <summary>The format version of the index that this version reads.</summary>
	public const int CurrentVersion = 1;

	/// <summary>
	/// Reads an index file.
	/// </summary>
	/// <param name="path">The path of the index.</param>
	/// <param name="catalog">The engines that a package can be for.</param>
	/// <param name="sourceName">The name of the source for the packages.</param>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>The packages of the index, with their files in the folder of the index, for the engines that the catalog knows.</returns>
	/// <exception cref="PackageException">The index cannot be read or is not valid.</exception>
	public static async Task<IReadOnlyList<EnginePackage>> ReadAsync(string path, IEngineCatalog catalog, string sourceName, CancellationToken cancellationToken = default)
	{
		string text;

		try
		{
			text = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new PackageException(PackageProblem.FileUnreadable, path, "The index " + Path.GetFileName(path) + " cannot be read: " + exception.Message, exception);
		}

		return Parse(text, path, catalog, sourceName);
	}

	/// <summary>
	/// Reads the text of an index.
	/// </summary>
	/// <param name="text">The JSON text.</param>
	/// <param name="path">The path of the index; the files of the packages are relative to its folder.</param>
	/// <param name="catalog">The engines that a package can be for.</param>
	/// <param name="sourceName">The name of the source for the packages.</param>
	/// <returns>The packages, for the engines that the catalog knows.</returns>
	/// <exception cref="PackageException">The index is not valid.</exception>
	public static IReadOnlyList<EnginePackage> Parse(string text, string path, IEngineCatalog catalog, string sourceName)
	{
		PackageIndexFile file;

		try
		{
			file = JsonSerializer.Deserialize(text, PackageIndexJsonContext.Default.PackageIndexFile) ?? throw new JsonException("The index is empty.");
		}
		catch (JsonException exception)
		{
			throw new PackageException(PackageProblem.IndexInvalid, path, "The index " + Path.GetFileName(path) + " is not valid: " + exception.Message, exception);
		}

		if (file.FormatVersion != CurrentVersion)
		{
			throw new PackageException(
				PackageProblem.UnsupportedIndexVersion,
				path,
				"The index " + Path.GetFileName(path) + " has the format version " + file.FormatVersion + "; this version reads the format version " + CurrentVersion + ".");
		}

		string folder = Path.GetDirectoryName(Path.GetFullPath(path)) ?? string.Empty;
		var packages = new List<EnginePackage>();
		var seen = new HashSet<EngineDefinition>(ReferenceEqualityComparer.Instance);

		foreach (PackageIndexEntry entry in file.Packages)
		{
			// An engine that this version does not know is left out, and so is a second package for an engine that has one.
			if (!catalog.TryGet(entry.Id, out EngineDefinition? engine) || !seen.Add(engine))
				continue;

			packages.Add(ToPackage(entry, engine, folder, path, sourceName));
		}

		return packages;
	}

	private static EnginePackage ToPackage(PackageIndexEntry entry, EngineDefinition engine, string folder, string indexPath, string sourceName)
	{
		string indexName = Path.GetFileName(indexPath);
		string filePath;

		try
		{
			filePath = ConfinedPathResolver.Resolve(folder, entry.File);
		}
		catch (InvalidDataException exception)
		{
			throw new PackageException(PackageProblem.IndexInvalid, indexPath, "The index " + indexName + " names the file '" + entry.File + "' for " + entry.Id + ", which is not a path inside its folder.", exception);
		}

		if (!PackageVerifier.IsSha256(entry.Sha256))
			throw new PackageException(PackageProblem.IndexInvalid, indexPath, "The index " + indexName + " has no valid SHA-256 hash for " + entry.Id + ".");

		Version? version = null;

		if (entry.Version is not null && !Version.TryParse(entry.Version, out version))
			throw new PackageException(PackageProblem.IndexInvalid, indexPath, "The index " + indexName + " has the version '" + entry.Version + "' for " + entry.Id + ", which is not a version.");

		return new EnginePackage
		{
			Engine = engine.Id,
			Version = version,
			Sha256 = entry.Sha256?.ToLowerInvariant(),
			AboutMarkdown = entry.About,
			FilePath = filePath,
			SourceName = sourceName
		};
	}
}

internal sealed class PackageIndexFile
{
	public required int FormatVersion { get; init; }

	public required List<PackageIndexEntry> Packages { get; init; }
}

internal sealed class PackageIndexEntry
{
	public required string Id { get; init; }

	public string? Version { get; init; }

	public required string File { get; init; }

	public string? Sha256 { get; init; }

	public string? About { get; init; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip)]
[JsonSerializable(typeof(PackageIndexFile))]
internal sealed partial class PackageIndexJsonContext : JsonSerializerContext
{ }
