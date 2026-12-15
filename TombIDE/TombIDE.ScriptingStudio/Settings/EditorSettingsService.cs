using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// Gives the editors the settings of the text editor and keeps them current (plan phase 8): every view takes <see cref="Current"/> when it opens, and a change of a setting
/// (from the Options window, a hand edit of a JSON file, or a project file that arrived) reaches the open views at once.
/// </summary>
/// <remarks>
/// A burst of changes (Apply writes several settings) is read once, on the UI thread, after the last one.
/// </remarks>
internal sealed class EditorSettingsService : IDisposable
{
	private readonly ISettings _settings;
	private readonly IUiDispatcher _dispatcher;

	private bool _isPending;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="EditorSettingsService"/> class.
	/// </summary>
	/// <param name="settings">The settings.</param>
	/// <param name="dispatcher">The UI dispatcher.</param>
	public EditorSettingsService(ISettings settings, IUiDispatcher dispatcher)
	{
		_settings = settings;
		_dispatcher = dispatcher;

		Current = Read();

		_settings.SettingChanged += HandleSettingChanged;
	}

	/// <summary>
	/// Occurs on the UI thread when the settings of the editor changed.
	/// </summary>
	public event EventHandler? Changed;

	/// <summary>
	/// Gets the settings that an editor takes.
	/// </summary>
	public ScriptEditorSettings Current { get; private set; }

	/// <summary>
	/// Gives a view the current settings.
	/// </summary>
	/// <param name="view">The view.</param>
	public void Apply(ScriptEditorView view)
		=> view.ApplySettings(Current);

	/// <inheritdoc/>
	public void Dispose()
	{
		_isDisposed = true;
		_settings.SettingChanged -= HandleSettingChanged;
	}

	private ScriptEditorSettings Read()
		=> EditorSettings.Create(_settings.GetValue);

	private void HandleSettingChanged(object? sender, SettingChangedEventArgs e)
	{
		if (!e.Id.StartsWith("editor.", StringComparison.Ordinal) || _isPending)
			return;

		_isPending = true;

		// The notifications of one write come together; the first one schedules the read, which then sees all of them.
		_dispatcher.Post(() =>
		{
			_isPending = false;

			if (_isDisposed)
				return;

			Current = Read();
			Changed?.Invoke(this, EventArgs.Empty);
		});
	}
}
