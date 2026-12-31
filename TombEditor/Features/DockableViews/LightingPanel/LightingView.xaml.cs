#nullable enable

using System.Windows.Controls;

namespace TombEditor.Features.DockableViews.LightingPanel;

public partial class LightingView : UserControl
{
	private LightingViewModel? _viewModel;

	public LightingView()
	{
		InitializeComponent();
	}

	/// <summary>Shows the selected light from now on.</summary>
	/// <param name="viewModel">The view model, which the panel ends.</param>
	internal void Attach(LightingViewModel viewModel)
	{
		_viewModel = viewModel;
		DataContext = viewModel;
	}

	public void Cleanup()
	{
		_viewModel?.Cleanup();
	}
}
