using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.EnginePackages;

/// <summary>
/// Somewhere that engine packages come from: the folder that ships with the IDE, a file that the user picked, and later a server. The rest of the IDE works with
/// <see cref="EnginePackage"/> and never with where it came from.
/// </summary>
public interface IEnginePackageSource
{
	/// <summary>The name of the source, for the user interface.</summary>
	string Name { get; }

	/// <summary>
	/// Lists the packages that the source offers. It is cheap: it reads an index or a manifest, never a whole package.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the listing.</param>
	/// <returns>The packages, at most one for each engine.</returns>
	/// <exception cref="PackageException">The source cannot be read.</exception>
	Task<IReadOnlyList<EnginePackage>> ListAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Makes a package available as a file on this computer and checks it against the hash that the source names. A source on this computer gives the file it has; a source on a
	/// server downloads it first.
	/// </summary>
	/// <param name="package">The package.</param>
	/// <param name="progress">Receives the progress, a fraction from 0 to 1.</param>
	/// <param name="cancellationToken">A token that cancels the work.</param>
	/// <returns>The path of the verified zip file.</returns>
	/// <exception cref="PackageException">The file is missing or does not match its hash.</exception>
	Task<string> AcquireAsync(EnginePackage package, IProgress<double>? progress = null, CancellationToken cancellationToken = default);
}
