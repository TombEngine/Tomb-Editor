using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Nickelony.Toolkit.QuickPick.Wpf;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Switcher;
using TombIDE.Wpf.Imaging;
using TombLib.WPF;
using TombLib.Workbench.Wpf.Palette;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The view of the title bar: the logo button with its list, the project actions and the Help button. It holds no logic of its own; the list takes a click or Enter on a row and runs the
/// command of the row.
/// </summary>
public partial class TitleBarView : UserControl
{
	// The quick pick opens over the box (design R7): 600 px wide on the axis of the bar, and its input at the y of the box, 8 px from the top of the bar (the frame and the padding take 5).
	private const double CommandCenterWidth = 600;
	private const double CommandCenterTopOffset = 3;

	private QuickPickPresenter? _commandCenter;

	/// <summary>
	/// Creates the view.
	/// </summary>
	public TitleBarView()
	{
		InitializeComponent();

		Loaded += OnLoaded;
	}

	// The quick pick of the Command Center hangs from the bar. Its controller belongs to the thread that creates it and needs the synchronization context of the dispatcher, which exists once the
	// window is on screen and the message loop runs, so the presenter is made when the bar is loaded and not when the window is made.
	private void OnLoaded(object sender, RoutedEventArgs e)
	{
		if (_commandCenter is not null || DataContext is not TitleBarViewModel viewModel)
			return;

		_commandCenter = new QuickPickPresenter(Root, viewModel.CommandCenter.Controller, new QuickPickPresenterHooks { ResolveIcon = static key => ShellImageConverter.Load(key.StartsWith("ide-", System.StringComparison.Ordinal) ? ShellImageKind.Mode : ShellImageKind.Icon, key) });

		// The rows of the list are as wide as the entry above them (the row list of the Toolkit keeps a 1 px padding of the system style).
		QuickPickBoxLayout.AlignRowsWithEntry(_commandCenter.Box);

		_commandCenter.Box.TopOffset = CommandCenterTopOffset;
		_commandCenter.Box.Width = CommandCenterWidth;
		_commandCenter.Box.RowHeight = 24;
	}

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
