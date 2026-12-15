using System.Windows;
using System.Windows.Interop;
using TombLib.WPF;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// A WPF dialog of TombIDE is owned by the main form (owner feedback F12): without an owner, the main window came to the front over a modal dialog after the user
/// switched to another application and back, and the dialog, which still blocks the form, could not be reached.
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
		Window form = ShowHostWindow();

		try
		{
			DialogOwner.Register(HandleOf(form));

			var dialog = new Window { ShowInTaskbar = true };

			Assert.IsTrue(DialogOwner.Attach(dialog));
			Assert.AreEqual(HandleOf(form), new WindowInteropHelper(dialog).Owner);
			Assert.IsFalse(dialog.ShowInTaskbar, "A dialog of the form has no taskbar button of its own.");

			var wpfOwner = new Window { ShowInTaskbar = false, Left = -3000 };

			wpfOwner.Show();

			var owned = new Window { Owner = wpfOwner };

			Assert.IsFalse(DialogOwner.Attach(owned), "A dialog that a WPF window owns keeps that owner.");
			wpfOwner.Close();
		}
		finally
		{
			DialogOwner.Register(IntPtr.Zero);
			form.Close();
		}
	});

	[TestMethod]
	public void WithNoRegisteredForm_NothingIsAttached() => StaTest.Run(() =>
	{
		DialogOwner.Register(IntPtr.Zero);

		Assert.IsFalse(DialogOwner.Attach(new Window()));
	});

	[TestMethod]
	public void AWindowWhoseHandleIsGone_IsNoOwner_AndADialogThenHasNone() => StaTest.Run(() =>
	{
		Window form = ShowHostWindow();

		IntPtr handle = HandleOf(form);

		try
		{
			DialogOwner.Register(handle);

			Assert.AreEqual(handle, DialogOwner.Handle);

			form.Close();

			Assert.AreEqual(IntPtr.Zero, DialogOwner.Handle, "A dead handle is not given out (the message boxes read it).");
			Assert.IsFalse(DialogOwner.Attach(new Window()), "A dialog of a form that is gone has no owner, instead of an owner that cannot be used.");
		}
		finally
		{
			DialogOwner.Register(IntPtr.Zero);
		}
	});

	[TestMethod]
	public void AHostForgetsItsOwnHandleOnly_AndADialogWithAnOwnerOpensOverIt() => StaTest.Run(() =>
	{
		Window form = ShowHostWindow();

		try
		{
			DialogOwner.Register(HandleOf(form));
			DialogOwner.Unregister(new IntPtr(1234));

			Assert.AreEqual(HandleOf(form), DialogOwner.Handle, "Another handle does not clear the registration.");

			var dialog = new Window { WindowStartupLocation = WindowStartupLocation.CenterScreen };

			Assert.IsTrue(DialogOwner.Attach(dialog));
			Assert.AreEqual(WindowStartupLocation.CenterOwner, dialog.WindowStartupLocation, "With an owner the dialog opens over it.");

			DialogOwner.Unregister(HandleOf(form));

			var other = new Window { WindowStartupLocation = WindowStartupLocation.CenterScreen };

			Assert.IsFalse(DialogOwner.Attach(other));
			Assert.AreEqual(WindowStartupLocation.CenterScreen, other.WindowStartupLocation, "With no owner it opens at the centre of the screen.");
		}
		finally
		{
			DialogOwner.Register(IntPtr.Zero);
			form.Close();
		}
	});
}
