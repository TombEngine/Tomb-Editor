using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.Building;

/// <summary>
/// Builds the scripts of a project into the form the engine reads.
/// </summary>
/// <remarks>
/// Builders are registered by identifier and created for a <see cref="ScriptWorkspace"/>. The Build command runs
/// every builder of the engine profile in order and merges the results into one run.
/// </remarks>
public interface IScriptBuilder
{
	/// <summary>
	/// Runs the build.
	/// </summary>
	/// <param name="request">What to build and why.</param>
	/// <param name="progress">Receives the output lines of the build as they are produced.</param>
	/// <param name="cancellationToken">A token that cancels the build.</param>
	/// <returns>The outcome of the build, with its problems.</returns>
	Task<ScriptBuildResult> BuildAsync(
		ScriptBuildRequest request,
		IProgress<ScriptBuildOutputLine> progress,
		CancellationToken cancellationToken);
}
