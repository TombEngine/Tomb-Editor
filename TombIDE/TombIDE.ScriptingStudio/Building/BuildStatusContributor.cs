using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.StatusBar;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Building;

/// <summary>
/// The build state segment of the status bar (right zone): it shows what the last build did, and nothing before the first one.
/// </summary>
internal sealed class BuildStatusContributor : IStatusBarContributor, IDisposable
{
	private readonly BuildService _build;
	private readonly ILocalizationService _localization;
	private readonly TextBlock _text = StatusBarItems.CreateText(isVisible: false);

	/// <summary>
	/// Initializes a new instance of the <see cref="BuildStatusContributor"/> class.
	/// </summary>
	/// <param name="build">The build service.</param>
	/// <param name="localization">The localization service.</param>
	public BuildStatusContributor(BuildService build, ILocalizationService localization)
	{
		_build = build;
		_localization = localization;

		build.StateChanged += HandleStateChanged;
	}

	/// <inheritdoc/>
	public IEnumerable<StatusBarSegment> CreateSegments()
	{
		yield return new StatusBarSegment("build.state", StatusBarZone.Right, 5, _text);
	}

	/// <inheritdoc/>
	public void Dispose()
		=> _build.StateChanged -= HandleStateChanged;

	private void HandleStateChanged(object? sender, EventArgs e)
	{
		_text.Visibility = _build.State == BuildState.Idle ? Visibility.Collapsed : Visibility.Visible;
		_text.Text = _localization["~TombIDE.Build.State." + _build.State];
	}
}
