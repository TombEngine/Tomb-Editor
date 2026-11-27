using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Sessions;

namespace TombIDE.Presentation.Shell.Studio;

/// <summary>
/// What a session needs on disk before its studio can mount: the files that a project of an earlier release lacks (the API stubs of the Tomb Engine, which the language server reads
/// when it starts). It runs behind the loading view and never replaces what is there.
/// </summary>
public interface IProjectPreparation
{
	/// <summary>
	/// Completes the files of the project of a session.
	/// </summary>
	/// <param name="session">The session.</param>
	/// <param name="cancellationToken">A token that stops the work before it starts.</param>
	/// <returns>A task that is complete when the files are there. A failure is the preparation's own to handle: the project opens without what could not be made.</returns>
	Task PrepareAsync(ProjectSession session, CancellationToken cancellationToken = default);
}

/// <summary>
/// A preparation that makes nothing.
/// </summary>
public sealed class NoProjectPreparation : IProjectPreparation
{
	/// <inheritdoc/>
	public Task PrepareAsync(ProjectSession session, CancellationToken cancellationToken = default)
		=> Task.CompletedTask;
}
