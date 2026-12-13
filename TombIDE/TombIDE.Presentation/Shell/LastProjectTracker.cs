using NLog;
using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using TombIDE.Core.Settings;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// Remembers the project that is in front, so that the next start can open it when the user asked for that (<see cref="IdeSettings.OpenLastProjectAtStartup"/>). Going back to the start page
/// forgets it; the projects that close because the IDE ends do not. The project is remembered whether the setting is on or not, so turning the setting on needs no restart.
/// </summary>
public sealed class LastProjectTracker : IDisposable
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ShellViewModel _shell;
	private readonly IIdeSettingsStore _settings;

	private Task _pending = Task.CompletedTask;

	/// <summary>
	/// Creates the tracker and starts following the shell.
	/// </summary>
	/// <param name="shell">The shell whose project in front is remembered.</param>
	/// <param name="settings">The settings of the IDE, which hold the project.</param>
	public LastProjectTracker(ShellViewModel shell, IIdeSettingsStore settings)
	{
		_shell = shell;
		_settings = settings;

		_shell.PropertyChanged += OnShellPropertyChanged;
	}

	/// <summary>
	/// Finds the project that this start opens: the one that was in front when the IDE closed, when the user turned the setting on and the file is still there.
	/// </summary>
	/// <param name="settings">The settings of the IDE.</param>
	/// <returns>The project file, or <see langword="null"/> when the start page is shown.</returns>
	public static async Task<string?> FindProjectToOpenAsync(IIdeSettingsStore settings)
	{
		IdeSettings current = await settings.LoadAsync().ConfigureAwait(false);

		return current is { OpenLastProjectAtStartup: true, LastProjectFile: { Length: > 0 } file } && File.Exists(file) ? file : null;
	}

	/// <summary>
	/// Waits until the project that is in front is written to the settings.
	/// </summary>
	/// <returns>A task that completes when every change so far is written.</returns>
	public Task FlushAsync()
		=> _pending;

	/// <inheritdoc/>
	public void Dispose()
		=> _shell.PropertyChanged -= OnShellPropertyChanged;

	private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName != nameof(ShellViewModel.ActiveSession) || _shell.IsClosingAll)
			return;

		string? file = _shell.ActiveSession?.ProjectFile;

		_pending = RecordAsync(_pending, file);
	}

	private async Task RecordAsync(Task previous, string? file)
	{
		await previous.ConfigureAwait(false);

		try
		{
			_ = await _settings.UpdateAsync(current => string.Equals(current.LastProjectFile, file, StringComparison.Ordinal) ? current : current with { LastProjectFile = file }).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// What was in front is a convenience: a settings file that cannot be written now only means that the next start shows the start page.
			s_logger.Warn(exception, "The project in front could not be remembered.");
		}
	}
}
