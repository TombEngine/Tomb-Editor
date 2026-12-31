using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows.Input;

namespace TombIDE.Presentation.Shell.Sidebar;

/// <summary>
/// A tile of the sidebar for a mode of the project in front (Levels, Script, VS Code, Plugins, Utilities): a picture of 24 px over a label of 10 px. Choosing it shows the page of the mode, or,
/// for Visual Studio Code, opens the script folder in the code editor; the tile of the mode that is shown is selected.
/// </summary>
public sealed class SidebarModeViewModel : ObservableObject
{
	private bool _isSelected;
	private bool _needsAttention;
	private bool _pulseRequested;

	/// <summary>
	/// Creates the tile.
	/// </summary>
	/// <param name="id">The id of the mode (the id of its page; <c>vscode</c> for the code editor).</param>
	/// <param name="label">The label under the picture.</param>
	/// <param name="tooltip">The tooltip.</param>
	/// <param name="iconKey">The key of the picture.</param>
	/// <param name="command">What choosing the tile does.</param>
	public SidebarModeViewModel(string id, string label, string tooltip, string iconKey, ICommand command)
	{
		Id = id;
		Label = label;
		Tooltip = tooltip;
		IconKey = iconKey;
		Command = command;
	}

	/// <summary>Gets the id of the mode.</summary>
	public string Id { get; }

	/// <summary>Gets the label under the picture.</summary>
	public string Label { get; }

	/// <summary>Gets the tooltip.</summary>
	public string Tooltip { get; }

	/// <summary>Gets the key of the picture.</summary>
	public string IconKey { get; }

	/// <summary>Gets what choosing the tile does.</summary>
	public ICommand Command { get; }

	/// <summary>Gets or sets a value indicating whether the tile draws attention to its mode (it pulses once and keeps a dot): something changed there while the page was not open.</summary>
	public bool NeedsAttention
	{
		get => _needsAttention;
		set
		{
			if (SetProperty(ref _needsAttention, value))
				OnPropertyChanged(nameof(AttentionStatus));
		}
	}

	/// <summary>Gets or sets the text that tells a screen reader what the dot says ("New content"); it is read while <see cref="NeedsAttention"/> is <see langword="true"/>.</summary>
	public string AttentionText { get; set; } = string.Empty;

	/// <summary>Gets the status of the tile for a screen reader: <see cref="AttentionText"/> while the tile needs attention, otherwise nothing.</summary>
	public string AttentionStatus => _needsAttention ? AttentionText : string.Empty;

	/// <summary>
	/// Gets or sets a value indicating whether the tile pulses: the view plays its one pulse when this becomes <see langword="true"/> (also when the tile is made with it <see langword="true"/>).
	/// The view model sets it once for each piece of new content, so that a tile that is made again later does not pulse again.
	/// </summary>
	public bool PulseRequested
	{
		get => _pulseRequested;
		set => SetProperty(ref _pulseRequested, value);
	}

	/// <summary>Gets or sets a value indicating whether the mode is the one that is shown.</summary>
	public bool IsSelected
	{
		get => _isSelected;
		set => SetProperty(ref _isSelected, value);
	}
}
