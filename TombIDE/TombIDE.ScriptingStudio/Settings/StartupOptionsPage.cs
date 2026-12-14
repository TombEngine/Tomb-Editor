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
/// The page "Startup" of the Options window: how the IDE starts. It owns no setting of the studio; the choices are the shell's (<see cref="IStartupPreferences"/>), and the page stages them
/// until Apply, as the other pages do.
/// </summary>
internal sealed class StartupOptionsPage : IOptionsResettablePage
{
	private readonly IStartupPreferences _preferences;
	private readonly ILocalizationService _localization;

	private bool _openLastProject;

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
	public bool HasChanges => _openLastProject != _preferences.OpenLastProjectAtStartup;

	/// <inheritdoc/>
	public bool IsPerUser => true;

	/// <inheritdoc/>
	public FrameworkElement CreateContent(OptionsViewModel owner)
	{
		var box = new CheckBox
		{
			Content = _localization["~TombIDE.Settings.Startup.OpenLastProject"],
			IsChecked = _openLastProject
		};

		box.Checked += (_, _) => _openLastProject = true;
		box.Unchecked += (_, _) => _openLastProject = false;

		var description = new TextBlock
		{
			Text = _localization["~TombIDE.Settings.Startup.OpenLastProjectDescription"],
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(20.0, 4.0, 0.0, 0.0),
			Opacity = 0.7
		};

		var panel = new StackPanel { Margin = new Thickness(12.0) };

		_ = panel.Children.Add(box);
		_ = panel.Children.Add(description);

		return panel;
	}

	/// <inheritdoc/>
	public bool Search(string text)
		=> Title.Contains(text, StringComparison.OrdinalIgnoreCase)
			|| _localization["~TombIDE.Settings.Startup.OpenLastProject"].Contains(text, StringComparison.OrdinalIgnoreCase)
			|| Keywords.Any(keyword => keyword.Contains(text, StringComparison.OrdinalIgnoreCase));

	/// <inheritdoc/>
	public Task<string?> ApplyAsync(CancellationToken cancellationToken)
		=> Task.FromResult(Save(_openLastProject));

	/// <inheritdoc/>
	public Task<string?> ResetToDefaultsAsync(CancellationToken cancellationToken)
	{
		_openLastProject = false;

		return Task.FromResult(Save(false));
	}

	/// <inheritdoc/>
	public void Cancel()
		=> _openLastProject = _preferences.OpenLastProjectAtStartup;

	private string? Save(bool value)
	{
		try
		{
			_preferences.OpenLastProjectAtStartup = value;

			return null;
		}
		catch (IOException exception)
		{
			return exception.Message;
		}
	}
}
