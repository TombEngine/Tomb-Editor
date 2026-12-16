using DarkUI.WPF.Extensions;
using System.Collections.Specialized;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using TombIDE.Presentation.StartPage;

namespace TombIDE.Views;

/// <summary>
/// The start page. The view model does the work; the code behind has only what the view itself must handle: a double click on a row, files dropped on the page, and the
/// keyboard focus of the first-run page, where the first tile has it.
/// </summary>
public partial class StartPageView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public StartPageView()
	{
		InitializeComponent();

		Loaded += (_, _) => FocusFirstRunTile();
		DataContextChanged += OnDataContextChanged;
	}

	private bool _restoringFocus;

	private StartPageViewModel? Model => DataContext as StartPageViewModel;

	// The rows are built again when the list changed (a project was opened, converted or removed): the row that was selected is selected again, and when the keyboard focus was in the list it
	// goes back to that row, so that the arrow keys go on from where they were.
	private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
	{
		if (e.OldValue is StartPageViewModel old)
			((INotifyCollectionChanged)old.Items).CollectionChanged -= OnItemsChanged;

		if (e.NewValue is StartPageViewModel model)
			((INotifyCollectionChanged)model.Items).CollectionChanged += OnItemsChanged;
	}

	private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		if (_restoringFocus || !ProjectList.IsKeyboardFocusWithin)
			return;

		_restoringFocus = true;

		_ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
		{
			_restoringFocus = false;

			if (ProjectList.SelectedItem is { } selected && ProjectList.ItemContainerGenerator.ContainerFromItem(selected) is ListBoxItem container)
				_ = container.Focus();
		});
	}

	private void OnListDoubleClick(object sender, MouseButtonEventArgs e)
	{
		// Only a double click on a row opens it: the scroll bar, the empty part of the list and the buttons of a row do nothing.
		if (e.OriginalSource is not DependencyObject source || source.FindAncestorOrSelf<ButtonBase>() is not null)
			return;

		// The row under the pointer opens, not the one that was selected before: a click on a button of another row does not select its row.
		if (source.FindAncestorOrSelf<ListBoxItem>() is not { DataContext: StartPageProjectRow row } || Model is not { } model)
			return;

		model.SelectedProject = row;

		if (model.OpenSelectedCommand.CanExecute(null))
			model.OpenSelectedCommand.Execute(null);
	}

	private void OnDragOver(object sender, DragEventArgs e)
	{
		e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
		e.Handled = true;
	}

	private void OnDrop(object sender, DragEventArgs e)
	{
		if (Model is { } model && e.Data.GetData(DataFormats.FileDrop) is string[] files)
			_ = model.HandleDropAsync(files);

		e.Handled = true;
	}

	// The first-run page shows the tiles in the middle of the page: the first one has the keyboard focus, so that Enter creates the first project.
	private void FocusFirstRunTile()
	{
		if (Model is not { IsFirstRun: true })
			return;

		_ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
		{
			if (FirstRunTiles.FindVisualDescendants<Button>().FirstOrDefault() is { } tile)
				_ = Keyboard.Focus(tile);
		});
	}
}
