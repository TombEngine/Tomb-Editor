using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Extraction;

namespace TombIDE.Core.EnginePackages;

/// <summary>
/// Reads the version of the engine inside a package that does not say it. The file that carries the version (the executable, or the file that the engine names) is taken out of
/// the package into a temporary folder and read the way an installed engine is read, so the same rules give the same version.
/// </summary>
public sealed class PackageVersionReader
{
	private readonly IArchiveExtractor _extractor;

	/// <summary>
	/// Creates a reader.
	/// </summary>
	/// <param name="extractor">Takes the file out of the package.</param>
	public PackageVersionReader(IArchiveExtractor extractor)
		=> _extractor = extractor;

	/// <summary>
	/// Reads the version of the engine in a package.
	/// </summary>
	/// <param name="package">The package.</param>
	/// <param name="engine">The engine of the package.</param>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>The version, which is the one the source named when it did; <see langword="null"/> when the package has no file with a version in it.</returns>
	public async Task<Version?> ReadAsync(EnginePackage package, EngineDefinition engine, CancellationToken cancellationToken = default)
	{
		if (package.Version is not null)
			return package.Version;

		if (engine.InstalledVersion.Constant is not null)
			return engine.InstalledVersion.Constant;

		string[] names = engine.InstalledVersion.FileName is { } fileName ? [fileName] : [.. engine.Executables.Names];
		string temporary = Path.Combine(Path.GetTempPath(), "tombide-package-version", Guid.NewGuid().ToString("N"));

		try
		{
			var options = new ExtractionOptions
			{
				SubPathToTrim = "Engine/",
				ShouldExtract = path => names.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
			};

			_ = await _extractor.ExtractArchivesAsync([package.FilePath], temporary, options, cancellationToken: cancellationToken).ConfigureAwait(false);

			Version version = InstalledVersionReader.Read(engine, temporary);

			return version == InstalledVersionReader.Unknown ? null : version;
		}
		finally
		{
			TryDelete(temporary);
		}
	}

	private static void TryDelete(string folder)
	{
		try
		{
			if (Directory.Exists(folder))
				Directory.Delete(folder, recursive: true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A leftover temporary folder is not a failure of the read.
		}
	}
}
