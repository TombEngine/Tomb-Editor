using System.Windows;
using System.Windows.Interop;
using TombLib.WPF;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// A WPF dialog of TombIDE is owned by the main window: without an owner, the main window came to the front over a modal dialog after the user
/// switched to another application and back, and the dialog, which still blocks the window, could not be reached.
/// </summary>
[TestClass]
public class DialogOwnerTests
{
	// The window of the host, off the screen: its handle is the one that the shell registers as the owner of the dialogs.
	private static Window ShowHostWindow()
	{
		var window = new Window { WindowStartupLocation = WindowStartupLocation.Manual, Left = -3000, Top = 0, Width = 200, Height = 100, ShowInTaskbar = false, ShowActivated = false };

		window.Show();

		return window;
	}

	private static IntPtr HandleOf(Window window)
		=> new WindowInteropHelper(window).Handle;

	[TestMethod]
	public void ADialogWithoutAWpfOwner_GetsTheRegisteredWindowAsItsNativeOwner() => StaTest.Run(() =>
	{
		Window shell = ShowHostWindow();

		try
		{
			DialogOwner.Register(HandleOf(shell));

			var dialog = new Window { ShowInTaskbar = true };

			Assert.IsTrue(DialogOwner.Attach(dialog));
			Assert.AreEqual(HandleOf(shell), new WindowInteropHelper(dialog).Owner);
			Assert.IsFalse(dialog.ShowInTaskbar, "A dialog of the shell window has no taskbar button of its own.");

			var wpfOwner = new Window { ShowInTaskbar = false, Left = -3000 };

			wpfOwner.Show();

			var owned = new Window { Owner = wpfOwner };

			Assert.IsFalse(DialogOwner.Attach(owned), "A dialog that a WPF window owns keeps that owner.");
			wpfOwner.Close();
		}
		finally
		{
			DialogOwner.Register(IntPtr.Zero);
			shell.Close();
		}
	});

	[TestMethod]
	public void WithNoRegisteredWindow_NothingIsAttached() => StaTest.Run(() =>
	{
		DialogOwner.Register(IntPtr.Zero);

		Assert.IsFalse(DialogOwner.Attach(new Window()));
	});

	[TestMethod]
	public void AWindowWhoseHandleIsGone_IsNoOwner_AndADialogThenHasNone() => StaTest.Run(() =>
	{
		Window shell = ShowHostWindow();

		IntPtr handle = HandleOf(shell);

		try
		{
			DialogOwner.Register(handle);

			Assert.AreEqual(handle, DialogOwner.Handle);

			shell.Close();

			Assert.AreEqual(IntPtr.Zero, DialogOwner.Handle, "A dead handle is not given out (the message boxes read it).");
			Assert.IsFalse(DialogOwner.Attach(new Window()), "A dialog of a window that is gone has no owner, instead of an owner that cannot be used.");
		}
		finally
		{
			DialogOwner.Register(IntPtr.Zero);
		}
	});

	[TestMethod]
	public void AHostForgetsItsOwnHandleOnly_AndADialogWithAnOwnerOpensOverIt() => StaTest.Run(() =>
	{
		Window shell = ShowHostWindow();

		try
		{
			DialogOwner.Register(HandleOf(shell));
			DialogOwner.Unregister(new IntPtr(1234));

			Assert.AreEqual(HandleOf(shell), DialogOwner.Handle, "Another handle does not clear the registration.");

			var dialog = new Window { WindowStartupLocation = WindowStartupLocation.CenterScreen };

			Assert.IsTrue(DialogOwner.Attach(dialog));
			Assert.AreEqual(WindowStartupLocation.CenterOwner, dialog.WindowStartupLocation, "With an owner the dialog opens over it.");

			DialogOwner.Unregister(HandleOf(shell));

			var other = new Window { WindowStartupLocation = WindowStartupLocation.CenterScreen };

			Assert.IsFalse(DialogOwner.Attach(other));
			Assert.AreEqual(WindowStartupLocation.CenterScreen, other.WindowStartupLocation, "With no owner it opens at the centre of the screen.");
		}
		finally
		{
			DialogOwner.Register(IntPtr.Zero);
			shell.Close();
		}
	});
}
