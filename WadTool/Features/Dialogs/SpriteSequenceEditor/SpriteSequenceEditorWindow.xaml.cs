#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DarkUI.WPF.Extensions;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Input;
using WadTool.Editors;

namespace WadTool.Features.Dialogs.SpriteSequenceEditor;

public partial class SpriteSequenceEditorWindow : DialogView
{
    private const string DragFormat = nameof(SpriteRowViewModel);

    private Point _dragStart;
    private SpriteRowViewModel[]? _dragRows;

    public SpriteSequenceEditorWindow()
    {
        InitializeComponent();
        TypedNumber.CommitWithoutKeyboard(this);
        EditorHistory.Attach(this, () => (DataContext as SpriteSequenceEditorWindowViewModel)?.History);
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    // Keep the active row visible (e.g. when sprites are added at the
    // end of the list) by scrolling the selection into view on each selection change.
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // The sprite list starts with the keyboard focus, so its selected row shows in the active color (WinForms).
        Dispatcher.InvokeAsync(() => spritesGrid.Focus(), System.Windows.Threading.DispatcherPriority.ApplicationIdle);

        ScrollToSelection();
        if (DataContext is INotifyPropertyChanged vm)
        {
            // Unsubscribe first so a repeated Loaded never double-subscribes.
            vm.PropertyChanged -= OnVmPropertyChanged;
            vm.PropertyChanged += OnVmPropertyChanged;
        }

        if (DataContext is SpriteSequenceEditorWindowViewModel editor)
        {
            editor.SelectionRestored -= SelectRows;
            editor.SelectionRestored += SelectRows;
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (DataContext is INotifyPropertyChanged vm)
            vm.PropertyChanged -= OnVmPropertyChanged;

        if (DataContext is SpriteSequenceEditorWindowViewModel editor)
            editor.SelectionRestored -= SelectRows;
    }

    private void OnSpritesSelectionChanged(object sender, SelectionChangedEventArgs e)
        => (DataContext as SpriteSequenceEditorWindowViewModel)?.NoteSelection([.. spritesGrid.SelectedItems.OfType<SpriteRowViewModel>()]);

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SpriteSequenceEditorWindowViewModel.SelectedSprite))
            ScrollToSelection();
    }

    private void ScrollToSelection()
    {
        if (spritesGrid.SelectedItem is not null)
            spritesGrid.ScrollIntoView(spritesGrid.SelectedItem);
    }

    // A press on one of several selected rows drags all of them. The grid leaves only that row selected, so the rows are remembered here. A press with a modifier changes the selection and drags nothing.
    private void OnSpritesMouseDown(object sender, MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(null);
        _dragRows = Keyboard.Modifiers is not ModifierKeys.None || (e.OriginalSource as DependencyObject)?.FindAncestorOrSelf<DataGridRow>()?.Item is not SpriteRowViewModel row
            ? null
            : spritesGrid.SelectedItems.Contains(row) ? [.. spritesGrid.SelectedItems.OfType<SpriteRowViewModel>()] : [row];
    }

    private void OnSpritesMouseUp(object sender, MouseButtonEventArgs e)
        => _dragRows = null;

    private void OnSpritesMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragRows is not { } rows)
            return;

        Point position = e.GetPosition(null);

        if (Math.Abs(position.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(position.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        _dragRows = null;
        SelectRows(rows);

        try
        {
            DragDrop.DoDragDrop(spritesGrid, new DataObject(DragFormat, rows), DragDropEffects.Move);
        }
        finally
        {
            insertionMarker.Visibility = Visibility.Collapsed;
        }
    }

    private void OnSpritesDragOver(object sender, DragEventArgs e)
    {
        e.Handled = true;
        e.Effects = e.Data.GetDataPresent(DragFormat) ? DragDropEffects.Move : DragDropEffects.None;

        if (e.Effects == DragDropEffects.None)
            return;

        FindInsertion(e.GetPosition(spritesHost), out double markerY);
        insertionMarker.Margin = new Thickness(0.0, Math.Max(0.0, markerY - 1.0), 0.0, 0.0);
        insertionMarker.Visibility = Visibility.Visible;
    }

    private void OnSpritesDragLeave(object sender, DragEventArgs e)
        => insertionMarker.Visibility = Visibility.Collapsed;

    private void OnSpritesDrop(object sender, DragEventArgs e)
    {
        insertionMarker.Visibility = Visibility.Collapsed;
        e.Handled = true;

        if (e.Data.GetData(DragFormat) is not SpriteRowViewModel[] rows || DataContext is not SpriteSequenceEditorWindowViewModel vm)
            return;

        vm.MoveTo(rows, FindInsertion(e.GetPosition(spritesHost), out _));
        SelectRows(rows);
    }

    private void SelectRows(IReadOnlyList<SpriteRowViewModel> rows)
    {
        if (rows.Count == 0 || (spritesGrid.SelectedItems.Count == rows.Count && rows.All(spritesGrid.SelectedItems.Contains)))
            return;

        spritesGrid.SelectedItem = rows[0];

        foreach (SpriteRowViewModel row in rows.Skip(1))
            spritesGrid.SelectedItems.Add(row);
    }

    // The place that rows dropped at this point take: above the row whose middle is below the pointer, or below the last row that the grid shows, which need not be the last of the list. The
    // marker is drawn at the edge of that place.
    private int FindInsertion(Point pointer, out double markerY)
    {
        markerY = 0.0;
        int place = spritesGrid.Items.Count;

        for (int i = 0; i < spritesGrid.Items.Count; i++)
        {
            if (spritesGrid.ItemContainerGenerator.ContainerFromIndex(i) is not DataGridRow container)
                continue;

            double top = container.TranslatePoint(new Point(0.0, 0.0), spritesHost).Y;

            if (pointer.Y < top + (container.ActualHeight / 2.0))
            {
                markerY = top;

                return i;
            }

            markerY = top + container.ActualHeight;
            place = i + 1;
        }

        return place;
    }
}
