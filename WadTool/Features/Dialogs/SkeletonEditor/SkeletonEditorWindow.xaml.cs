#nullable enable

using PopUpInfo = TombLib.WPF.PopUpInfo;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DarkUI.WPF.Extensions;
using TombLib.Input;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Input;
using WadTool.Controls;
using WadTool.Editors;
using WadTool.Notifications;

namespace WadTool.Features.Dialogs.SkeletonEditor;

/// <summary>Native WPF SkeletonEditor view with a Direct3D viewport and MVVM editing tools.</summary>
public partial class SkeletonEditorWindow : DialogView
{
    private readonly PanelRenderingSkeleton _panel;
    private readonly PopUpInfo _popup = new();
    private SkeletonEditorWindowViewModel? _vm;
    private System.Drawing.Point _startPoint;

    public SkeletonEditorWindow()
    {
        InitializeComponent();

        _panel = new PanelRenderingSkeleton();
        _panel.MouseDown += OnPanelMouseDown;
        _panel.MouseUp += OnPanelMouseUp;
        _panel.MouseDoubleClick += OnPanelMouseDoubleClick;
        renderingHost.Child = _panel;

        TypedNumber.CommitWithoutKeyboard(this);
        EditorHistory.Attach(this, () => _vm?.History);

        treeSkeleton.SelectedItemChanged += OnTreeSelectedItemChanged;
        DataContextChanged += OnDataContextChanged;
        Closed += OnClosed;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_vm is not null)
            _vm.Notifications.Posted -= OnNotificationPosted;

        _vm = e.NewValue as SkeletonEditorWindowViewModel;
        if (_vm is null)
            return;

        _vm.Notifications.Posted += OnNotificationPosted;
        _vm.AttachPanel(_panel);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _panel.Dispose();
        _popup.Dispose();

        _panel.MouseDown -= OnPanelMouseDown;
        _panel.MouseUp -= OnPanelMouseUp;
        _panel.MouseDoubleClick -= OnPanelMouseDoubleClick;

        if (_vm is not null)
        {
            _vm.Notifications.Posted -= OnNotificationPosted;
            _vm.Detach();
        }
    }

    private void OnTreeSelectedItemChanged(object? sender, RoutedPropertyChangedEventArgs<object> e)
        => _vm?.SelectTreeNode(e.NewValue as BoneTreeNode);

    // The bone under the pointer is the one that the menu acts on. The focus goes first, so a number that is still being typed reaches the bone that it was typed for.
    private void OnTreeRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if ((e.OriginalSource as DependencyObject)?.FindAncestorOrSelf<TreeViewItem>() is not { } item)
            return;

        item.Focus();
        item.IsSelected = true;
    }

    /// <summary>
    /// Moves the bone with Ctrl and an arrow key wherever the keyboard focus is. The tree and the number boxes use the arrow keys themselves, so a key binding never gets them.
    /// </summary>
    /// <param name="e">The key.</param>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);

        if (e.Handled || _vm is null || e.KeyboardDevice.Modifiers != ModifierKeys.Control || e.Key is not (Key.Up or Key.Down))
            return;

        bool fromTree = treeSkeleton.IsKeyboardFocusWithin;

        TypedNumber.Commit();
        (e.Key == Key.Up ? _vm.MoveBoneUpCommand : _vm.MoveBoneDownCommand).Execute(null);
        e.Handled = true;

        // The rows are new after a move, so the focus goes to the row that is selected now.
        if (fromTree)
        {
            treeSkeleton.UpdateLayout();
            treeSkeleton.Focus();
        }
    }

    private void OnPanelMouseDown(object? sender, PointerEventArgs e) => _startPoint = e.Location;

    private void OnPanelMouseUp(object? sender, PointerEventArgs e)
    {
        // Sync the tree to the picked bone and, on a right-click that wasn't a drag, open the bone context menu.
        _vm?.SyncTreeSelectionFromPanel();

        if (e.Button == PointerButtons.Right &&
            Math.Abs(e.X - _startPoint.X) < 2 && Math.Abs(e.Y - _startPoint.Y) < 2 &&
            treeSkeleton.ContextMenu is not null)
        {
            treeSkeleton.ContextMenu.PlacementTarget = treeSkeleton;
            treeSkeleton.ContextMenu.IsOpen = true;
        }

        _startPoint = System.Drawing.Point.Empty;
    }

    private void OnPanelMouseDoubleClick(object? sender, PointerEventArgs e)
    {
        if (e.Button == PointerButtons.Left && _vm?.EditMeshCommand.CanExecute(null) == true)
            _vm.EditMeshCommand.Execute(null);
    }

    private void OnNotificationPosted(Notification notification)
        => PopUpInfo.Show(_popup, null, _panel, notification.Text, notification.Type);
}
