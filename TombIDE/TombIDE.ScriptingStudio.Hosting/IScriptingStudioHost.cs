using Nickelony.Toolkit.QuickPick;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The studio as the host sees it: one instance per opened project.
/// </summary>
/// <remarks>
/// <para>
/// Every member that can take time is asynchronous, and the host never waits for one of them on the UI thread: the close prompt and the script requests are awaited from
/// async event handlers, so the studio can show its own prompts without a nested message pump.
/// </para>
/// <para>
/// The studio has two lives. It <b>runs</b> from <see cref="Start"/> (or the first <c>Mount</c>) until <see cref="StopAsync"/>: it restores its tabs, keeps its documents, answers
/// <see cref="Requests"/> and asks the user about unsaved work. It is <b>shown</b> only while it is mounted into a container of the host, and it can be mounted, unmounted and mounted
/// again, into the same container or another one, any number of times without losing a document, a cursor or an undo step.
/// </para>
/// <para>
/// The studio is mounted into a <see cref="Decorator"/> of the host window, which gets the studio as its child.
/// </para>
/// </remarks>
public interface IScriptingStudioHost : IAsyncDisposable
{
	/// <summary>
	/// Raised when the studio asks the host to close (File &gt; Exit). The host answers with the normal close of its main window, which asks
	/// <see cref="RequestCloseAsync"/> first.
	/// </summary>
	event EventHandler? ExitRequested;

	/// <summary>
	/// Raised when the studio changed a file without the user working in it (a silent request), so the host can draw attention to the studio.
	/// </summary>
	event EventHandler? ExternalContentChanged;

	/// <summary>
	/// Raised, on the UI thread, when <see cref="EditorFont"/> may have changed: the settings of the editors changed, or the studio read them.
	/// </summary>
	event EventHandler? EditorFontChanged;

	/// <summary>
	/// Raised, on the UI thread, when the studio has started: its settings are read and its tabs are restored.
	/// </summary>
	event EventHandler? Started;

	/// <summary>
	/// Raised, on the UI thread, when the menu of a text editor opens, each time.
	/// </summary>
	event EventHandler<StudioEditorMenuEventArgs>? EditorMenuOpening;

	/// <summary>
	/// Raised, on the UI thread, when a build of the script ran to its end, whoever asked for it. A build that was canceled, or that a newer one took over, is not told.
	/// </summary>
	event EventHandler<StudioScriptBuiltEventArgs>? ScriptBuilt;

	/// <summary>
	/// Gets a value indicating whether the studio has started and not stopped.
	/// </summary>
	bool HasStarted { get; }

	/// <summary>
	/// Gets the font of the editors of this studio, for a text of the host that is shown in it (the notes on the Game page). It is the default font until the settings are read. Only ask a studio
	/// that has not stopped.
	/// </summary>
	StudioEditorFont EditorFont { get; }

	/// <summary>
	/// Gets the requests that the host makes of the studio (level registration, rename, plugin entries, plugin changes). A request waits for the start of the studio, and starts it when
	/// nobody did, so its answer never depends on what the studio has read yet.
	/// </summary>
	IScriptingStudioRequests Requests { get; }

	/// <summary>
	/// Gets the script files of the project, with what the user is doing in them. Ask for them when the studio has started.
	/// </summary>
	IStudioScripts Scripts { get; }

	/// <summary>
	/// Gets the Problems list of the project. Ask for it when the studio has started.
	/// </summary>
	IStudioProblems Problems { get; }

	/// <summary>
	/// Gets the panes of extensions. Ask for them when the studio has started.
	/// </summary>
	IStudioPanes Panes { get; }

	/// <summary>
	/// Gets a value indicating whether the studio is mounted into a container now.
	/// </summary>
	bool IsMounted { get; }

	/// <summary>
	/// Gets the modes that the studio adds to the quick pick of a host that has one (<see cref="AttachShell"/>): files, commands, the symbols of the editor and of the project, go to line,
	/// open editors, the Script Catalog and the tab size. The list grows while the studio starts and when a document with a language of its own opens, so the host asks again each time its
	/// quick pick opens. Empty before the studio has started.
	/// </summary>
	IReadOnlyList<QuickPickMode> QuickPickModes { get; }

	/// <summary>
	/// Gives the studio the quick pick and the navigation history of the host. Call it before <see cref="Start"/> and the first mount: from then on the studio shows no palette popup, no command
	/// center box and no Back and Forward of its own, opens the quick pick of the host when one of its palette commands runs, and reports where the user is to the host. A host that never calls
	/// it keeps the studio standalone, with a palette popup, a command center box and a Back and Forward of its own.
	/// </summary>
	/// <param name="link">The link to the host.</param>
	void AttachShell(IScriptingStudioShellLink link);

