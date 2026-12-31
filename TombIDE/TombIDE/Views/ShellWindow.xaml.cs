using DarkUI.WPF;
using Nickelony.Toolkit.Windowing;
using Nickelony.Toolkit.Windowing.Wpf;
using NLog;
using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using TombIDE.ExtensionHosting;
using TombIDE.Extensions;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.WPF;

namespace TombIDE.Views;

/// <summary>
/// The main window of the new TombIDE: the regions of the shell around the page of the project in front. It holds no logic of its own; the shell view model decides what it shows.
/// </summary>
public partial class ShellWindow : Window
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly WindowCloseGate _closeGate;
	private readonly TitleBarView _titleBar;

	private IntPtr _dialogOwner;

	/// <summary>
	/// Creates the window.
	/// </summary>
	/// <param name="shell">The shell view model.</param>
	/// <param name="agentStatuses">The status of the agent bridges of the shell and of the open studios.</param>
	public ShellWindow(ShellViewModel shell, AgentStatusList agentStatuses)
	{
		AgentStatuses = agentStatuses;

		InitializeComponent();

		DataContext = shell;

		// The content of the title bar is not in the logical tree of the window, so it is given its own data context.
		_titleBar = new TitleBarView { DataContext = shell.TitleBar };

		WindowOptions.SetTitleBarContent(this, _titleBar);

		// The close prompt of the studios is asynchronous, so the first close is canceled and the window closes again once the shell agreed. The question is the shell's (the review and the
		// studio of every project); the stop is part of closing the projects, so there is nothing left to stop afterwards. The end of the Windows session skips the question when nothing is unsaved.
		_closeGate = this.AttachCloseGate(
			shell.CloseAllToEndAsync,
			isDirty: shell.HasUnsavedWork,
			reportFault: static exception => s_logger.Error(exception, "The question before the window closes failed."));

		// A project file that something else edited while the IDE was in the background is found when the window comes to the front; not while the window closes, so that no
		// question about a project comes between the close review and the end of the projects.
		Activated += (_, _) =>
		{
			if (!_closeGate.IsClosing)
				_ = NotifyActivatedAsync(shell);
		};

		// The studios are told when the window goes to the background, so that they save what the user asked them to save when the focus leaves and hold their questions.
		Deactivated += (_, _) =>
		{
			if (!_closeGate.IsClosing)
				shell.NotifyWindowDeactivated();
		};

		// The windows that the studios open without an owner of their own (message boxes, the Options window) are owned by this window: it registers itself once, because several studios share it and
		// the first one that stops must not take it away from the others.
		SourceInitialized += (_, _) =>
		{
			_dialogOwner = new WindowInteropHelper(this).Handle;

			DialogOwner.Register(_dialogOwner);
		};

		Closed += (_, _) => DialogOwner.Unregister(_dialogOwner);
	}

	/// <summary>Gets a value indicating whether the window is closing for good, or a close is under way and its question is open.</summary>
	public bool IsClosing => _closeGate.IsClosing;

	/// <summary>Gets the status of the agent bridges, which the status bar shows.</summary>
	public AgentStatusList AgentStatuses { get; }

	/// <summary>
	/// Puts the commands of the extensions into the menu of the title bar, which stays hidden when there are none, and into the menu of the script editors.
	/// </summary>
	/// <param name="menu">Fills the menus.</param>
	/// <param name="host">Runs the commands.</param>
	/// <param name="studios">Finds the script editors.</param>
	internal void ShowExtensionCommands(ExtensionsMenu menu, CommandHost host, OpenStudios studios)
	{
		menu.Fill(_titleBar.ExtensionsMenuItem, id => new HostCommand(host, id));
		menu.AddPanels(_titleBar.ExtensionsMenuItem, id => new HostCommand(host, id));
		studios.Follow((_, studio) => studio.EditorMenuOpening += (_, e) => menu.AddToOpening(e.Menu, ScriptMenus.Editor, id => new HostCommand(host, id)));
	}

	/// <summary>
	/// Shows the items of the extensions in the status bar of the window. The bar of the studio of a project has none.
	/// </summary>
	/// <param name="statusBar">Brings the items to the bar.</param>
	/// <param name="host">Runs the commands of the items.</param>
	internal void ShowExtensionStatusItems(ExtensionStatusBar statusBar, CommandHost host)
		=> statusBar.Attach(StatusBarRegion.Bar, StatusBarRegion.ExtensionItems, id => new HostCommand(host, id));

	private static async Task NotifyActivatedAsync(ShellViewModel shell)
	{
		try
		{
			await shell.NotifyWindowActivatedAsync();
		}
		catch (Exception exception)
		{
			s_logger.Error(exception, "The check for projects that changed on the disk failed.");
		}
	}

	/// <summary>
	/// Brings the window to the front: restores it when it is minimized, and takes the focus away from the program that the user was in, which a second start of the IDE may do.
	/// </summary>
	public void BringToFront()
	{
		if (WindowState == WindowState.Minimized)
			WindowState = WindowState.Normal;

		_ = Activate();

		// The foreground lock of Windows lets a window that is not in the foreground flash instead of coming up; turning the topmost state on and off brings it up.
		Topmost = true;
		Topmost = false;

		_ = Focus();
	}
}
