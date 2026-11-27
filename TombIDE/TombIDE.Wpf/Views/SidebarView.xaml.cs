using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Sidebar;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The view of the sidebar. The only code of its own is the drag of a shortcut ([SHELL-SHORTCUTS]): the shortcut follows the pointer and the list is reordered as it moves over the others, in
/// real time; the view model keeps the order.
/// </summary>
public partial class SidebarView : UserControl
{
	// The pointer has to travel this far (in device independent pixels) before a press becomes a drag, so that a click still starts the program.
	private const double DragThreshold = 5;

	private SidebarShortcutViewModel? _dragged;
	private Point _start;
	private bool _isDragging;

	/// <summary>
	/// Creates the view.
	/// </summary>
	public SidebarView()
		=> InitializeComponent();

	private void OnShortcutMouseDown(object sender, MouseButtonEventArgs e)
	{
		if (sender is FrameworkElement { DataContext: SidebarShortcutViewModel { IsEditable: true } shortcut })
		{
			_dragged = shortcut;
			_start = e.GetPosition(ShortcutList);
			_isDragging = false;
		}
	}

	private void OnShortcutMouseMove(object sender, MouseEventArgs e)
	{
		if (_dragged is null || e.LeftButton != MouseButtonState.Pressed || DataContext is not SidebarViewModel sidebar)
			return;

		Point position = e.GetPosition(ShortcutList);

		if (!_isDragging)
		{
			if (Math.Abs(position.Y - _start.Y) < DragThreshold)
				return;

			_isDragging = true;

			_ = Mouse.Capture(ShortcutList, CaptureMode.SubTree);
		}

		SidebarShortcutViewModel[] shortcuts = [.. ShortcutList.Items.OfType<SidebarShortcutViewModel>()];

		for (int index = 0; index < shortcuts.Length; index++)
		{
			if (ShortcutList.ItemContainerGenerator.ContainerFromIndex(index) is not FrameworkElement container)
				continue;

			double top = container.TranslatePoint(new Point(0, 0), ShortcutList).Y;

			if (position.Y < top || position.Y >= top + container.ActualHeight)
				continue;

			if (shortcuts[index].IsEditable && !ReferenceEquals(shortcuts[index], _dragged))
				_ = sidebar.MoveShortcutAsync(_dragged, index - shortcuts.Count(static shortcut => !shortcut.IsEditable));

			break;
		}
	}

	private void OnShortcutMouseUp(object sender, MouseButtonEventArgs e)
	{
		bool wasDragging = _isDragging;

		_dragged = null;
		_isDragging = false;

		if (!wasDragging)
			return;

		Mouse.Capture(null);

		// The press ended a drag, so it does not start the program.
		e.Handled = true;
	}
}
