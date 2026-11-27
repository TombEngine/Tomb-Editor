using System.Windows;
using TombIDE.Presentation.Shell;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The main window of the new TombIDE: the regions of the shell around the page of the project in front. It holds no logic of its own; the shell view model decides what it shows.
/// </summary>
public partial class ShellWindow : Window
{
	/// <summary>
	/// Creates the window.
	/// </summary>
	/// <param name="shell">The shell view model.</param>
	public ShellWindow(ShellViewModel shell)
	{
		InitializeComponent();

		DataContext = shell;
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
