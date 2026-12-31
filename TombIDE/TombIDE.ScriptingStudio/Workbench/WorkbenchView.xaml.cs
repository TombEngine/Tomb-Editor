using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using TombLib.Workbench.Wpf.Palette;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// The window of the studio: the menu row, the toolbar row, the docked content and the status bar. The controls are built by
/// <see cref="WorkbenchFactory"/> from the command surface and the docking presenter; the view places them and owns what they need until it
/// is disposed.
/// </summary>
internal sealed partial class WorkbenchView : UserControl, IDisposable
{
	private const double CommandCenterCompactBelow = 900.0;

	private readonly List<IDisposable> _owned;

	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="WorkbenchView"/> class.
	/// </summary>
	/// <param name="viewModel">The presentation state.</param>
	/// <param name="menu">The menu row.</param>
	/// <param name="toolbars">The toolbar row.</param>
	/// <param name="dock">The docking surface.</param>
	/// <param name="statusBar">The status bar.</param>
	/// <param name="owned">What the view disposes with itself, last first.</param>
	public WorkbenchView(WorkbenchViewModel viewModel, Menu menu, ToolBarTray toolbars, StudioDock dock, UIElement statusBar, IEnumerable<IDisposable> owned, CommandCenterBox? commandCenter = null)
	{
		InitializeComponent();

		DataContext = viewModel;
		ViewModel = viewModel;

		Menu = menu;
		Toolbars = toolbars;
		Dock = dock;

		MenuHost.Content = menu;
		ToolbarHost.Content = toolbars;
		DockHost.Content = dock.Manager;
		StatusBarHost.Content = statusBar;

		// The command center shrinks to its icon when the window is too narrow for the toolbars and the box.
		if (commandCenter is not null)
		{
			CommandCenterHost.Content = commandCenter;
			CommandCenter = commandCenter;
			SizeChanged += (_, e) => commandCenter.IsCompact = e.NewSize.Width < CommandCenterCompactBelow;
		}

		_owned = [.. owned];
	}

	/// <summary>
	/// Gets the presentation state.
	/// </summary>
	public WorkbenchViewModel ViewModel { get; }

	/// <summary>
	/// Gets the command center at the right end of the toolbar row, or <see langword="null"/> when the window has none.
	/// </summary>
	public CommandCenterBox? CommandCenter { get; }

	/// <summary>
	/// Gets the menu row.
	/// </summary>
	public Menu Menu { get; }

	/// <summary>
	/// Gets the toolbar row.
	/// </summary>
	public ToolBarTray Toolbars { get; }

	/// <summary>
	/// Gets the docking surface.
	/// </summary>
	public StudioDock Dock { get; }

	/// <summary>
	/// Gets the popup of the palette, or <see langword="null"/> before the factory attached it.
	/// </summary>
	public WorkbenchPalettePresenter? Palette { get; private set; }

	/// <summary>
	/// Gives the view the palette popup that hangs from it; the view disposes it first.
	/// </summary>
	/// <param name="palette">The presenter of the palette.</param>
	public void AttachPalette(WorkbenchPalettePresenter palette)
	{
		Palette = palette;
		_owned.Add(palette);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		for (int index = _owned.Count - 1; index >= 0; index--)
			_owned[index].Dispose();

		ViewModel.Dispose();
	}
}
