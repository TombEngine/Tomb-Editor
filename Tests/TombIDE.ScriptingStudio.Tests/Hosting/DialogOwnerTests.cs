using System.Drawing;
using System.Windows;
using System.Windows.Forms;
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
	[TestMethod]
	public void ADialogWithoutAWpfOwner_GetsTheRegisteredFormAsItsNativeOwner() => StaTest.Run(() =>
	{
		using var form = new Form { StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-3000, 0), ShowInTaskbar = false };

		form.Show();

		try
		{
			DialogOwner.Register(form.Handle);

			var dialog = new Window { ShowInTaskbar = true };

			Assert.IsTrue(DialogOwner.Attach(dialog));
			Assert.AreEqual(form.Handle, new WindowInteropHelper(dialog).Owner);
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
		}
	});

	[TestMethod]
	public void WithNoRegisteredForm_NothingIsAttached() => StaTest.Run(() =>
	{
		DialogOwner.Register(IntPtr.Zero);

		Assert.IsFalse(DialogOwner.Attach(new Window()));
	});
}
