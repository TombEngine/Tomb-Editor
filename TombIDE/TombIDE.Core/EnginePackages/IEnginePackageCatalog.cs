using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.EnginePackages;

/// <summary>
/// The engine packages of this computer and of the remote source, as the new project page sees them: for each engine that new projects are offered, the package that would be
/// installed and where it comes from.
/// </summary>
public interface IEnginePackageCatalog
{
	/// <summary>
	/// Lists the offers: the packages that ship with the IDE, the packages that the user installed from files, and, for the engines that have none of those, the remote source. A source
	/// that cannot be read is left out (the remote source that cannot be reached gives the offline state), and one broken file never hides the others.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the listing.</param>
	/// <returns>The offers.</returns>
	Task<EngineOffers> GetOffersAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Installs an engine package from a file the user downloaded elsewhere: the manifest is checked and the package is kept, so that it is offered from now on.
	/// </summary>
	/// <param name="file">The package file (a zip file with an <c>engine.json</c> manifest at its root).</param>
	/// <param name="cancellationToken">A token that cancels the work.</param>
	/// <returns>The offer of the engine of the package, which now has it.</returns>
	/// <exception cref="PackageException">The file is not a package, or is for an engine that new projects are not offered.</exception>
	Task<EngineOffer> InstallFromFileAsync(string file, CancellationToken cancellationToken = default);
}
