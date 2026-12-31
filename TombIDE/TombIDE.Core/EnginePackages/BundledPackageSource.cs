using NLog;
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
/// a folder without one offers the file that each engine names in <see cref="InstallLayout.PresetArchive"/>, with the version and the "About this engine" text of its manifest
/// (<see cref="PackageFiles.ManifestEntryName"/>) when the package has one, and otherwise without a version, a text or a hash. An engine whose package is
/// <see cref="InstallLayout.DownloadedSeparately"/> has no file here.
/// </summary>
public sealed class BundledPackageSource : IEnginePackageSource
{
	/// <summary>The name of the source, which its packages carry (<see cref="EnginePackage.SourceName"/>).</summary>
	public const string SourceName = "Bundled";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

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
	public string Name => SourceName;

	/// <inheritdoc/>
	public async Task<IReadOnlyList<EnginePackage>> ListAsync(CancellationToken cancellationToken = default)
	{
		string indexPath = Path.Combine(_directory, PackageFiles.IndexFileName);

		if (File.Exists(indexPath))
			return await EnginePackageIndex.ReadAsync(indexPath, _catalog, Name, cancellationToken).ConfigureAwait(false);

		var packages = new List<EnginePackage>();

		foreach (EngineDefinition engine in _catalog.Engines.Where(static engine => !engine.Install.DownloadedSeparately))
		{
			cancellationToken.ThrowIfCancellationRequested();

			string path = Path.Combine(_directory, engine.Install.PresetArchive);

			if (File.Exists(path))
				packages.Add(await ReadAsync(engine, path, cancellationToken).ConfigureAwait(false));
			else if (engine.OfferedForNewProjects)
				s_logger.Warn("The package of {0} that ships with the IDE is missing: {1}. New {0} projects can only be made from a package installed from a file.", engine.DisplayName, path);
		}

		return packages;
	}

	// The manifest of a package that has one gives its version and its About text; a package without one (the presets that ship with the IDE) is offered as it is.
	private async Task<EnginePackage> ReadAsync(EngineDefinition engine, string path, CancellationToken cancellationToken)
	{
		var bare = new EnginePackage { Engine = engine.Id, FilePath = path, SourceName = Name };

		try
		{
			EnginePackage manifest = (await new FilePackageSource(_catalog, path).ListAsync(cancellationToken).ConfigureAwait(false))[0];

			return ReferenceEquals(_catalog.Get(manifest.Engine), engine) ? bare with { Version = manifest.Version, AboutMarkdown = manifest.AboutMarkdown } : bare;
		}
		catch (PackageException)
		{
			return bare;
		}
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
