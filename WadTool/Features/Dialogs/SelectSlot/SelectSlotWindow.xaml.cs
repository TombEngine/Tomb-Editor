#nullable enable

using DarkUI.WPF.Extensions;
using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using TombLib.WPF.Dialogs;

namespace WadTool.Features.Dialogs.SelectSlot;

public partial class SelectSlotWindow : DialogView
{
    public SelectSlotWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    // Scroll the current selection into view on first show and on each selection change
    // (e.g. when the user types an ID into the numeric field).
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ScrollToSelection();
        if (DataContext is INotifyPropertyChanged vm)
        {
            // Unsubscribe first so a repeated Loaded never double-subscribes.
            vm.PropertyChanged -= OnVmPropertyChanged;
            vm.PropertyChanged += OnVmPropertyChanged;
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (DataContext is INotifyPropertyChanged vm)
            vm.PropertyChanged -= OnVmPropertyChanged;
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SelectSlotWindowViewModel.SelectedSlot))
            ScrollToSelection();
    }

    private void ScrollToSelection()
    {
        if (slotsList.SelectedItem is not null)
            slotsList.ScrollIntoView(slotsList.SelectedItem);
    }

    // A double-click on a slot confirms; one on the scroll bar does not.
    private void OnSlotsListMouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if ((e.OriginalSource as DependencyObject).FindAncestorOrSelf<ListBoxItem>() is not null && DataContext is SelectSlotWindowViewModel vm)
            vm.ConfirmCommand.Execute(null);
    }
}
