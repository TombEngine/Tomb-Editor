using CommunityToolkit.Mvvm.ComponentModel;
using Nickelony.Toolkit.Localization;
using TombIDE.Core.PluginManager;

namespace TombIDE.Presentation.PluginManager;

/// <summary>
/// A plugin in the list (design V17, R10): the name that the plugin gives itself, with the file name of its library under it in muted text; at the end of the selected row the actions of the
/// plugin, and, for a plugin that is installed now, the slim progress bar of the install with its step and the cancel button. A plugin without a display name shows the file name of its library
/// as its name, and no second line, which would say the same twice.
/// </summary>
public sealed class PluginRowViewModel : ObservableObject
{
	private readonly Localizer _text;

	private PluginInfo? _plugin;
	private string _name;
	private double _installFraction;
	private string _installText = string.Empty;
	private bool _canCancelInstall = true;

	private PluginRowViewModel(PluginInfo? plugin, string name, Localizer text)
	{
		_text = text;
		_plugin = plugin;
		_name = name;
	}

	/// <summary>Gets the plugin as the list read it, or <see langword="null"/> for the row of a plugin that is being installed and is not in the project yet.</summary>
	public PluginInfo? Plugin => _plugin;

	/// <summary>Gets the name that the row shows.</summary>
	public string Name => _name;

	/// <summary>Gets the file name of the library, the muted line under the name; empty when the name is the file name already.</summary>
	public string DllText => _plugin is { DisplayName: not null } plugin ? plugin.DllFileName : string.Empty;

	/// <summary>Gets a value indicating whether the row has the muted second line.</summary>
	public bool HasDllText => DllText.Length > 0;

	/// <summary>Gets a value indicating whether the engine folder has this version of the library of the plugin: a plugin that has not shows Install in place of Remove.</summary>
	public bool IsDeployed => _plugin?.IsDeployed ?? true;

	/// <summary>Gets a value indicating whether the plugin is in the project, and not deployed to the engine yet.</summary>
	public bool NeedsDeploy => _plugin is { IsDeployed: false };

	/// <summary>Gets a value indicating whether the row is the row of a plugin that is being installed.</summary>
	public bool IsInstalling => _plugin is null;

	/// <summary>Gets how far the install is, from 0 to 1.</summary>
	public double InstallFraction
	{
		get => _installFraction;
		private set => SetProperty(ref _installFraction, value);
	}

	/// <summary>Gets the step of the install, the text that stands in the place of the file name while it runs.</summary>
	public string InstallText
	{
		get => _installText;
		private set => SetProperty(ref _installText, value);
	}

	/// <summary>Gets a value indicating whether canceling still stops the install.</summary>
	public bool CanCancelInstall
	{
		get => _canCancelInstall;
		private set => SetProperty(ref _canCancelInstall, value);
	}

	/// <summary>
	/// Makes the row of a plugin that the list read.
	/// </summary>
	/// <param name="plugin">The plugin.</param>
	/// <param name="text">The texts.</param>
	/// <returns>The row.</returns>
	public static PluginRowViewModel For(PluginInfo plugin, Localizer text)
		=> new(plugin, plugin.Name, text);

	/// <summary>
	/// Makes the row of a plugin that is being installed: it has no plugin yet, so it is named after what is installed from.
	/// </summary>
	/// <param name="sourceName">The name of the zip file (without its extension) or of the folder.</param>
	/// <param name="text">The texts.</param>
	/// <returns>The row.</returns>
	public static PluginRowViewModel ForInstall(string sourceName, Localizer text)
	{
		var row = new PluginRowViewModel(null, sourceName, text);

		row.InstallText = text["TombIDE.Shell.PluginManager.Install.Step.Reading"];

		return row;
	}

	/// <summary>
	/// Takes what a newer read of the same plugin says.
	/// </summary>
	/// <param name="plugin">The plugin.</param>
	public void Update(PluginInfo plugin)
	{
		_plugin = plugin;
		_name = plugin.Name;

		OnPropertyChanged(nameof(Plugin));
		OnPropertyChanged(nameof(Name));
		OnPropertyChanged(nameof(DllText));
		OnPropertyChanged(nameof(HasDllText));
		OnPropertyChanged(nameof(IsDeployed));
		OnPropertyChanged(nameof(NeedsDeploy));
	}

	/// <summary>
	/// Shows how far the install of the row is.
	/// </summary>
	/// <param name="progress">What the install reported.</param>
	public void ReportInstall(PluginProgress progress)
	{
		InstallFraction = progress.Fraction;
		CanCancelInstall = progress.CanCancel;
		InstallText = progress.Step switch
		{
			PluginStep.Reading => _text["TombIDE.Shell.PluginManager.Install.Step.Reading"],
			PluginStep.Copying => _text.Format("TombIDE.Shell.PluginManager.Install.Step.Copying", (int)(progress.Fraction * 100.0)),
			_ => _text["TombIDE.Shell.PluginManager.Install.Step.Deploying"]
		};
	}
}
