#nullable enable

using System;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using TombEditor.Features.ContextMenus;

namespace TombEditor.Features.Panel3D.ToolPalette;

public partial class ToolboxView : UserControl
{
    private readonly DispatcherTimer _contextMenuTimer;
    private ToolboxViewModel? _viewModel;
    private GridPaintWpfContextMenu? _gridPaintMenuItems;
    private ContextMenu? _gridPaintMenu;

    public ToolboxView()
    {
        InitializeComponent();

        _contextMenuTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _contextMenuTimer.Tick += OnContextMenuTimerTick;
    }

    /// <summary>Shows the tools of the mode from now on.</summary>
    /// <param name="viewModel">The view model, which the palette ends.</param>
    /// <param name="gridPaintMenu">The menu of the grid paint tool.</param>
    internal void Attach(ToolboxViewModel viewModel, GridPaintWpfContextMenu gridPaintMenu)
    {
        _viewModel = viewModel;
        _gridPaintMenuItems = gridPaintMenu;
        DataContext = viewModel;
    }

    /// <summary>Stops pending interaction and hears no message afterwards.</summary>
    public void Cleanup()
    {
        _contextMenuTimer.Stop();
        _viewModel?.Cleanup();

        if (_gridPaintMenu is not null)
            _gridPaintMenu.IsOpen = false;
    }

    private void OnGridPaintMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.RightButton == MouseButtonState.Pressed)
            ShowGridPaintContextMenu();
        else
            _contextMenuTimer.Start();
    }

    private void OnGridPaintMouseUp(object sender, MouseButtonEventArgs e) => _contextMenuTimer.Stop();

    private void OnContextMenuTimerTick(object? sender, EventArgs e)
    {
        _contextMenuTimer.Stop();
        ShowGridPaintContextMenu();
    }

    private void ShowGridPaintContextMenu()
    {
        if (_gridPaintMenuItems is null)
            return;

        _gridPaintMenu = _gridPaintMenuItems.Create();
        _gridPaintMenu.PlacementTarget = this;
        _gridPaintMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        _gridPaintMenu.IsOpen = true;
    }
}
