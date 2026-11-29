using CommunityToolkit.Mvvm.ComponentModel;
using Nickelony.Toolkit.Localization;
using TombIDE.Core.PluginManager;

namespace TombIDE.Presentation.PluginManager;

/// <summary>
/// The details pane of the Plugin Manager (design V17, R3, R6, R10): the title band with the name of the selected plugin, the banner (the image that the plugin ships, at the width of the pane),
/// a compact header (the name of the plugin and, in muted text, its library), and the description, which is rendered as Markdown when it comes from a <c>.md</c> file and shown as plain text when it
/// comes from a <c>.txt</c> file (the file extension decides, never the text).
/// With no plugin selected the pane says what it will show.
/// </summary>
public sealed class PluginDetailsViewModel : ObservableObject
{
	private readonly PluginListViewModel _list;
	private readonly Localizer _text;

	private PluginInfo? _plugin;

	/// <summary>
	/// Creates the details.
	/// </summary>
	/// <param name="list">The list whose selected plugin the pane shows.</param>
	/// <param name="text">The texts.</param>
	public PluginDetailsViewModel(PluginListViewModel list, Localizer text)
	{
		_list = list;
		_text = text;

		list.SelectionChanged += (_, _) => Refresh();
		list.PluginsChanged += (_, _) => Refresh();

		Refresh();
	}

	/// <summary>Gets a value indicating whether a plugin is selected.</summary>
	public bool HasSelection => _plugin is not null;

	/// <summary>Gets the text of the title band: "Selected plugin: Lantern Light Effects".</summary>
	public string HeaderText => _plugin is null ? _text["TombIDE.Shell.PluginManager.Details.HeaderNone"] : _text.Format("TombIDE.Shell.PluginManager.Details.Header", _plugin.Name);

	/// <summary>Gets the name of the selected plugin.</summary>
	public string Title => _plugin?.Name ?? string.Empty;

	/// <summary>Gets the file name of the library of the selected plugin, in muted text under its name.</summary>
	public string DllName => _plugin?.DllFileName ?? string.Empty;

	/// <summary>Gets a value indicating whether the muted line with the library is shown: not for a plugin without a display name, whose name is the file name of its library already.</summary>
	public bool HasDllName => _plugin is { DisplayName: not null };

	/// <summary>Gets the image that the plugin ships as its logo, or <see langword="null"/>; the view loads it.</summary>
	public string? LogoPath => _plugin?.LogoPath;

	/// <summary>Gets a value indicating whether the plugin has a banner image.</summary>
	public bool HasLogo => LogoPath is not null;

	/// <summary>Gets the description of the plugin, or an empty text.</summary>
	public string Description => _plugin?.Description is { } description && description.Trim().Length > 0 ? description : string.Empty;

	/// <summary>Gets a value indicating whether the plugin has a description.</summary>
	public bool HasDescription => Description.Length > 0;

	/// <summary>Gets a value indicating whether the description is shown rendered as Markdown (the plugin ships it as a <c>.md</c> file).</summary>
	public bool IsMarkdown => HasDescription && _plugin?.DescriptionFormat == PluginDescriptionFormat.Markdown;

	/// <summary>Gets a value indicating whether the description is shown as plain text, which has its own line breaks.</summary>
	public bool IsPlainText => HasDescription && !IsMarkdown;

	private void Refresh()
	{
		PluginInfo? plugin = _list.SelectedRow?.Plugin;

		// The pane shows the selected plugin as the newest read left it: a read that changed nothing about it raises nothing.
		if (Equals(plugin, _plugin))
			return;

		_plugin = plugin;

		OnPropertyChanged(string.Empty);
	}
}
