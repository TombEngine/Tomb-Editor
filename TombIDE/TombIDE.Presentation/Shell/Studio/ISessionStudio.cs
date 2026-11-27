using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Sessions;

namespace TombIDE.Presentation.Shell.Studio;

/// <summary>
/// The Scripting Studio of one session as the shell sees it: a handle that knows whether the studio has unsaved work, asks it to close and stops it. The studio itself is hosted
/// in phase 8.1; until then the factory gives no studio and the shell has nothing to ask.
/// </summary>
/// <remarks>
/// Every member that can take time is asynchronous and is never waited for on the UI thread: the studio can show its own prompts (the old IDE's plan T40).
/// </remarks>
public interface ISessionStudio
{
	/// <summary>
	/// Gets a value indicating whether closing the session now would lose work. It asks nobody and shows nothing, so the shell can use it where a prompt cannot be waited for:
	/// the system ending the session.
	/// </summary>
	bool HasUnsavedWork { get; }

	/// <summary>
	/// Asks whether the studio can close: unsaved documents are offered for saving, and the user can cancel.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see langword="true"/> when the session can close; <see langword="false"/> when the user canceled.</returns>
	Task<bool> RequestCloseAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Stops the work of the studio and releases it. Call it once, after <see cref="RequestCloseAsync"/> agreed.
	/// </summary>
	/// <returns>A task that is complete when the studio has stopped.</returns>
	Task StopAsync();

	/// <summary>
	/// Mounts the studio into the container that the view of the session offers. The container is a view object that only the view layer knows (a WPF panel, in the new IDE); the
	/// studio of that layer knows what to do with it.
	/// </summary>
	/// <param name="container">The container that shows the studio.</param>
	void Mount(object container);

	/// <summary>
	/// Tells the studio that the window came to the front, so that it can look for documents that changed on the disk meanwhile and open its Changed on Disk pane ([SHELL-RELOAD]).
	/// </summary>
	void NotifyWindowActivated()
	{
	}
}

/// <summary>
/// Makes the studio of a session.
/// </summary>
public interface ISessionStudioFactory
{
	/// <summary>
	/// Creates the studio of a session, not yet mounted.
	/// </summary>
	/// <param name="session">The session.</param>
	/// <returns>The studio, or <see langword="null"/> when the session has none.</returns>
	ISessionStudio? Create(ProjectSession session);
}

/// <summary>
/// The factory of an IDE whose studio is not hosted yet (before phase 8.1): no session has a studio.
/// </summary>
public sealed class NoSessionStudioFactory : ISessionStudioFactory
{
	/// <inheritdoc/>
	public ISessionStudio? Create(ProjectSession session)
		=> null;
}
