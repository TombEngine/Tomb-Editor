#nullable enable

using System.Windows.Controls;

namespace TombEditor.Features.DockableViews.RoomsPanel;

public partial class RoomsView : UserControl
{
    private RoomsViewModel? _viewModel;

    public RoomsView()
    {
        InitializeComponent();
    }

    /// <summary>Shows the rooms of the open level from now on.</summary>
    /// <param name="viewModel">The view model, which the panel ends.</param>
    internal void Attach(RoomsViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    public void Cleanup() => _viewModel?.Cleanup();

    private void RoomsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RoomsList.SelectedItem is { } selected)
            RoomsList.ScrollIntoView(selected);
    }
}
