using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace TombIDE.ScriptingStudio.Features.Results;

/// <summary>
/// The list of grouped results. The model owns the rows, the expansion and the keys; the view brings a row into sight when the model asks, and forwards a click on a file
/// header (opens or closes the group) and a double-click on a match (goes there).
/// </summary>
internal sealed partial class ResultListView : UserControl
{
	/// <summary>
	/// Identifies the <see cref="Model"/> property.
	/// </summary>
	public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(
		nameof(Model),
		typeof(ResultListModel),
		typeof(ResultListView),
		new PropertyMetadata(null, static (d, e) => ((ResultListView)d).HandleModelChanged((ResultListModel?)e.OldValue, (ResultListModel?)e.NewValue)));

	/// <summary>
	/// Initializes a new instance of the <see cref="ResultListView"/> class.
	/// </summary>
	public ResultListView()
		=> InitializeComponent();

	/// <summary>
	/// Gets or sets the model of the list.
	/// </summary>
	public ResultListModel? Model
	{
		get => (ResultListModel?)GetValue(ModelProperty);
		set => SetValue(ModelProperty, value);
	}

	/// <summary>
	/// Gets the list control.
	/// </summary>
	public ListBox ListControl => List;

	private void HandleModelChanged(ResultListModel? oldModel, ResultListModel? newModel)
	{
		if (oldModel is not null)
			oldModel.ScrollRequested -= HandleScrollRequested;

		if (newModel is not null)
			newModel.ScrollRequested += HandleScrollRequested;
	}

	private void HandleScrollRequested(object? sender, ResultRow row)
		=> Dispatcher.BeginInvoke(() =>
		{
			List.ScrollIntoView(row);

			// A row that was selected by the keys of the list keeps the keyboard focus on its container, so the next key goes to the list.
			if (List.IsKeyboardFocusWithin && List.ItemContainerGenerator.ContainerFromItem(row) is ListBoxItem container)
				_ = container.Focus();
		}, System.Windows.Threading.DispatcherPriority.Background);

	// A click on a file header opens or closes its group; the selection already follows the press.
	private void HandleClick(object sender, MouseButtonEventArgs e)
	{
		if (Model is null || e.ChangedButton != MouseButton.Left || e.ClickCount > 1 || Keyboard.Modifiers != ModifierKeys.None)
			return;

		if (e.OriginalSource is DependencyObject source && !IsInsideScrollBar(source) && FindItem(source)?.DataContext is ResultGroupRow group)
			Model.Toggle(group);
	}

	private void HandleDoubleClick(object sender, MouseButtonEventArgs e)
	{
		if (Model is not null && e.OriginalSource is DependencyObject source && FindItem(source)?.DataContext is ResultMatchRow)
			Model.ActivateCommand.Execute(null);
	}

	private static ListBoxItem? FindItem(DependencyObject start)
	{
		for (DependencyObject? node = start; node is not null; node = node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node))
		{
			if (node is ListBoxItem item)
				return item;
		}

		return null;
	}

	private static bool IsInsideScrollBar(DependencyObject start)
	{
		for (DependencyObject? node = start; node is not null; node = node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : null)
		{
			if (node is System.Windows.Controls.Primitives.ScrollBar)
				return true;
		}

		return false;
	}
}
