using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;

namespace TombIDE.Core.EnginePackages;

/// <summary>
/// One package that the user picked as a file ("Install from file..."). The package is a zip file with a manifest (<see cref="PackageFiles.ManifestEntryName"/>) at its root:
/// <c>{ "formatVersion": 1, "id": "ten", "version": "1.7.2", "about": "Markdown" }</c>. The id is the id of the engine. The file has no index to check a hash against, so it is
/// used as it is; the IDE only checks that it is a zip file with a manifest for an engine that it knows.
/// </summary>
public sealed class FilePackageSource : IEnginePackageSource
{
	/// <summary>The format version of the manifest that this version reads.</summary>
	public const int ManifestVersion = 1;

	private readonly IEngineCatalog _catalog;
	private readonly string _filePath;

	/// <summary>
	/// Creates the source.
	/// </summary>
	/// <param name="catalog">The engines that a package can be for.</param>
	/// <param name="filePath">The package file.</param>
	public FilePackageSource(IEngineCatalog catalog, string filePath)
	{
		_catalog = catalog;
		_filePath = Path.GetFullPath(filePath);
	}

	/// <inheritdoc/>
	public string Name => "File";

	/// <inheritdoc/>
	public Task<IReadOnlyList<EnginePackage>> ListAsync(CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		return Task.FromResult<IReadOnlyList<EnginePackage>>([ReadManifest()]);
	}

	/// <inheritdoc/>
	public Task<string> AcquireAsync(EnginePackage package, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		if (!File.Exists(package.FilePath))
			throw new PackageException(PackageProblem.FileUnreadable, package.FilePath, "The package " + Path.GetFileName(package.FilePath) + " is not there.");

		progress?.Report(1.0);

		return Task.FromResult(package.FilePath);
	}

	private EnginePackage ReadManifest()
	{
		PackageManifestFile manifest = ReadManifestFile();

		if (manifest.FormatVersion is { } formatVersion && formatVersion != ManifestVersion)
			throw new PackageException(PackageProblem.ManifestInvalid, _filePath, "The manifest of " + Path.GetFileName(_filePath) + " has the format version " + formatVersion + "; this version reads " + ManifestVersion + ".");

		if (!_catalog.TryGet(manifest.Id, out EngineDefinition? engine))
			throw new PackageException(PackageProblem.UnknownEngine, _filePath, "The package " + Path.GetFileName(_filePath) + " is for the engine '" + manifest.Id + "', which this version does not know.");

		if (!Version.TryParse(manifest.Version, out Version? version))
			throw new PackageException(PackageProblem.ManifestInvalid, _filePath, "The manifest of " + Path.GetFileName(_filePath) + " has the version '" + manifest.Version + "', which is not a version.");

		return new EnginePackage
		{
			EngineId = engine.Id,
			Version = version,
			AboutMarkdown = manifest.About,
			FilePath = _filePath,
			SourceName = Name
		};
	}

	private PackageManifestFile ReadManifestFile()
	{
		try
		{
			using var archive = ZipFile.OpenRead(_filePath);

			ZipArchiveEntry entry = archive.Entries.FirstOrDefault(static candidate => string.Equals(candidate.FullName, PackageFiles.ManifestEntryName, StringComparison.OrdinalIgnoreCase))
				?? throw new PackageException(PackageProblem.ManifestMissing, _filePath, "The package " + Path.GetFileName(_filePath) + " has no " + PackageFiles.ManifestEntryName + " at its root.");

			using Stream stream = entry.Open();

			return JsonSerializer.Deserialize(stream, PackageManifestJsonContext.Default.PackageManifestFile)
				?? throw new PackageException(PackageProblem.ManifestInvalid, _filePath, "The manifest of " + Path.GetFileName(_filePath) + " is empty.");
		}
		catch (InvalidDataException exception)
		{
			throw new PackageException(PackageProblem.NotAnArchive, _filePath, "The file " + Path.GetFileName(_filePath) + " is not a zip file: " + exception.Message, exception);
		}
		catch (JsonException exception)
		{
			throw new PackageException(PackageProblem.ManifestInvalid, _filePath, "The manifest of " + Path.GetFileName(_filePath) + " is not valid: " + exception.Message, exception);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new PackageException(PackageProblem.FileUnreadable, _filePath, "The package " + Path.GetFileName(_filePath) + " cannot be read: " + exception.Message, exception);
		}
	}
}

internal sealed class PackageManifestFile
{
	public int? FormatVersion { get; init; }

	public required string Id { get; init; }

	public required string Version { get; init; }

	public string? About { get; init; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip)]
[JsonSerializable(typeof(PackageManifestFile))]
internal sealed partial class PackageManifestJsonContext : JsonSerializerContext
{ }
