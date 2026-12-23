#nullable enable

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using DarkUI.WPF.Extensions;
using TombEditor.Settings;
using TombLib.Utils;
using TombLib.Workbench.Settings;
using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.EventSetEditor
{
    public partial class EventSetEditorWindow : DialogView
    {
        private EventSetEditorWindowViewModel? Vm => DataContext as EventSetEditorWindowViewModel;

        // Drag-drop state for the event-set tree.
        private Point _dragStart;
        private SetTreeNode? _dragCandidate;
        private SetDropLineAdorner? _dropLine;

        public EventSetEditorWindow()
        {
            InitializeComponent();
            PreviewKeyDown += Window_PreviewKeyDown;
            Loaded += OnLoaded;
            Closed += OnClosed;
        }

        private readonly PopUpInfo _popup = new();

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            ISettings settings = Editor.Instance.Settings;
            SettingsWindowPlacementStore.Remember(this, settings, "EventSetEditor");

            // The list width is restored from the saved splitter distance, after the window size.
            listColumn.Width = new GridLength(Math.Max(settings.Get(UiStateSettings.EventSetEditorSplitterDistance), listColumn.MinWidth));

            if (Vm is { } vm)
            {
                vm.WarningRequested += ShowWarning;
                vm.InfoRequested += ShowInfo;
            }
        }

        private void OnClosed(object? sender, EventArgs e)
        {
            if (Vm is { } vm)
            {
                vm.WarningRequested -= ShowWarning;
                vm.InfoRequested -= ShowInfo;
            }

            // The view model releases the block on undo, so a failing dispose must not come first.
            try
            {
                Vm?.OnWindowClosed();
            }
            finally
            {
                _popup.Dispose();
            }
        }

        private void ShowWarning(string message)
            => _popup.Show(editorPanel, PopupAlignment.BottomRight, message, string.Empty, PopupType.Warning);

        private void ShowInfo(string message)
            => _popup.Show(editorPanel, PopupAlignment.BottomRight, message, string.Empty, PopupType.Info);

        // The list takes only what the editor beside it does not need, whatever width was kept from a larger window. The width that the user chose
        // stays as it is, so the list has it again once the window is large enough.
        private void ContentPanel_SizeChanged(object sender, SizeChangedEventArgs e)
            => listColumn.MaxWidth = Math.Max(contentPanel.ActualWidth - splitterColumn.Width.Value - editorColumn.MinWidth, listColumn.MinWidth);

        private void Splitter_DragCompleted(object sender, DragCompletedEventArgs e)
            => _ = Editor.Instance.Settings.SetAsync(UiStateSettings.EventSetEditorSplitterDistance, (int)Math.Round(listColumn.ActualWidth));

        private void SetsTree_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is not (Key.Delete or Key.Back) || Vm is not { } vm)
                return;

            if (vm.DeleteSetCommand.CanExecute(null))
                vm.DeleteSetCommand.Execute(null);

            e.Handled = true;
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (Vm is not { IsNodeEditorShown: true })
                return;

            // The search box keeps its keys (typing), and Delete / Back in the sets tree belong to the selected set.
            if (e.OriginalSource is System.Windows.Media.Visual source
                && (searchBox.IsAncestorOf(source) || (e.Key is Key.Delete or Key.Back && setsTree.IsAncestorOf(source))))
                return;

            if (nodeEditorView.TryHandleWindowKey(e))
                e.Handled = true;
        }

        // The focus goes to the name box (text selected) right after a set is created.
        private void NewSetButton_Click(object sender, RoutedEventArgs e)
            => Dispatcher.BeginInvoke(new Action(() =>
            {
                nameBox.Focus();
                nameBox.SelectAll();
            }), System.Windows.Threading.DispatcherPriority.Background);

        private void SearchButton_Click(object sender, RoutedEventArgs e)
        {
            searchPopup.IsOpen = true;
            searchBox.Focus();
            searchBox.SelectAll();
        }

        private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Enter:
                    Vm?.FindSet(searchBox.Text, true);
                    e.Handled = true;
                    break;

                case Key.Escape:
                    searchPopup.IsOpen = false;
                    e.Handled = true;
                    break;
            }
        }

        private void SetsTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (Vm is { } vm)
                vm.SelectedNode = e.NewValue as SetTreeNode;
        }

        private async void SetsTree_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            // Double-click renames folders. The expansion toggle
            // the double-click also caused is undone so the rename does not visually jump.
            if (NodeFromPoint(e.OriginalSource) is { IsFolder: true } node && Vm is { } vm)
            {
                node.IsExpanded = !node.IsExpanded;
                await vm.RenameFolderAsync(node);
            }
        }

        private void SetsTree_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _dragStart = e.GetPosition(setsTree);
            _dragCandidate = NodeFromPoint(e.OriginalSource);
        }

        private void SetsTree_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || _dragCandidate is null)
                return;

            var delta = e.GetPosition(setsTree) - _dragStart;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
                return;

            var node = _dragCandidate;
            _dragCandidate = null;
            DragDrop.DoDragDrop(setsTree, new DataObject(typeof(SetTreeNode), node), DragDropEffects.Move);
            ShowDropLine(null);
        }

        private void SetsTree_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;

            if (e.Data.GetData(typeof(SetTreeNode)) is not SetTreeNode dragged || Vm is not { } vm)
                return;

            var (target, place, lineY) = GetDropTarget(e);
            bool canMove = vm.CanMoveNode(dragged, target, place);

            ShowDropLine(canMove ? lineY : null);

            if (canMove)
                e.Effects = DragDropEffects.Move;
        }

        private void SetsTree_DragLeave(object sender, DragEventArgs e) => ShowDropLine(null);

        private void SetsTree_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetData(typeof(SetTreeNode)) is not SetTreeNode dragged || Vm is not { } vm)
                return;

            var (target, place, _) = GetDropTarget(e);

            ShowDropLine(null);
            vm.MoveNode(dragged, target, place);
            e.Handled = true;
        }

        // The edge quarters of a folder row are the places beside it, the rest is the folder itself. A set row has only its two halves.
        private (SetTreeNode? Target, SetDropPlace Place, double? LineY) GetDropTarget(DragEventArgs e)
        {
            var container = (e.OriginalSource as DependencyObject).FindVisualAncestorOrSelf<TreeViewItem>();

            if (container?.DataContext is not SetTreeNode node || container.Template.FindName("Chrome", container) is not FrameworkElement row)
                return (null, SetDropPlace.Into, null);

            double y = e.GetPosition(row).Y;
            double edge = row.ActualHeight / (node.IsFolder ? 4.0 : 2.0);
            double top = row.TranslatePoint(default, setsTree).Y;

            if (y < edge)
                return (node, SetDropPlace.Before, top);

            // Below the title of an open folder are its own rows, so the place after the folder is not there.
            if (y < row.ActualHeight - edge || (node.IsExpanded && node.Children.Count > 0))
                return (node, SetDropPlace.Into, null);

            return (node, SetDropPlace.After, top + row.ActualHeight);
        }

        private void ShowDropLine(double? lineY)
        {
            if (_dropLine is null)
            {
                if (lineY is null || AdornerLayer.GetAdornerLayer(setsTree) is not { } layer)
                    return;

                _dropLine = new SetDropLineAdorner(setsTree);
                layer.Add(_dropLine);
            }

            _dropLine.LineY = lineY;
        }

        private static SetTreeNode? NodeFromPoint(object originalSource)
            => (originalSource as DependencyObject).FindVisualAncestorOrSelf<TreeViewItem>()?.DataContext as SetTreeNode;
    }
}
