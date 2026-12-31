#nullable enable

using System.Windows.Controls;

namespace TombEditor.Features.DockableViews.SectorOptionsPanel;

public partial class SectorOptionsView : UserControl
{
    private SectorOptionsViewModel? _viewModel;

    public SectorOptionsView()
    {
        InitializeComponent();
    }

    /// <summary>Shows the buttons for the sectors from now on. The grid of the panel is attached by itself, before.</summary>
    /// <param name="viewModel">The view model, which the panel ends.</param>
    internal void Attach(SectorOptionsViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    public void Cleanup()
    {
        _viewModel?.Cleanup();
        Panel2DGridControl.Dispose();
    }
}
