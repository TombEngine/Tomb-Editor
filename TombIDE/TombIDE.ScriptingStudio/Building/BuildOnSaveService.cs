using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Building;

/// <summary>
/// Builds when a file is saved (plan T13, D8, T36): after an explicit save by the user of a script, include or language file, without stealing the focus.
/// </summary>
/// <remarks>
/// <para>
/// Only a save by the user builds (<see cref="DocumentSaveOrigin.User"/>: Save, Save All, a save from a prompt); an autosave or a save by an automation never
/// does, and neither does a save that the Build command makes itself. Whether it builds is the <c>&lt;language&gt;.build.onSave</c> setting of the language that owns
/// the saved file, and the builders that run are the ones whose triggers match the file (the profile says which); a profile whose triggered builder cannot
/// build on save (NG_Center, the external compilers) builds nothing. Saves that come in a burst (Save All) are coalesced into one build, and a build in
/// progress is canceled by the next one. A failure never opens a dialog: it is in the Problems list, the output and the status bar.
/// </para>
/// </remarks>
internal sealed class BuildOnSaveService(
	DocumentSession documents,
	BuildService build,
	LanguageBindingRegistry bindings,
	ISettingsRegistry registry,
	ISettings settings,
	ILogger<BuildOnSaveService> logger) : IStudioStartupStep, IDisposable
{
	/// <summary>
	/// How long saves are collected before the build starts, so Save All builds once.
	/// </summary>
	public static readonly TimeSpan CoalesceDelay = TimeSpan.FromMilliseconds(150.0);

	private readonly HashSet<string> _pendingPaths = new(StringComparer.OrdinalIgnoreCase);
	private DispatcherTimer? _timer;
	private bool _isDisposed;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Modules;

	/// <summary>
	/// Gets a value indicating whether saves are collected and a build follows them once the wait is over.
	/// </summary>
	public bool HasPending => _pendingPaths.Count > 0;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = CoalesceDelay };
		_timer.Tick += HandleTimerTick;

		documents.Saved += HandleSaved;

		return Task.CompletedTask;
	}

	/// <summary>
	/// Tells whether saving a file builds now, from the origin of the save and the settings.
	/// </summary>
	/// <param name="filePath">The saved file.</param>
	/// <param name="origin">Who saved it.</param>
	/// <returns><see langword="true"/> when a build on save follows.</returns>
	public bool BuildsOnSave(string filePath, DocumentSaveOrigin origin)
	{
		if (origin != DocumentSaveOrigin.User || build.IsSavingForBuild)
			return false;

		return IsEnabledFor(filePath) && build.GetBuildOnSaveBuilders(filePath).Count > 0;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		documents.Saved -= HandleSaved;

		if (_timer is not null)
		{
			_timer.Stop();
			_timer.Tick -= HandleTimerTick;
		}
	}

	private bool IsEnabledFor(string filePath)
	{
		if (bindings.FindBinding(filePath) is not { } binding)
			return false;

		return registry.Find(binding.Key.Language.Value + ".build.onSave") is SettingDescriptor<bool> descriptor && settings.Get(descriptor);
	}

	private void HandleSaved(object? sender, DocumentSavedEventArgs e)
	{
		if (e.DocumentUri.LocalPath is not { } path || !BuildsOnSave(path, e.Origin))
			return;

		_pendingPaths.Add(path);

		// Each save restarts the wait, so a burst of saves builds once, after the last.
		_timer?.Stop();
		_timer?.Start();
	}

	private void HandleTimerTick(object? sender, EventArgs e)
	{
		_timer?.Stop();

		if (_pendingPaths.Count == 0)
			return;

		string[] paths = [.. _pendingPaths];

		_pendingPaths.Clear();

		// Save All over files with different triggers builds the builders of every saved file once, in the order they were first named.
		IReadOnlyList<BuilderBinding> builders = [.. paths.SelectMany(build.GetBuildOnSaveBuilders).Distinct()];

		if (builders.Count == 0)
			return;

		_ = RunAsync(builders, paths[^1]);
	}

	private async Task RunAsync(IReadOnlyList<BuilderBinding> builders, string path)
	{
		try
		{
			_ = await build.BuildOnSaveAsync(builders, path).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			logger.LogError(exception, "The build after saving {Path} failed.", path);
		}
	}
}
