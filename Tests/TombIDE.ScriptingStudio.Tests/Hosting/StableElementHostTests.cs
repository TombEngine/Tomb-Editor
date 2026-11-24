using System.Drawing;
using System.Windows.Forms;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// The host of the studio keeps its size while the form is minimized (owner feedback F8): a docked host that is laid out at 0 by 0 and back squeezes the dock panes of
/// the WPF content to their minimum, and the bottom dock came back almost closed.
/// </summary>
[TestClass]
public class StableElementHostTests
{
	[TestMethod]
	public void TheHostKeepsItsSize_WhileTheFormIsMinimized_AndFollowsTheFormAfterTheRestore() => StaTest.Run(() =>
	{
		using var form = new Form { StartPosition = FormStartPosition.Manual, Location = new Point(-3000, 0), Size = new Size(800, 600), ShowInTaskbar = false };
		using var host = new StableElementHost { Dock = DockStyle.Fill };

		form.Controls.Add(host);
		form.Show();
		Application.DoEvents();

		Size normal = host.Size;

		Assert.IsTrue(normal.Width > 0 && normal.Height > 0);

		form.WindowState = FormWindowState.Minimized;
		Application.DoEvents();

		Assert.AreEqual(normal, host.Size, "A minimized form leaves the size of the host alone.");

		form.WindowState = FormWindowState.Normal;
		Application.DoEvents();

		Assert.AreEqual(normal, host.Size, "The restore gives the same size back.");

		form.Size = new Size(900, 700);
		Application.DoEvents();

		Assert.IsTrue(host.Width > normal.Width && host.Height > normal.Height, "A normal resize still resizes the host.");
	});
}