	/// <summary>
	/// Shows a place that the studio reported: opens its document when it is closed, and moves to the place that its token still marks (the line moves with edits above it) or, when the token is no
	/// use any more, to its line. The studio starts when it was not running, and the place is shown when it has started.
	/// </summary>
	/// <param name="place">The place, as the host kept it.</param>
	/// <param name="cancellationToken">A token that cancels the wait for the studio.</param>
	/// <returns>The place as it is shown now, or <see langword="null"/> when it cannot be shown (the file is gone).</returns>
	Task<StudioPlace?> ShowPlaceAsync(StudioPlace place, CancellationToken cancellationToken = default);

	/// <summary>
	/// Reports the place that the user is at now to the host at once, when it has not been reported yet (a caret that moved a moment ago waits for the caret to rest). The host calls it before it moves
	/// its history, so that going back comes back to the place that the user just left. Does nothing when the studio has no link to a host or has not started.
	/// </summary>
	void CommitPlace();

	/// <summary>
	/// Starts the studio without showing it: the settings are read, the window is built and the tabs of the project are restored, in the background of the UI thread. Calling it again, or
	/// calling a <c>Mount</c> after it, does not start anything twice.
	/// </summary>
	void Start();

	/// <summary>
	/// Starts the studio when it is not running, and waits until its settings are read and its tabs are restored.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait. The studio goes on starting.</param>
	/// <returns><see langword="false"/> when the studio has stopped.</returns>
	Task<bool> StartAndWaitAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Mounts the studio into a WPF container of the host window, and starts it when it is not running. A studio that is mounted somewhere else moves: it leaves the old container
	/// first, so a view that the host built again can offer its container before the old view said that it went away.
	/// </summary>
	/// <param name="hostContainer">
	/// The container that shows the studio; its child is the studio until <see cref="Unmount"/>. The container must give the studio a bounded size (a star row of a grid, not a stack
	/// panel or a scroll viewer): the docking makes child windows as large as the studio, and WPF throws on a window that is taller or wider than 32767 px.
	/// </param>
	/// <param name="ownerWindow">
	/// The hosting window. Its handle owns the windows that the studio opens itself; the studio never reads <c>Application.MainWindow</c> and never makes the window the owner of
	/// dialogs for the whole process, which is the host's own decision (<c>DialogOwner</c>), because several studios share one window.
	/// </param>
	void Mount(Decorator hostContainer, Window ownerWindow);

	/// <summary>
	/// Takes the studio out of its container, and releases everything the mount made (the link of the theme). The studio keeps running
	/// and keeps its state; <c>Mount</c> shows it again.
	/// </summary>
	void Unmount();

	/// <summary>
	/// Makes a plain text editor in the font and the colors of the editors of this studio, for a place of the host that is no document of the studio (the README of the Publish page). The studio
	/// starts when it was not running, and the editor is made when its settings are read; the host disposes the editor when it is done with it.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait for the studio.</param>
	/// <returns>The editor, with an empty text.</returns>
	Task<IStudioTextEditor> CreateTextEditorAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Builds the script of the project as the Build command of the studio does: every modified document is saved first, then the builders of the engine run, and the output and the
	/// problems show in the studio. The studio starts when it was not running.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the build.</param>
	/// <returns>How the build ended, with the problems that it found.</returns>
	Task<ScriptBuildReport> BuildScriptAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Gets a value indicating whether closing the host now would lose work (a document has unsaved text). It asks nobody and shows nothing, so the host can use it where a prompt
	/// cannot be waited for: the system ending the session.
	/// </summary>
	bool HasUnsavedWork { get; }

	/// <summary>
	/// Asks whether the studio can close: unsaved documents are offered for saving, and the user can cancel.
	/// </summary>
	/// <returns><see langword="true"/> when the host can close; <see langword="false"/> when the user cancelled.</returns>
	Task<bool> RequestCloseAsync();

	/// <summary>
	/// Stops the work of the studio, detaches its views and disposes its project scope. Call it once, after <see cref="RequestCloseAsync"/> agreed. A studio that never ran writes
	/// nothing: it has nothing to remember.
	/// </summary>
	/// <returns>A task that completes when the studio has stopped.</returns>
	Task StopAsync();

	/// <summary>
	/// Tells the studio that the main window gained or lost the foreground, so it can check files that changed meanwhile.
	/// </summary>
	/// <param name="isFocused">Whether the main window is in the foreground.</param>
	void NotifyMainWindowFocusChanged(bool isFocused);

	/// <summary>
	/// Tells the studio that its place in the host became active (the Script mode of the shell).
	/// </summary>
	void NotifyHostTabActivated();
}
