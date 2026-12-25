using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DarkUI.WPF.Extensions;
using Nickelony.Toolkit.QuickPick.Wpf;
using TombIDE.Imaging;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Switcher;
using TombLib.WPF.Input;

namespace TombIDE.Views;

/// <summary>
/// The view of the title bar: the logo button with its list, the project actions and the Help button. It holds no logic of its own; the list takes a click or Enter on a row and runs the
/// command of the row.
/// </summary>
public partial class TitleBarView : UserControl
{
	// The quick pick opens over the box: 600 px wide on the axis of the bar, and its input at the y of the box, 8 px from the top of the bar (the frame and the padding take 5).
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

		_commandCenter = new QuickPickPresenter(Root, viewModel.CommandCenter.Controller, new QuickPickPresenterHooks { ResolveIcon = static key => ShellImageConverter.Load(ShellImageKind.Icon, key) });

		_commandCenter.Box.TopOffset = CommandCenterTopOffset;
		_commandCenter.Box.Width = CommandCenterWidth;
		_commandCenter.Box.MinRowHeight = 24;
		EnterOnce.Attach(_commandCenter.Box);
	}

	// The list opens focused (Ctrl+Alt+P, then the arrow keys and Enter): on the project in front, or on the first row that can be chosen. With a filter box, the filter takes the focus.
	private void OnSwitcherOpened(object? sender, EventArgs e)
	{
		// Text that was typed right before the list closed is still in the box.
		FilterBox.Clear();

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
	}

	// Escape in the search box first clears the text, which never gets here.
	private void OnSwitcherKeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key != Key.Escape)
			return;

		CloseSwitcher();
		e.Handled = true;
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
