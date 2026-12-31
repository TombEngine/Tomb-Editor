using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.Studio;

/// <summary>
/// What a part of the shell that works with the scripts themselves asks of the studio of a session, beside the pages that show it.
/// </summary>
internal interface IStudioAccess
{
	/// <summary>Raised when the studio has started.</summary>
	event EventHandler? Started;

	/// <summary>Raised when the menu of a text editor opens.</summary>
	event EventHandler<StudioEditorMenuEventArgs>? EditorMenuOpening;

	/// <summary>Raised when a build of the script ran to its end.</summary>
	event EventHandler<StudioScriptBuiltEventArgs>? ScriptBuilt;

	/// <summary>Gets a value indicating whether the studio has started and not stopped.</summary>
	bool HasStarted { get; }

	/// <summary>Gets the script files. Ask for them when the studio has started.</summary>
	IStudioScripts Scripts { get; }

	/// <summary>Gets the Problems list. Ask for it when the studio has started.</summary>
	IStudioProblems Problems { get; }

	/// <summary>Gets the panes of extensions. Ask for them when the studio has started.</summary>
	IStudioPanes Panes { get; }

	/// <summary>
	/// Starts the studio when it is not running, and waits until it has started.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns><see langword="false"/> when the studio has stopped.</returns>
	Task<bool> StartAndWaitAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Builds the script as the Build command of the studio does.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the build.</param>
	/// <returns>How the build ended.</returns>
	Task<ScriptBuildReport> BuildScriptAsync(CancellationToken cancellationToken = default);
}
