using DarkUI.WPF;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Closing;
using TombLib.WPF;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The main window of the new TombIDE: the regions of the shell around the page of the project in front. It holds no logic of its own; the shell view model decides what it shows.
/// </summary>
public partial class ShellWindow : Window
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly AsyncCloseGate _closeGate;

	private bool _isSessionEnding;
	private IntPtr _dialogOwner;

	/// <summary>
	/// Creates the window.
	/// </summary>
	/// <param name="shell">The shell view model.</param>
	/// <param name="dispatcher">Runs the end of a close on the UI thread, after the first close returned.</param>
	public ShellWindow(ShellViewModel shell, IUiDispatcher dispatcher)
	{
		InitializeComponent();

		DataContext = shell;

		// The content of the title bar is not in the logical tree of the window, so it is given its own data context.
		WindowOptions.SetTitleBarContent(this, new TitleBarView { DataContext = shell.TitleBar });

		// The question is the shell's (the review and the studio of every project); the stop is part of closing the projects, so there is nothing left to stop afterwards.
		_closeGate = new AsyncCloseGate(shell.CloseAllAsync, static () => Task.CompletedTask, shell.HasUnsavedWork, action => dispatcher.Post(action), Close);

		Closing += OnClosing;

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

	/// <summary>
	/// Tells the window that Windows ends the session, so that its close does not wait for a question that the system will not wait for.
	/// </summary>
	public void NotifySessionEnding()
		=> _isSessionEnding = true;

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

	// The close prompt of the studios is asynchronous, so the gate cancels the first close and closes the window again once the shell agreed.
	private void OnClosing(object? sender, CancelEventArgs e)
	{
		if (!_closeGate.Intercept(_isSessionEnding ? CloseReason.SessionEnding : CloseReason.Normal))
			e.Cancel = true;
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
