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
/// real time; the view model keeps the order. While a shortcut is dragged the pointer is the vertical resize arrow, and the drag ends (and the pointer returns) when the button is released, when the
/// pointer capture is lost and when Esc is pressed.
/// </summary>
public partial class SidebarView : UserControl
{
	// The pointer has to travel this far (in device independent pixels) before a press becomes a drag, so that a click still starts the program.
	private const double DragThreshold = 5;

	private SidebarShortcutViewModel? _dragged;
	private Point _start;
	private bool _isDragging;
	private Window? _window;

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

			// Only an active drag changes the pointer; a plain hover does not. The keyboard focus is not in the sidebar (the toolbar buttons are not focusable), so Esc is taken from the window.
			Mouse.OverrideCursor = Cursors.SizeNS;
			_window = Window.GetWindow(this);

			if (_window is not null)
				_window.PreviewKeyDown += OnWindowPreviewKeyDown;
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

	// The release is handled on the list and not on the button: with the pointer captured by the list, a release outside the list does not pass through the button.
	private void OnShortcutMouseUp(object sender, MouseButtonEventArgs e)
	{
		bool wasDragging = _isDragging;

		EndDrag();

		if (!wasDragging)
			return;

		// The press ended a drag, so it does not start the program.
		e.Handled = true;
	}

	private void OnShortcutListLostMouseCapture(object sender, MouseEventArgs e)
	{
		// The button that was pressed loses its capture to the list when the drag starts, and the event bubbles up from it; only the list losing it ends the drag.
		if (ReferenceEquals(e.OriginalSource, ShortcutList))
			EndDrag();
	}

	private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key != Key.Escape || !_isDragging)
			return;

		EndDrag();
		e.Handled = true;
	}

	private void EndDrag()
	{
		if (_window is not null)
		{
			_window.PreviewKeyDown -= OnWindowPreviewKeyDown;
			_window = null;
		}

		_dragged = null;
		_isDragging = false;

		Mouse.OverrideCursor = null;

		if (ReferenceEquals(Mouse.Captured, ShortcutList))
			Mouse.Capture(null);
	}
}
