using Nickelony.Toolkit.QuickPick;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Sessions;
using TombIDE.Presentation.Shell.Navigation;

namespace TombIDE.Presentation.Shell.Studio;

/// <summary>
/// The event data of <see cref="ISessionStudio.PlaceChanged"/>.
/// </summary>
/// <param name="Place">The place that the user is at now in a document of the studio.</param>
public sealed class StudioPlaceEventArgs(NavigationLocation place) : EventArgs
{
	/// <summary>Gets the place that the user is at now in a document of the studio.</summary>
	public NavigationLocation Place { get; } = place;
}

/// <summary>
/// The Scripting Studio of one session as the shell sees it: a handle that runs the studio, shows it in a container of the window and takes it out again, knows whether it has unsaved
/// work, asks it to close, and stops it. The studio itself is hosted by the layer that knows its view technology (plan step 8.1); a session of an application that has none has no studio.
/// </summary>
/// <remarks>
/// <para>
/// Every member that can take time is asynchronous and is never waited for on the UI thread: the studio can show its own prompts (the old IDE's plan T40).
/// </para>
/// <para>
/// The studio has two lives, as the hosting contract of the studio has them. It <b>runs</b> from <see cref="Start"/> until <see cref="StopAsync"/>, whether it is shown or not: it keeps its
/// documents, restores its tabs and answers the requests of the pages. It is <b>shown</b> while it is mounted. The view of the Script mode is built again each time the user comes back to
/// the mode, and a session in the background has no view at all, so the studio is mounted and unmounted any number of times and must keep every document, every cursor and every undo step
/// across them.
/// </para>
/// </remarks>
public interface ISessionStudio
{
	/// <summary>
	/// Gets a value indicating whether closing the session now would lose work. It asks nobody and shows nothing, so the shell can use it where a prompt cannot be waited for:
	/// the system ending the session.
	/// </summary>
	bool HasUnsavedWork { get; }

	/// <summary>
	/// Gets the requests that the pages of the session make of the scripts: this studio, and no other, answers them.
	/// </summary>
	ISessionScriptRequests ScriptRequests { get; }

	/// <summary>
	/// Gets the modes that the studio adds to the Quick Pick of the title bar: the empty prefix lists the files of the project, <c>&gt;</c> its commands, <c>@</c> and <c>@:</c> the symbols of
	/// the editor, <c>:</c> go to line, <c>#</c> the symbols of the project, and so on. The shell composes them with its own modes each time the Quick Pick opens, so the list may change while
	/// the studio runs. A studio that has none answers an empty list.
	/// </summary>
	IReadOnlyList<QuickPickMode> QuickPickModes
		=> [];

	/// <summary>
	/// Raised when the user makes a significant move in the studio: a tab switch, a go to (a definition, a search result, a bookmark, a symbol), or a jump of more than a few lines. The place
	/// carries a token that the studio resolves again in <see cref="ShowPlaceAsync"/>. The shell records the place in the history of the session while the studio is the page in front.
	/// </summary>
	event EventHandler<StudioPlaceEventArgs>? PlaceChanged
	{
		add { }
		remove { }
	}

	/// <summary>
	/// Raised when the studio changed script files that nobody was working in (a level was registered and its script generated). The shell draws attention to the Script mode of the project
	/// until the page is opened. A studio that never does this raises nothing.
	/// </summary>
	event EventHandler? ExternalContentChanged
	{
		add { }
		remove { }
	}

	/// <summary>
	/// Shows a place that the studio reported: opens its document when it is closed, moves to the place that its token still marks (the line moves with edits above it) or, when the token is no
	/// use any more, to its line.
	/// </summary>
	/// <param name="place">The place, as the shell kept it.</param>
	/// <param name="cancellationToken">A token that cancels the wait for the studio.</param>
	/// <returns>The place as it is shown now, or <see langword="null"/> when it cannot be shown (the file is gone).</returns>
	Task<NavigationLocation?> ShowPlaceAsync(NavigationLocation place, CancellationToken cancellationToken = default)
		=> Task.FromResult<NavigationLocation?>(null);

	/// <summary>
	/// Reports the place that the user is at now, if the studio has not yet (a caret that moved a moment ago is reported when it rests). The shell calls it before it moves the history, so that Back
	/// comes back to a place that the user just left. A studio that reports at once does nothing.
	/// </summary>
	void CommitPlace()
	{ }

	/// <summary>
	/// Starts the studio without a container: it reads its settings, builds its window and restores the tabs of the project. Calling it again, or mounting afterwards, starts nothing twice.
	/// </summary>
	void Start();

	/// <summary>
	/// Mounts the studio into a container that the view of the session offers. The container is a view object that only the view layer knows (a record of a WPF panel and its window, in the
	/// new IDE); the studio of that layer knows what to do with it. A studio that is mounted into another container moves.
	/// </summary>
	/// <param name="container">The container that shows the studio.</param>
	void Mount(object container);

	/// <summary>
	/// Takes the studio out of a container, keeping its state: the view of the container is going away. A container that the studio is not mounted into (it moved to a newer one already)
	/// is ignored.
	/// </summary>
	/// <param name="container">The container that went away.</param>
	void Unmount(object container);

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
	/// Tells the studio that the window came to the front, so that it can look for documents that changed on the disk meanwhile and open its Changed on Disk pane ([SHELL-RELOAD]).
	/// </summary>
	void NotifyWindowActivated()
	{ }

	/// <summary>
	/// Tells the studio that the window went to the background, so that it can save what the user asked it to save when the focus leaves, and does not ask questions that
	/// nobody sees.
	/// </summary>
	void NotifyWindowDeactivated()
	{ }
}

/// <summary>
/// Makes the studio of a session.
/// </summary>
public interface ISessionStudioFactory
{
	/// <summary>
	/// Creates the studio of a session, not yet started and not mounted.
	/// </summary>
	/// <param name="session">The session.</param>
	/// <returns>The studio, or <see langword="null"/> when the session has none.</returns>
	ISessionStudio? Create(ProjectSession session);
}

/// <summary>
/// The factory of an application that hosts no studio: no session has one.
/// </summary>
public sealed class NoSessionStudioFactory : ISessionStudioFactory
{
	/// <inheritdoc/>
	public ISessionStudio? Create(ProjectSession session)
		=> null;
}
