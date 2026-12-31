#nullable enable

using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TombEditor.Features.DockableViews.TriggerList;

public partial class TriggerListView : UserControl
{
    private TriggerListViewModel? _viewModel;

    public TriggerListView()
    {
        InitializeComponent();

        // The rows handle their presses.
        TriggersList.AddHandler(MouseLeftButtonDownEvent, new MouseButtonEventHandler(TriggersList_MouseLeftButtonDown), handledEventsToo: true);
    }

    /// <summary>Shows the triggers of the selected sectors from now on.</summary>
    /// <param name="viewModel">The view model, which the panel ends.</param>
    internal void Attach(TriggerListViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        viewModel.ShowTitle();
    }

    /// <summary>Gets the panel title (the panel is called Classic Triggers for TombEngine levels).</summary>
    public string Title => _viewModel?.Title ?? TriggerListViewModel.DefaultTitle;

    /// <summary>Raised when the panel title changes.</summary>
    public event EventHandler? TitleChanged;

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TriggerListViewModel.Title))
            TitleChanged?.Invoke(this, EventArgs.Empty);
        else if (e.PropertyName == nameof(TriggerListViewModel.SelectedItem) && _viewModel?.SelectedItem is { } selected)
            TriggersList.ScrollIntoView(selected);
    }

    private void TriggersList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_viewModel is null)
            return;

        _viewModel.SelectedItems = [.. TriggersList.SelectedItems.OfType<TriggerEntry>()];
        _viewModel.NotifySelectionChanged();
    }

    // The list tells nothing when the user presses the row that is selected already, but its trigger is then what was selected last.
    private void TriggersList_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1 && Keyboard.Modifiers == ModifierKeys.None && e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(TriggersList, source) is ListBoxItem)
            _viewModel?.SelectTrigger();
    }

    private void TriggersList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Delete or Key.Back) || _viewModel is null || !_viewModel.DeleteTriggersCommand.CanExecute(null))
            return;

        _viewModel.DeleteTriggersCommand.Execute(null);
        e.Handled = true;
    }

    public void Cleanup() => _viewModel?.Cleanup();
}
