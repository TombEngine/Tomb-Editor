using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents.Views.Autosave;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Saves the changed files without being asked, when the user turned that on (plan T36).
/// </summary>
/// <remarks>
/// <para>
/// Off by default, as in WinForms, which never saved unasked (it wrote <c>.backup</c> sidecars; drafts replace them and are always on). When on, a
/// changed file is saved once its document has been quiet for the autosave delay, and when the main window of TombIDE loses the focus. Turning the setting
/// on or off takes effect at once.
/// </para>
/// <para>
/// Every save of the autosaver is announced as <see cref="DocumentSaveOrigin.Autosave"/>, so build on save (phase 6) never runs after one. The
/// autosaver leaves a document whose file changed on disk alone (the external-change prompt decides), and a document that an editor holds text back from.
/// </para>
/// </remarks>
internal sealed class DocumentAutosaveService(
	DocumentSession documents,
	ISettings settings,
	ProjectScope scope,
	StudioDocumentOptions options,
	IUiDispatcher dispatcher,
	ILogger<DocumentAutosaveService> logger) : IStudioStartupStep, IDisposable
{
	private DocumentAutosaver? _autosaver;
	private IDisposable? _subscription;
	private bool _isDisposed;

	/// <summary>
	/// Gets a value indicating whether the autosaver is running.
	/// </summary>
	public bool IsRunning => _autosaver is not null;

	/// <summary>
	/// Gets the result of the last autosave pass (what it saved and what it left alone), or <see langword="null"/> before the first; a signal for the tests,
	/// so a test that expects a file to be left alone waits for the pass that left it.
	/// </summary>
	internal AutosavedEventArgs? LastPass { get; private set; }

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Drafts;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		Apply(settings.Get(StudioSettings.DocumentsAutoSave));

		// The setting can change from any thread (the options window, a hand edit of the file); the autosaver is made and disposed on the UI thread.
		_subscription = settings.Subscribe(StudioSettings.DocumentsAutoSave, enabled => dispatcher.Post(() => Apply(enabled)));
		scope.MainWindowFocusChanged += HandleMainWindowFocusChanged;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		_isDisposed = true;
		_subscription?.Dispose();
		scope.MainWindowFocusChanged -= HandleMainWindowFocusChanged;
		Stop();
	}

	private void Apply(bool enabled)
	{
		if (_isDisposed)
			return;

		Stop();

		if (!enabled)
			return;

		_autosaver = new DocumentAutosaver(
			documents.Coordinator,
			dispatcher,
			new DocumentAutosaveOptions { SaveOnFocusLoss = true, IdleDelay = options.AutosaveDelay });

		_autosaver.Autosaved += HandleAutosaved;

		logger.LogInformation("Autosave is on.");
	}

	private void Stop()
	{
		if (_autosaver is null)
			return;

		_autosaver.Autosaved -= HandleAutosaved;
		_autosaver.Dispose();
		_autosaver = null;
	}

	private void HandleAutosaved(object? sender, AutosavedEventArgs e)
	{
		LastPass = e;

		foreach (var saved in e.Result.Saved)
			documents.NotifySaved(saved.DocumentUri, DocumentSaveOrigin.Autosave);

		foreach (var skipped in e.Result.NotSaved)
			logger.LogDebug("Autosave left {Document} as it is ({Reason}: a changed file, an untitled document or an editor that holds text back).", skipped.DocumentUri, skipped.Kind);
	}

	private void HandleMainWindowFocusChanged(object? sender, bool isFocused)
	{
		if (!isFocused)
			_autosaver?.HandleFocusLost();
	}
}
