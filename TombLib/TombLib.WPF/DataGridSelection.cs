#nullable enable

using System.Collections;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace TombLib.WPF;

/// <summary>Attached behaviors for the selection of a <see cref="DataGrid"/>: it is mirrored into a bindable list, and its row can be kept in view.</summary>
public static class DataGridSelection
{
    public static readonly DependencyProperty SelectedItemsListProperty = DependencyProperty.RegisterAttached(
        "SelectedItemsList", typeof(IList), typeof(DataGridSelection),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty IsKeptInViewProperty = DependencyProperty.RegisterAttached(
        "IsKeptInView", typeof(bool), typeof(DataGridSelection), new PropertyMetadata(false, OnIsKeptInViewChanged));

    /// <summary>Gets whether the grid scrolls to its selected row when it is shown and when another row is selected.</summary>
    public static bool GetIsKeptInView(DependencyObject element) => (bool)element.GetValue(IsKeptInViewProperty);

    public static void SetIsKeptInView(DependencyObject element, bool value) => element.SetValue(IsKeptInViewProperty, value);

    private static void OnIsKeptInViewChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not DataGrid grid)
            return;

        grid.Loaded -= OnKeptGridLoaded;
        grid.SelectionChanged -= OnKeptGridSelectionChanged;

        if (e.NewValue is true)
        {
            grid.Loaded += OnKeptGridLoaded;
            grid.SelectionChanged += OnKeptGridSelectionChanged;
        }
    }

    private static void OnKeptGridLoaded(object sender, RoutedEventArgs e) => ShowSelection(sender);

    // While several rows are selected, the selected one is the first of them, and the list must not jump there from the row that the user just added.
    private static void OnKeptGridSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is DataGrid { SelectedItems.Count: 1 })
            ShowSelection(sender);
    }

    private static void ShowSelection(object sender)
    {
        if (sender is DataGrid { IsLoaded: true, SelectedItem: { } selected } grid)
            grid.ScrollIntoView(selected);
    }

    public static IList? GetSelectedItemsList(DependencyObject element) => (IList?)element.GetValue(SelectedItemsListProperty);

    public static void SetSelectedItemsList(DependencyObject element, IList? value) => element.SetValue(SelectedItemsListProperty, value);

    // A binding to the source only does not change the property when it is attached, so the property cannot start listening by itself: every grid is asked whether it has the binding.
    static DataGridSelection()
        => EventManager.RegisterClassHandler(typeof(DataGrid), Selector.SelectionChangedEvent, new SelectionChangedEventHandler(OnGridSelectionChanged));

    private static void OnGridSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is DataGrid grid && BindingOperations.GetBindingExpressionBase(grid, SelectedItemsListProperty) is not null)
            SetSelectedItemsList(grid, grid.SelectedItems.Cast<object>().ToList());
    }
}
