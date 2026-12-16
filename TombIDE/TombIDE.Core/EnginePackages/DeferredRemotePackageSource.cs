using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.EnginePackages;

/// <summary>
/// The remote source of engine packages, which has no implementation yet (it is to use HTTPS with a SHA-256 hash for each package in the index). It lists no packages: there is nothing to download and
/// nothing to be offline from, so an engine whose package is not on this computer is "Not available" rather than "Unavailable offline" with a Retry that could never help. A source
/// that works replaces this class and nothing else changes.
/// </summary>
public sealed class DeferredRemotePackageSource : IEnginePackageSource
{
	/// <inheritdoc/>
	public string Name => "Remote";

	/// <inheritdoc/>
	public Task<IReadOnlyList<EnginePackage>> ListAsync(CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<EnginePackage>>([]);

	/// <inheritdoc/>
	public Task<string> AcquireAsync(EnginePackage package, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
		=> throw new PackageException(PackageProblem.SourceUnavailable, null, "The remote source of engine packages is not available in this version.");
}
