using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using TombIDE.Presentation.Shell.Switcher;
using TombLib.WPF;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The view of the title bar: the logo button with its list, the project actions and the Help button. It holds no logic of its own; the list takes a click or Enter on a row and runs the
/// command of the row.
/// </summary>
public partial class TitleBarView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public TitleBarView()
		=> InitializeComponent();

	// The list opens focused (Ctrl+Alt+P, then the arrow keys and Enter): on the project in front, or on the first row that can be chosen. With a filter box, the filter takes the focus.
	private void OnSwitcherOpened(object? sender, EventArgs e)
	{
		_ = SwitcherList.Dispatcher.BeginInvoke(
			DispatcherPriority.Loaded,
			() =>
			{
				SwitcherEntry? target = SwitcherList.Items.OfType<SwitcherEntry>().FirstOrDefault(static entry => entry is SwitcherProjectViewModel { IsActive: true })
					?? SwitcherList.Items.OfType<SwitcherEntry>().FirstOrDefault(static entry => entry.IsSelectable);

				SwitcherList.SelectedItem = target;

				if (FilterBox.IsVisible)
				{
					_ = FilterBox.Focus();

					return;
				}

				if (target is not null && SwitcherList.ItemContainerGenerator.ContainerFromItem(target) is ListBoxItem item)
					_ = item.Focus();
			});
	}

	private void OnHelpClick(object sender, RoutedEventArgs e)
	{
		if (HelpButton.ContextMenu is not { } menu)
			return;

		menu.PlacementTarget = HelpButton;
		menu.IsOpen = true;
	}

	private void OnSwitcherItemMouseUp(object sender, MouseButtonEventArgs e)
	{
		// The close button of a project row is its own action.
		if (e.OriginalSource is DependencyObject source && source.FindAncestorOrSelf<Button>() is not null)
			return;

		if (sender is ListBoxItem { DataContext: SwitcherEntry entry })
			Choose(entry);
	}

	private void OnSwitcherListKeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key is Key.Enter or Key.Space && SwitcherList.SelectedItem is SwitcherEntry entry)
		{
			Choose(entry);
			e.Handled = true;
		}
		else if (e.Key == Key.Escape)
		{
			CloseSwitcher();
			e.Handled = true;
		}
	}

	private void Choose(SwitcherEntry entry)
	{
		if (!entry.IsSelectable || entry.Command is not { } command || !command.CanExecute(null))
			return;

		CloseSwitcher();
		command.Execute(null);
	}

	private void CloseSwitcher()
	{
		SwitcherList.SelectedItem = null;
		SwitcherPopup.IsOpen = false;
	}
}
