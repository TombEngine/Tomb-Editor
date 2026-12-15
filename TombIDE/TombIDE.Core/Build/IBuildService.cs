using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Build;

/// <summary>
/// Builds levels with the batch mode of Tomb Editor (plan step 3.5): the build output of the Level Manager, Re-build Level and Re-build All Levels.
/// </summary>
public interface IBuildService
{
	/// <summary>
	/// Builds the levels of a request. Tomb Editor runs without a window; every line it writes is read as it arrives and given to <paramref name="progress"/> as a
	/// <see cref="BuildEvent"/>, in the order Tomb Editor wrote them.
	/// </summary>
	/// <param name="request">What to build.</param>
	/// <param name="progress">Receives the events, or <see langword="null"/> to read only the result.</param>
	/// <param name="cancellationToken">A token that cancels the build: Tomb Editor and every process that it started are killed. The levels that finished before are in the result.</param>
	/// <returns>How the build ended and what happened to each level. A build that is canceled, that fails or that cannot start gives a result and does not throw.</returns>
	Task<BuildResult> BuildAsync(BuildRequest request, IProgress<BuildEvent>? progress = null, CancellationToken cancellationToken = default);
}
