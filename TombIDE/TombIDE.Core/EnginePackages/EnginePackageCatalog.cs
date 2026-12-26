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
/// The offers of the new project page over the sources of the IDE: the bundled packages, the packages that were installed from files, and the remote source.
/// </summary>
/// <remarks>
/// A package on this computer is always preferred over a download: of the bundled and the installed package of an engine, the installed one wins when its version is not older (the user
/// installed it on purpose, and a bundled package often does not name its version). Only an engine that has no package on this computer is looked up at the remote source.
/// </remarks>
public sealed class EnginePackageCatalog : IEnginePackageCatalog
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IEngineCatalog _engines;
	private readonly IEnginePackageSource _bundled;
	private readonly InstalledPackageSource _installed;
	private readonly IEnginePackageSource _remote;

	/// <summary>
	/// Creates the catalog.
	/// </summary>
	/// <param name="engines">The engines; the ones that are offered for new projects get an offer.</param>
	/// <param name="bundled">The packages that ship with the IDE.</param>
	/// <param name="installed">The packages that the user installed from files.</param>
	/// <param name="remote">The remote source.</param>
	public EnginePackageCatalog(IEngineCatalog engines, IEnginePackageSource bundled, InstalledPackageSource installed, IEnginePackageSource remote)
	{
		_engines = engines;
		_bundled = bundled;
		_installed = installed;
		_remote = remote;
	}

	/// <inheritdoc/>
	public async Task<EngineOffers> GetOffersAsync(CancellationToken cancellationToken = default)
	{
		IReadOnlyList<EnginePackage> bundled = await TryListAsync(_bundled, cancellationToken).ConfigureAwait(false) ?? [];
		IReadOnlyList<EnginePackage> installed = await TryListAsync(_installed, cancellationToken).ConfigureAwait(false) ?? [];
		IReadOnlyList<EnginePackage>? remote = null;

		// The remote source is asked only when an engine is without a package here; a computer that has every package never goes online for the page. The package of an
		// engine that is downloaded separately is not one the remote source has.
		EngineDefinition[] offered = [.. _engines.Engines.Where(static engine => engine.OfferedForNewProjects).OrderBy(static engine => engine.ListOrder)];
		bool needsRemote = offered.Any(engine => !engine.Install.DownloadedSeparately && !bundled.Any(package => IsFor(package, engine)) && !installed.Any(package => IsFor(package, engine)));

		if (needsRemote)
			remote = await TryListAsync(_remote, cancellationToken).ConfigureAwait(false);

		EngineOffer[] offers = [.. offered.Select(engine => Offer(engine, bundled, installed, remote, needsRemote))];

		return new EngineOffers(offers, IsRemoteReachable: !needsRemote || remote is not null);
	}

	/// <inheritdoc/>
	public async Task<EngineOffer> InstallFromFileAsync(string file, CancellationToken cancellationToken = default)
	{
		// The manifest is read first: a package for an engine that new projects are not offered is not kept.
		EnginePackage manifest = (await new FilePackageSource(_engines, file).ListAsync(cancellationToken).ConfigureAwait(false))[0];
		EngineDefinition engine = _engines.Get(manifest.Engine);

		if (!engine.OfferedForNewProjects)
			throw new PackageException(PackageProblem.EngineNotOffered, file, "The package " + Path.GetFileName(file) + " is for " + engine.DisplayName + ", which new projects are not offered.");

		EnginePackage package = await _installed.InstallAsync(file, cancellationToken).ConfigureAwait(false);

		return new EngineOffer(engine, EngineAvailability.Installed, package, _installed);
	}

	private EngineOffer Offer(EngineDefinition engine, IReadOnlyList<EnginePackage> bundled, IReadOnlyList<EnginePackage> installed, IReadOnlyList<EnginePackage>? remote, bool askedRemote)
	{
		EnginePackage? bundledPackage = bundled.FirstOrDefault(package => IsFor(package, engine));
		EnginePackage? installedPackage = installed.FirstOrDefault(package => IsFor(package, engine));

		if (installedPackage is not null && (bundledPackage is null || Comparer<Version?>.Default.Compare(installedPackage.Version, bundledPackage.Version) >= 0))
			return new EngineOffer(engine, EngineAvailability.Installed, installedPackage, _installed);

		if (bundledPackage is not null)
			return new EngineOffer(engine, EngineAvailability.Bundled, bundledPackage, _bundled);

		if (remote?.FirstOrDefault(package => IsFor(package, engine)) is { } remotePackage)
			return new EngineOffer(engine, EngineAvailability.Download, remotePackage, _remote);

		if (engine.Install.DownloadedSeparately)
			return new EngineOffer(engine, EngineAvailability.DownloadSeparately, null, null);

		return new EngineOffer(engine, askedRemote && remote is null ? EngineAvailability.UnavailableOffline : EngineAvailability.NotAvailable, null, null);
	}

	// A package is for an engine when the catalog resolves the id that the package names to that engine.
	private bool IsFor(EnginePackage package, EngineDefinition engine)
		=> _engines.TryGet(package.Engine, out EngineDefinition? packageEngine) && ReferenceEquals(packageEngine, engine);

	private static async Task<IReadOnlyList<EnginePackage>?> TryListAsync(IEnginePackageSource source, CancellationToken cancellationToken)
	{
		try
		{
			return await source.ListAsync(cancellationToken).ConfigureAwait(false);
		}
		catch (PackageException exception)
		{
			s_logger.Info(exception, "The package source {0} cannot be read.", source.Name);

			return null;
		}
	}
}
