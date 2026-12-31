using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TombIDE.Core.Game;
using TombIDE.Core.LevelManager;
using TombIDE.Core.PluginManager;
using TombIDE.Presentation.Shell.Studio;
using TombIDE.ScriptingStudio.Hosting;
using StudioLevelRegistration = TombLib.Scripting.Integration.LevelRegistration;
using StudioLevelStatus = TombLib.Scripting.Integration.LevelScriptStatus;

namespace TombIDE.Studio;

/// <summary>
/// Maps what the pages of a session ask of the scripts (the types that the Core services produce) to the requests of the studio of that session (its own types), the one place where the two
/// vocabularies meet. Core defines <see cref="ScriptRegistration"/>, <see cref="LevelScriptStatus"/> and <see cref="PluginScriptRequest"/> so that it needs no reference to the studio;
/// each session has a mapper over its own studio, so that a request of a project reaches the studio of that project and no other, where the old IDE resolved one relay for the whole process.
/// Every request runs on the thread of the studio: the documents and their editors belong to it, and a Core service that works in the background (the picture store of the Game page)
/// asks from a pool thread, where the studio read the text of an open editor and failed.
/// </summary>
public sealed class StudioRequestMapper : ISessionScriptRequests
{
	private readonly IScriptingStudioRequests _requests;
	private readonly Dispatcher _dispatcher;
	private readonly Func<string, string> _describeReferenceChange;

	/// <summary>
	/// Initializes a new instance of the <see cref="StudioRequestMapper"/> class.
	/// </summary>
	/// <param name="requests">The requests of the studio of the session.</param>
	/// <param name="dispatcher">The dispatcher of the thread of the studio. It is given and not taken from the thread that makes the mapper: a mapper that was made on a pool thread would send every request to a dispatcher that nobody runs, and each request would wait for ever.</param>
	/// <param name="describeReferenceChange">Says, in the language of the user, what a change of the name of a picture in a script is, for the undo history of the studio; it is given the file name of the script.</param>
	public StudioRequestMapper(IScriptingStudioRequests requests, Dispatcher dispatcher, Func<string, string> describeReferenceChange)
	{
		_requests = requests;
		_dispatcher = dispatcher;
		_describeReferenceChange = describeReferenceChange;
	}

	/// <inheritdoc/>
	public Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken = default)
	{
		return OnStudioThreadAsync(async () =>
		{
			StudioLevelStatus status = await _requests.GetLevelStatusAsync(levelName, cancellationToken).ConfigureAwait(true);

			return new LevelScriptStatus(status.ScriptEntryDefined, status.StringDefined);
		});
	}

	/// <inheritdoc/>
	public Task<bool> RegisterLevelAsync(ScriptRegistration registration, CancellationToken cancellationToken = default)
	{
		return OnStudioThreadAsync(() => _requests.RegisterLevelAsync(
			new StudioLevelRegistration(registration.LevelName, registration.DataFileName, registration.AmbientSoundId, registration.Horizon),
			cancellationToken));
	}

	/// <inheritdoc/>
	public Task<bool> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken = default)
		=> OnStudioThreadAsync(() => _requests.RenameLevelAsync(oldName, newName, cancellationToken));

	/// <inheritdoc/>
	public Task<(bool CanRename, bool CanRemove)> CheckLevelChangesAsync(string levelName, CancellationToken cancellationToken = default)
		=> OnStudioThreadAsync(() => _requests.CheckLevelChangesAsync(levelName, cancellationToken));

	/// <inheritdoc/>
	public Task<bool> RemoveLevelAsync(string levelName, CancellationToken cancellationToken = default)
		=> OnStudioThreadAsync(() => _requests.RemoveLevelAsync(levelName, cancellationToken));

	/// <inheritdoc/>
	public Task AddPluginAsync(PluginScriptRequest plugin, CancellationToken cancellationToken = default)
	{
		return OnStudioThreadAsync(async () =>
		{
			// The plugin is named in the script (Plugin=) and has its string in the language file, as the old plugin manager asked for both.
			await _requests.AddPluginEntryAsync(plugin.PluginName, cancellationToken).ConfigureAwait(true);
			await _requests.AddNgStringAsync(plugin.PluginName, cancellationToken).ConfigureAwait(true);
		});
	}

	/// <inheritdoc/>
	public Task PluginsChangedAsync(CancellationToken cancellationToken = default)
		=> OnStudioThreadAsync(() => _requests.PluginsChangedAsync(cancellationToken));

	/// <inheritdoc/>
	public bool CanOpenAt => true;

	/// <inheritdoc/>
	public Task<bool> OpenAtAsync(ScriptLocation location, CancellationToken cancellationToken = default)
		=> OnStudioThreadAsync(() => _requests.OpenAtAsync(location.File, location.Line, location.Column, cancellationToken));

	/// <inheritdoc/>
	/// <remarks>The studio edits the document (open with its unsaved text, or closed), and the edits are worked out by Core from the text, so the studio needs no knowledge of the scripts.</remarks>
	public Task<bool> ChangeAsync(ScriptReferenceChange change, CancellationToken cancellationToken = default)
	{
		return OnStudioThreadAsync(() => _requests.ChangeTextAsync(
			change.File,
			text => ScriptReferenceEditor.Compute(text, change.Locator, change.OldValue, change.NewValue)?.Select(static edit => new ScriptTextChange(edit.Offset, edit.Length, edit.Text)).ToList(),
			_describeReferenceChange(System.IO.Path.GetFileName(change.File)),
			cancellationToken));
	}

	/// <inheritdoc/>
	public Task<bool> HasUnsavedChangesAsync(string file, CancellationToken cancellationToken = default)
		=> OnStudioThreadAsync(() => _requests.HasUnsavedChangesAsync(file, cancellationToken));

	private Task OnStudioThreadAsync(Func<Task> request)
		=> _dispatcher.CheckAccess() ? request() : _dispatcher.InvokeAsync(request).Task.Unwrap();

	private Task<T> OnStudioThreadAsync<T>(Func<Task<T>> request)
		=> _dispatcher.CheckAccess() ? request() : _dispatcher.InvokeAsync(request).Task.Unwrap();
}
