using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.EnginePackages;

/// <summary>
/// The remote source of engine packages, which is not built yet (plan section 2: HTTPS with a SHA-256 hash for each package in the index; deferred). It answers that it cannot be
/// reached, so the new project page shows the offline state, and "Retry" asks it again; a source that works replaces this class and nothing else changes.
/// </summary>
public sealed class DeferredRemotePackageSource : IEnginePackageSource
{
	/// <inheritdoc/>
	public string Name => "Remote";

	/// <inheritdoc/>
	public Task<IReadOnlyList<EnginePackage>> ListAsync(CancellationToken cancellationToken = default)
		=> throw new PackageException(PackageProblem.SourceUnavailable, null, "The remote source of engine packages is not available in this version.");

	/// <inheritdoc/>
	public Task<string> AcquireAsync(EnginePackage package, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
		=> throw new PackageException(PackageProblem.SourceUnavailable, null, "The remote source of engine packages is not available in this version.");
}
