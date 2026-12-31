#nullable enable

using System.Windows.Controls;

namespace TombEditor.Features.DockableViews.RoomOptionsPanel;

public partial class RoomOptionsView : UserControl
{
    private RoomOptionsViewModel? _viewModel;

    public RoomOptionsView()
    {
        InitializeComponent();
        RoomSearchComboBox.IsSearchable = static item => item is RoomListItem { IsEmpty: false };
        tagsBox.IsKeyboardFocusWithinChanged += (_, _) => _viewModel?.EndTagInput();
    }

    /// <summary>Shows the options of the selected room from now on.</summary>
    /// <param name="viewModel">The view model, which the panel ends.</param>
    internal void Attach(RoomOptionsViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        viewModel.ShowLevel();
    }

    public void FocusRoomSearch() => RoomSearchComboBox.OpenAndFocusSearch();

    public void Cleanup() => _viewModel?.Cleanup();
}
