using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.EnginePackages;

/// <summary>
/// The packages that an engine update can use: the packages on this computer, the bundled ones and the ones that the user installed from files. For each engine the installed
/// package wins when its version is not older than the bundled one (the same rule as the new project page, <see cref="EnginePackageCatalog"/>); the remote source, which has no implementation yet, joins
/// here once it is implemented.
/// </summary>
public sealed class UpdatePackageSource : IEnginePackageSource
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IEnginePackageSource _bundled;
	private readonly IEnginePackageSource _installed;

	/// <summary>
	/// Creates the source.
	/// </summary>
	/// <param name="bundled">The packages that ship with the IDE.</param>
	/// <param name="installed">The packages that the user installed from files.</param>
	public UpdatePackageSource(IEnginePackageSource bundled, IEnginePackageSource installed)
	{
		_bundled = bundled;
		_installed = installed;
	}

	/// <inheritdoc/>
	public string Name => "Updates";

	/// <inheritdoc/>
	public async Task<IReadOnlyList<EnginePackage>> ListAsync(CancellationToken cancellationToken = default)
	{
		IReadOnlyList<EnginePackage> bundled = await TryListAsync(_bundled, cancellationToken).ConfigureAwait(false);
		IReadOnlyList<EnginePackage> installed = await TryListAsync(_installed, cancellationToken).ConfigureAwait(false);
		List<EnginePackage> result = [];

		foreach (EnginePackage package in bundled)
		{
			EnginePackage? replacement = installed.FirstOrDefault(other => string.Equals(other.Engine, package.Engine, StringComparison.OrdinalIgnoreCase));

			result.Add(replacement is not null && Comparer<Version?>.Default.Compare(replacement.Version, package.Version) >= 0 ? replacement : package);
		}

		// An installed package of an engine that has no bundled package is the only one there is.
		result.AddRange(installed.Where(package => !bundled.Any(other => string.Equals(other.Engine, package.Engine, StringComparison.OrdinalIgnoreCase))));

		return result;
	}

	/// <inheritdoc/>
	public Task<string> AcquireAsync(EnginePackage package, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
		=> (string.Equals(package.SourceName, _installed.Name, StringComparison.Ordinal) ? _installed : _bundled).AcquireAsync(package, progress, cancellationToken);

	private static async Task<IReadOnlyList<EnginePackage>> TryListAsync(IEnginePackageSource source, CancellationToken cancellationToken)
	{
		try
		{
			return await source.ListAsync(cancellationToken).ConfigureAwait(false);
		}
		catch (PackageException exception)
		{
			s_logger.Info(exception, "The package source {0} cannot be read.", source.Name);

			return [];
		}
	}
}
