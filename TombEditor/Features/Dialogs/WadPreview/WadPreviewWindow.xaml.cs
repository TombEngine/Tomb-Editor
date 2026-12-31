#nullable enable

using System;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using TombEditor.Controls;
using TombEditor.Settings;
using TombLib.Wad;
using TombLib.WPF.CustomControls;
using TombLib.WPF.Input;

namespace TombEditor.Features.Dialogs.WadPreview;

/// <summary>
/// Borderless pop-up that previews a <see cref="Wad2"/>: a WAD tree on the left
/// for selection, a 3D item preview on the right, on a native WPF rendering surface.
/// </summary>
public partial class WadPreviewWindow : Window
{
    private readonly WadTreeView _wadTree;
    private readonly EditorItemPreview _panelItem;

    /// <summary>Initializes a new instance of the <see cref="WadPreviewWindow"/> class.</summary>
    /// <param name="viewModel">The view model, which holds the wad.</param>
    internal WadPreviewWindow(WadPreviewWindowViewModel viewModel)
    {
        InitializeComponent();

        _panelItem = new EditorItemPreview(viewModel.Messages, viewModel.Settings, allowDragging: false)
        {
            AnimatePreview = viewModel.Settings.Get(ItemPreviewSettings.Animate)
        };
        _panelItem.InitializePreview();

        _wadTree = wadTree;
        _wadTree.SelectedWadObjectIdsChanged += OnTreeSelectionChanged;

        panelItemHost.Child = _panelItem;

        DataContextChanged += OnDataContextChanged;
        DataContext = viewModel;

        // Close when focus leaves the window AND the cursor is outside its bounds -
        // keeps the "hover preview" feel.
        Deactivated += OnDeactivated;
        Closed += (_, _) => _panelItem.Dispose();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is WadPreviewWindowViewModel vm)
        {
            _wadTree.Wad = vm.Wad;
            _wadTree.SelectFirst();
        }
    }

    private void OnTreeSelectionChanged(object? sender, EventArgs e)
    {
        if (DataContext is not WadPreviewWindowViewModel vm)
            return;

        vm.SelectObject(_wadTree.SelectedWadObjectIds.FirstOrDefault());

        _panelItem.CurrentObject = vm.ObjectToRender;
        _panelItem.ResetCamera();
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        var cursor = PointerState.ScreenPosition;
        var position = PointFromScreen(new Point(cursor.X, cursor.Y));

        // Closed after the activation change has finished: closing during it hands the focus to another application.
        if (!new Rect(RenderSize).Contains(position))
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Close));
    }

    /// <summary>Convenience helper that sets the WPF owner from an HWND.</summary>
    public void SetOwnerFromHwnd(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
            return;

        new WindowInteropHelper(this).Owner = hwnd;
    }
}
