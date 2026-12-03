using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.FindReplace;
using Nickelony.CodeKit.Editor.Wpf.FindReplace;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// What every find widget of the editors shares and the user keeps: the last search texts, the last replacement texts and the width of the widget (plan owner feedback 3, F7).
/// </summary>
/// <remarks>
/// The texts and the width are read from the user settings when the first widget needs them, and written back when they change. The width is the one that the user chose with the grip of
/// any widget, so all widgets take it.
/// </remarks>
internal sealed class FindWidgetState : IDisposable
{
	private readonly ISettings _settings;
	private readonly ILogger _logger;
	private readonly List<FindBar> _bars = [];

	// The writes go one after the other: two writes in flight read the same file and the second one would lose the value of the first.
	private readonly SemaphoreSlim _writes = new(1, 1);

	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="FindWidgetState"/> class.
	/// </summary>
	/// <param name="settings">The settings that keep the values for the user.</param>
	/// <param name="logger">The logger.</param>
	public FindWidgetState(ISettings settings, ILogger<FindWidgetState> logger)
	{
		_settings = settings;
		_logger = logger;

		RequestedWidth = double.NaN;

		SearchHistory.Changed += HandleSearchHistoryChanged;
		ReplaceHistory.Changed += HandleReplaceHistoryChanged;
	}

	/// <summary>
	/// Reads the texts and the width from the settings of the user. The studio does it once the settings are loaded, which is after the services are made.
	/// </summary>
	public void Load()
	{
		SearchHistory.Restore(_settings.Get(FindWidgetSettings.SearchHistory));
		ReplaceHistory.Restore(_settings.Get(FindWidgetSettings.ReplaceHistory));

		double width = _settings.Get(FindWidgetSettings.Width);

		RequestedWidth = width > 0.0 ? width : double.NaN;
	}

	/// <summary>
	/// Gets the last search texts, the newest first.
	/// </summary>
	public FindHistory SearchHistory { get; } = new();

	/// <summary>
	/// Gets the last replacement texts, the newest first.
	/// </summary>
	public FindHistory ReplaceHistory { get; } = new();

	/// <summary>
	/// Gets the width that the user chose, or <see cref="double.NaN"/> while none was chosen.
	/// </summary>
	public double RequestedWidth { get; private set; }

	/// <summary>
	/// Gives a bar the texts and the width, and keeps them in step with the other bars.
	/// </summary>
	/// <param name="bar">The bar of an editor view.</param>
	public void Attach(FindBar bar)
	{
		ArgumentNullException.ThrowIfNull(bar);

		bar.FindHistory = SearchHistory;
		bar.ReplaceHistory = ReplaceHistory;
		bar.RequestedWidth = RequestedWidth;
		bar.ResizeCompleted += HandleResizeCompleted;

		_bars.Add(bar);
	}

	/// <summary>
	/// Lets go of a bar whose view closes.
	/// </summary>
	/// <param name="bar">The bar of an editor view.</param>
	public void Detach(FindBar bar)
	{
		bar.ResizeCompleted -= HandleResizeCompleted;

		_ = _bars.Remove(bar);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		SearchHistory.Changed -= HandleSearchHistoryChanged;
		ReplaceHistory.Changed -= HandleReplaceHistoryChanged;

		foreach (FindBar bar in _bars.ToList())
			Detach(bar);
	}

	private void HandleSearchHistoryChanged(object? sender, EventArgs e)
		=> Save(FindWidgetSettings.SearchHistory, [.. SearchHistory.Items]);

	private void HandleReplaceHistoryChanged(object? sender, EventArgs e)
		=> Save(FindWidgetSettings.ReplaceHistory, [.. ReplaceHistory.Items]);

	// The user let go of the grip of a widget: the width is kept, and every other widget takes it.
	private void HandleResizeCompleted(object? sender, EventArgs e)
	{
		if (sender is not FindBar source)
			return;

		RequestedWidth = source.RequestedWidth;

		foreach (FindBar bar in _bars.Where(bar => !ReferenceEquals(bar, source)))
			bar.RequestedWidth = RequestedWidth;

		Save(FindWidgetSettings.Width, double.IsNaN(RequestedWidth) ? 0.0 : RequestedWidth);
	}

	private async void Save<T>(SettingDescriptor<T> descriptor, T value)
	{
		await _writes.WaitAsync().ConfigureAwait(true);

		try
		{
			SettingsWriteResult result = await _settings.SetAsync(descriptor, value).ConfigureAwait(true);

			if (!result.Succeeded)
				_logger.LogWarning("The setting {Id} of the find widget was not saved: {Reason}", descriptor.Id, result.Reason);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The setting {Id} of the find widget was not saved.", descriptor.Id);
		}
		finally
		{
			_ = _writes.Release();
		}
	}
}
