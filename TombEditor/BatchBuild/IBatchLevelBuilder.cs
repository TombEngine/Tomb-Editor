#nullable enable

using System.Threading;
using TombLib.Utils;

namespace TombEditor.BatchBuild;

/// <summary>
/// Builds one level of a batch list. The implementation never shows a window: what it cannot decide, it reports through the progress reporter and in its result.
/// </summary>
public interface IBatchLevelBuilder
{
    /// <summary>
    /// Opens a level project and compiles it.
    /// </summary>
    /// <param name="prj2Path">The <c>.prj2</c> file.</param>
    /// <param name="outputFolder">The folder for the compiled level, or <see langword="null"/> for the folder that the level project names.</param>
    /// <param name="progress">Receives the messages of the loader and the compiler, and the requests that would ask the user.</param>
    /// <param name="cancellationToken">A token that cancels the build.</param>
    /// <returns>What happened. An <see cref="System.OperationCanceledException"/> is the way to report a cancellation; every other problem of the level is a failed result.</returns>
    BatchLevelResult Build(string prj2Path, string? outputFolder, IProgressReporter progress, CancellationToken cancellationToken);
}
