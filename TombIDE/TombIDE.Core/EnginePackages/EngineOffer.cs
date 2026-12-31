using System.Collections.Generic;
using TombIDE.Core.Engines;

namespace TombIDE.Core.EnginePackages;

/// <summary>
/// Where the package of an engine that a new project can use comes from, or why there is none.
/// </summary>
public enum EngineAvailability
{
	/// <summary>The package ships with the IDE: no download, works offline.</summary>
	Bundled,

	/// <summary>The package was installed from a file by the user ("Install from file..."); it works offline.</summary>
	Installed,

	/// <summary>The package is on the remote source and downloads when the project is created.</summary>
	Download,

	/// <summary>The engine has no package on this computer and the remote source cannot be reached: the user can retry or install a package from a file.</summary>
	UnavailableOffline,

	/// <summary>The engine has no package on this computer and the remote source, which was reached, does not offer one.</summary>
	NotAvailable,

	/// <summary>
	/// The package of the engine does not ship with the IDE and is not on this computer: the user downloads it from the makers of the engine and installs it from the file
	/// (see <see cref="InstallLayout.DownloadedSeparately"/>).
	/// </summary>
	DownloadSeparately
}

/// <summary>
/// An engine that a new project is offered with what its package is.
/// </summary>
/// <param name="Engine">The engine.</param>
/// <param name="Availability">Where the package is, or why it is not.</param>
/// <param name="Package">The package to install, or <see langword="null"/> when there is none.</param>
/// <param name="Source">The source of <see cref="Package"/>, which gives the file, or <see langword="null"/> when there is no package.</param>
public sealed record EngineOffer(EngineDefinition Engine, EngineAvailability Availability, EnginePackage? Package, IEnginePackageSource? Source)
{
	/// <summary>Gets a value indicating whether a project of the engine can be created: there is a package to install.</summary>
	public bool CanCreate => Package is not null && Source is not null;

	/// <summary>Gets the size in bytes of the package that downloads, or <see langword="null"/> when the engine does not download or the source does not say.</summary>
	public long? DownloadSize => Availability == EngineAvailability.Download ? Package?.SizeBytes : null;
}

/// <summary>
/// The engines that a new project is offered, and whether the remote source could be reached.
/// </summary>
/// <param name="Offers">One offer for each engine that new projects are offered, in the order of the catalog.</param>
/// <param name="IsRemoteReachable">Whether the remote source answered; <see langword="false"/> shows the offline state.</param>
public sealed record EngineOffers(IReadOnlyList<EngineOffer> Offers, bool IsRemoteReachable);
