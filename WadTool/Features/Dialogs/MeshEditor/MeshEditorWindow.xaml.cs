#nullable enable

using CommunityToolkit.Mvvm.Input;
using PopUpInfo = TombLib.WPF.PopUpInfo;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Input;
using WadTool.Controls;
using WadTool.Notifications;

namespace WadTool.Features.Dialogs.MeshEditor;

/// <summary>Native WPF MeshEditor view with a Direct3D viewport and MVVM editing tools.</summary>
public partial class MeshEditorWindow : DialogView
{
    private readonly PanelRenderingMesh _panelMesh;
    private readonly PanelTextureMap _panelTextureMap;
    private readonly PopUpInfo _popup = new();
    private MeshEditorWindowViewModel? _vm;

    public MeshEditorWindow()
    {
        InitializeComponent();

        TypedNumber.CommitWithoutKeyboard(this);

        _panelMesh = new PanelRenderingMesh();
        _panelTextureMap = textureMap;
        meshHost.Child = _panelMesh;
        _panelTextureMap.SelectedTextureChanged += OnTextureSelectionChanged;

        meshTree.SelectedItemChanged += OnTreeSelectedItemChanged;
        RowDoubleClick.SetCommand(meshTree, new RelayCommand(RenameSelectedMesh));

        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) =>
        {
            if (_vm is not null)
                TombLib.WPF.WindowConfiguration.ConfigureWindow(this, _vm.Configuration, key: "FormMeshEditor");

            // The texture was first fitted while the map still had no size; fit it again once laid out.
            Dispatcher.BeginInvoke(() => _panelTextureMap.ResetVisibleTexture(_vm?.TextureList.SelectedTexture, true), System.Windows.Threading.DispatcherPriority.Loaded);
        };
        PreviewKeyDown += OnPreviewKeyDown;
        _panelMesh.ElementChanged += OnElementChanged;
        Closed += OnClosed;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_vm is not null)
        {
            _vm.Notifications.Posted -= OnNotificationPosted;
            _vm.Tree.EnsureSelectionVisible -= OnEnsureSelectionVisible;
        }

        _vm = e.NewValue as MeshEditorWindowViewModel;
        if (_vm is null)
            return;

        _vm.Notifications.Posted += OnNotificationPosted;
        _vm.Tree.EnsureSelectionVisible += OnEnsureSelectionVisible;
        _vm.AttachPanels(_panelMesh, _panelTextureMap);

        // Columns of hidden panels collapse so the 3D view takes the room.
        if (!_vm.TreeMode)
        {
            colTree.MinWidth = 0.0;
            colTree.Width = new GridLength(0.0);
            colTreeSplit.Width = new GridLength(0.0);
        }

        if (!_vm.ShowEditingTools)
        {
            colEdit.MinWidth = 0.0;
            colEdit.Width = new GridLength(0.0);
            colEditSplit.Width = new GridLength(0.0);
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _panelMesh.Dispose();
        _popup.Dispose();

        _panelTextureMap.SelectedTextureChanged -= OnTextureSelectionChanged;
        meshTree.SelectedItemChanged -= OnTreeSelectedItemChanged;

        if (_vm is not null)
        {
            _vm.Notifications.Posted -= OnNotificationPosted;
            _vm.Tree.EnsureSelectionVisible -= OnEnsureSelectionVisible;
            _vm.Detach();
        }
    }

    private void OnTreeSelectedItemChanged(object? sender, RoutedPropertyChangedEventArgs<object> e)
        => _vm?.SelectTreeNode(e.NewValue as MeshEditorTreeNode);

    private void RenameSelectedMesh()
    {
        if (meshTree.SelectedItem is MeshEditorTreeNode { IsMesh: true } && _vm?.RenameCommand.CanExecute(null) == true)
            _vm.RenameCommand.Execute(null);
    }

    private void OnTextureSelectionChanged(object? sender, EventArgs e) => _vm?.NotifyTextureSelectionChanged();

    private void OnNotificationPosted(Notification notification) => PopUpInfo.Show(_popup, null, _panelMesh, notification.Text, notification.Type);

    // The number that replaces the picked vertex can be typed at once. The 3D view takes the focus with the click itself, so the box gets it after that.
    private void OnElementChanged(object? sender, int elementIndex)
    {
        if (elementIndex == -1 || _panelMesh.EditingMode != MeshEditingMode.VertexRemap)
            return;

        Dispatcher.BeginInvoke(() =>
        {
            vertexNumberBox.TextBox?.Focus();
            vertexNumberBox.TextBox?.SelectAll();
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void OnEnsureSelectionVisible()
    {
        // Best-effort: bring the selected tree item into view once the container exists.
        Dispatcher.BeginInvoke(new Action(() =>
        {
            meshTree.UpdateLayout();

            if (meshTree.SelectedItem is not null)
                FindContainer(meshTree, meshTree.SelectedItem)?.BringIntoView();
        }), System.Windows.Threading.DispatcherPriority.Background);
    }

    // Each open node makes the containers of its own children, so the way goes down through the open ones.
    private static TreeViewItem? FindContainer(ItemsControl parent, object node)
    {
        foreach (object child in parent.Items)
        {
            if (parent.ItemContainerGenerator.ContainerFromItem(child) is not TreeViewItem container)
                continue;

            if (ReferenceEquals(child, node))
                return container;

            if (container.IsExpanded && FindContainer(container, node) is { } found)
                return found;
        }

        return null;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Handled || _vm is null || !_vm.ShowEditingTools)
            return;

        bool control = e.KeyboardDevice.Modifiers.HasFlag(ModifierKeys.Control);
        bool shift = e.KeyboardDevice.Modifiers.HasFlag(ModifierKeys.Shift);

        // The box of the vertex number has the focus after a pick, so the keys that belong to the mesh still reach it from there.
        bool isMeshKey = vertexNumberBox.IsKeyboardFocusWithin && (e.Key == Key.Escape || (control && e.Key is Key.Z or Key.Y));

        if (!isMeshKey && (KeyboardInput.IsEditingText(e.OriginalSource as DependencyObject) || KeyboardInput.IsEditingText(Keyboard.FocusedElement as DependencyObject) ||
            KeyboardInput.IsListKey(e.OriginalSource as DependencyObject, e.Key, e.KeyboardDevice.Modifiers)))
            return;

        if (e.Key == Key.Escape)
        {
            _vm.ClearSelection();
            e.Handled = true;
            return;
        }

        var command = e.Key switch
        {
            Key.Z when control && _vm.UndoEnabled => _vm.UndoCommand,
            Key.Y when control && _vm.RedoEnabled => _vm.RedoCommand,
            Key.F when control && _vm.IsFaceMode => _vm.FindTextureCommand,
            Key.OemMinus or Key.OemPlus or Key.OemTilde or Key.OemBackslash or Key.OemPipe when _panelTextureMap.VisibleTexture is { IsAvailable: true } =>
                shift ? _vm.TextureList.MirrorTextureCommand : _vm.TextureList.RotateTextureCommand,
            _ => null
        };
        if (command?.CanExecute(null) != true)
            return;

        command.Execute(null);
        e.Handled = true;
    }

    /// <summary>Opens the button's drop-down menu below it (WinForms toolbar drop-down buttons).</summary>
    private void OpenButtonMenu(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button { ContextMenu: { } menu } button)
            return;

        menu.DataContext = button.DataContext;
        menu.PlacementTarget = button;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }
}
