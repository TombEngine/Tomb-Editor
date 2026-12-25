#nullable enable

using System.Windows;
using System.Windows.Controls;

namespace TombEditor.Features.DockableViews.PalettePanel;

public partial class PaletteView : UserControl
{
	private PaletteViewModel? _viewModel;
	private PaletteGridFeed? _feed;

	public PaletteView()
	{
		InitializeComponent();

		SizeChanged += (_, _) => UpdateToolbarDock();
	}

	/// <summary>Shows the palette from now on. The grid of the panel is attached by itself, before.</summary>
	/// <param name="viewModel">The view model, which the panel ends.</param>
	/// <param name="feed">What gives the grid its colors, which the panel ends.</param>
	internal void Attach(PaletteViewModel viewModel, PaletteGridFeed feed)
	{
		_viewModel = viewModel;
		_feed = feed;
		DataContext = viewModel;
		feed.ShowDefaultPalette();
	}

	/// <summary>Docks the toolbar to the left when the panel is wide and to the top otherwise.</summary>
	private void UpdateToolbarDock()
	{
		bool left = ActualWidth >= ActualHeight * 2.0;
		var spacing = TryFindResource("Metric_SmallThicknessWidth") is double metric ? metric : 4.0;

		DockPanel.SetDock(PaletteToolbar, left ? Dock.Left : Dock.Top);
		PaletteToolbar.Orientation = left ? Orientation.Vertical : Orientation.Horizontal;
		PaletteToolbar.Margin = left ? new Thickness(0, 0, spacing, 0) : new Thickness(0, 0, 0, spacing);
	}

	public void Cleanup()
	{
		_feed?.Cleanup();
		_viewModel?.Cleanup();
	}

	/// <summary>Gives the panel and the level the default colors, unless the panel takes its colors from the texture.</summary>
	public void ResetPalette()
		=> _feed?.ResetPalette();
}
