using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;

namespace TombIDE.Core.EnginePackages;

/// <summary>
/// The packages that ship with the IDE, in a folder (<c>TIDE/Templates/Presets</c>). A folder with an index (<see cref="PackageFiles.IndexFileName"/>) offers what the index lists;
/// a folder without one offers the file that each engine names in <see cref="InstallLayout.PresetArchive"/>, without a version or a hash.
/// </summary>
public sealed class BundledPackageSource : IEnginePackageSource
{
	private readonly IEngineCatalog _catalog;
	private readonly string _directory;

	/// <summary>
	/// Creates the source.
	/// </summary>
	/// <param name="catalog">The engines; each names the file of its package.</param>
	/// <param name="directory">The folder with the packages.</param>
	public BundledPackageSource(IEngineCatalog catalog, string directory)
	{
		_catalog = catalog;
		_directory = directory;
	}

	/// <inheritdoc/>
	public string Name => "Bundled";

	/// <inheritdoc/>
	public async Task<IReadOnlyList<EnginePackage>> ListAsync(CancellationToken cancellationToken = default)
	{
		string indexPath = Path.Combine(_directory, PackageFiles.IndexFileName);

		if (File.Exists(indexPath))
			return await EnginePackageIndex.ReadAsync(indexPath, _catalog, Name, cancellationToken).ConfigureAwait(false);

		cancellationToken.ThrowIfCancellationRequested();

		return
		[
			.. _catalog.Engines
				.Select(engine => (engine.Id, Path: Path.Combine(_directory, engine.Install.PresetArchive)))
				.Where(static candidate => File.Exists(candidate.Path))
				.Select(candidate => new EnginePackage { EngineId = candidate.Id, FilePath = candidate.Path, SourceName = Name })
		];
	}

	/// <inheritdoc/>
	public async Task<string> AcquireAsync(EnginePackage package, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
	{
		if (!File.Exists(package.FilePath))
			throw new PackageException(PackageProblem.FileUnreadable, package.FilePath, "The package " + Path.GetFileName(package.FilePath) + " is not in " + Path.GetDirectoryName(package.FilePath) + ".");

		if (package.Sha256 is not null)
			await PackageVerifier.VerifyAsync(package.FilePath, package.Sha256, cancellationToken).ConfigureAwait(false);

		progress?.Report(1.0);

		return package.FilePath;
	}
}
