using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using TombLib.Workbench.Wpf.Options;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The page "Startup" of the Options window: how the IDE starts, and whether it looks for updates by itself. It owns no setting of the studio; the choices are the shell's
/// (<see cref="IStartupPreferences"/>), and the page stages them until Apply, as the other pages do.
/// </summary>
internal sealed class StartupOptionsPage : IOptionsResettablePage
{
	private readonly IStartupPreferences _preferences;
	private readonly ILocalizationService _localization;

	private bool _openLastProject;
	private bool _checkForUpdates;

	/// <summary>
	/// Initializes a new instance of the <see cref="StartupOptionsPage"/> class.
	/// </summary>
	/// <param name="preferences">The choices of the shell.</param>
	/// <param name="localization">The texts.</param>
	public StartupOptionsPage(IStartupPreferences preferences, ILocalizationService localization)
	{
		_preferences = preferences;
		_localization = localization;
		_openLastProject = preferences.OpenLastProjectAtStartup;
		_checkForUpdates = preferences.CheckForUpdatesAutomatically;
	}

	/// <inheritdoc/>
	public string Id => "Startup";

	/// <inheritdoc/>
	public string Title => _localization["~TombIDE.Settings.Page.Startup"];

	/// <inheritdoc/>
	public IReadOnlyList<string> Keywords => [_localization["~TombIDE.Settings.Startup.Keywords"]];

	/// <inheritdoc/>
	public int Order => 16;

	/// <inheritdoc/>
	public bool HasChanges => _openLastProject != _preferences.OpenLastProjectAtStartup || _checkForUpdates != _preferences.CheckForUpdatesAutomatically;

	/// <inheritdoc/>
	public bool IsPerUser => true;

	/// <inheritdoc/>
	public FrameworkElement CreateContent(OptionsViewModel owner)
	{
		var panel = new StackPanel { Margin = new Thickness(12.0) };

		AddChoice(panel, "~TombIDE.Settings.Startup.OpenLastProject", "~TombIDE.Settings.Startup.OpenLastProjectDescription", _openLastProject, value => _openLastProject = value, 0.0);
		AddChoice(panel, "~TombIDE.Settings.Startup.CheckForUpdates", "~TombIDE.Settings.Startup.CheckForUpdatesDescription", _checkForUpdates, value => _checkForUpdates = value, 12.0);

		return panel;
	}

	/// <inheritdoc/>
	public bool Search(string text)
		=> Title.Contains(text, StringComparison.OrdinalIgnoreCase)
			|| _localization["~TombIDE.Settings.Startup.OpenLastProject"].Contains(text, StringComparison.OrdinalIgnoreCase)
			|| _localization["~TombIDE.Settings.Startup.CheckForUpdates"].Contains(text, StringComparison.OrdinalIgnoreCase)
			|| Keywords.Any(keyword => keyword.Contains(text, StringComparison.OrdinalIgnoreCase));

	/// <inheritdoc/>
	public Task<string?> ApplyAsync(CancellationToken cancellationToken)
		=> Task.FromResult(Save(_openLastProject, _checkForUpdates));

	/// <inheritdoc/>
	public Task<string?> ResetToDefaultsAsync(CancellationToken cancellationToken)
	{
		_openLastProject = false;
		_checkForUpdates = true;

		return Task.FromResult(Save(false, true));
	}

	/// <inheritdoc/>
	public void Cancel()
	{
		_openLastProject = _preferences.OpenLastProjectAtStartup;
		_checkForUpdates = _preferences.CheckForUpdatesAutomatically;
	}

	// A check box with its description under it; the choice is staged until Apply.
	private void AddChoice(StackPanel panel, string labelKey, string descriptionKey, bool isChecked, Action<bool> stage, double gap)
	{
		var box = new CheckBox
		{
			Content = _localization[labelKey],
			IsChecked = isChecked,
			Margin = new Thickness(0.0, gap, 0.0, 0.0)
		};

		box.Checked += (_, _) => stage(true);
		box.Unchecked += (_, _) => stage(false);

		var description = new TextBlock
		{
			Text = _localization[descriptionKey],
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(20.0, 4.0, 0.0, 0.0),
			Opacity = 0.7
		};

		_ = panel.Children.Add(box);
		_ = panel.Children.Add(description);
	}

	private string? Save(bool openLastProject, bool checkForUpdates)
	{
		try
		{
			_preferences.OpenLastProjectAtStartup = openLastProject;
			_preferences.CheckForUpdatesAutomatically = checkForUpdates;

			return null;
		}
		catch (IOException exception)
		{
			return exception.Message;
		}
	}
}
