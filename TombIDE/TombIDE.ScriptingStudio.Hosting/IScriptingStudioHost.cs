using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The studio as TombIDE sees it: one instance per opened project, mounted into a tab of the main form.
/// </summary>
/// <remarks>
/// Every member that can take time is asynchronous, and TombIDE never waits for one of them on the UI thread (plan T40): the close prompt
/// and the script requests of ProjectMaster are awaited from async event handlers, so the studio can show its own prompts without a
/// nested message pump.
/// </remarks>
public interface IScriptingStudioHost : IAsyncDisposable
{
	/// <summary>
	/// Raised when the studio asks TombIDE to close (File &gt; Exit). TombIDE answers with the normal close of its main form, which asks
	/// <see cref="RequestCloseAsync"/> first.
	/// </summary>
	event EventHandler? ExitRequested;

	/// <summary>
	/// Raised when the studio changed a file without the user working in it (a silent request of ProjectMaster), so TombIDE can draw attention to the studio's tab.
	/// </summary>
	event EventHandler? ExternalContentChanged;

	/// <summary>
	/// Gets the requests that ProjectMaster makes of the studio (level registration, rename, plugin entries, plugin changes).
	/// </summary>
	IScriptingStudioRequests Requests { get; }

	/// <summary>
	/// Mounts the studio into a container of the host form.
	/// </summary>
	/// <param name="hostContainer">The container that shows the studio; the studio fills it.</param>
	/// <param name="ownerForm">The hosting form. Its handle is the owner of every dialog the studio opens; the studio never reads <c>Form.ActiveForm</c>.</param>
	void Mount(Control hostContainer, Form ownerForm);

	/// <summary>
	/// Gets a value indicating whether closing TombIDE now would lose work (a document has unsaved text). It asks nobody and shows nothing, so TombIDE
	/// can use it where a prompt cannot be waited for: the system ending the session.
	/// </summary>
	bool HasUnsavedWork { get; }

	/// <summary>
	/// Asks whether the studio can close: unsaved documents are offered for saving, and the user can cancel.
	/// </summary>
	/// <returns><see langword="true"/> when TombIDE can close; <see langword="false"/> when the user cancelled.</returns>
	Task<bool> RequestCloseAsync();

	/// <summary>
	/// Stops the work of the studio, detaches its views and disposes its project scope. Call it once, after <see cref="RequestCloseAsync"/> agreed.
	/// </summary>
	/// <returns>A task that completes when the studio has stopped.</returns>
	Task StopAsync();

	/// <summary>
	/// Tells the studio that the main window gained or lost the foreground, so it can check files that changed meanwhile.
	/// </summary>
	/// <param name="isFocused">Whether the main window is in the foreground.</param>
	void NotifyMainWindowFocusChanged(bool isFocused);

	/// <summary>
	/// Tells the studio that its tab of the main form became active.
	/// </summary>
	void NotifyHostTabActivated();
}
