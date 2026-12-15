using DarkUI.WPF;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using TombIDE.Core.Tests.Shell;
using TombIDE.Wpf.Tests.Infrastructure;
using TombIDE.Wpf.Views;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// F110: a disabled control of the title bar keeps its area client. A disabled element takes no input, so the hit test of the window chrome found the caption under it, and a fast second click on a
/// disabled Back or Forward button was a double-click on the caption, which maximizes or restores the window.
/// </summary>
[TestClass]
public class TitleBarHitTestTests
{
	private const int HtClient = 1;
	private const int HtCaption = 2;
	private const uint WmNcHitTest = 0x0084;
	private const uint WmNcLButtonDblClk = 0x00A3;

	private static readonly string[] s_controls = ["Back", "Forward", "LaunchGame", "OpenFolder", "CommandCenter"];

	[TestMethod]
	public void TheAreaOfADisabledTitleBarButtonAnswersClientToTheHitTestOfTheWindow()
	{
		using ShellParts parts = new(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			_ = WpfTestHost.Await(parts.OpenAsync("Verdant Temple", EngineIds.Ten));

			Window window = Show(parts, out TitleBarView view);

			try
			{
				IntPtr handle = new WindowInteropHelper(window).Handle;

				DisableAll(view);

				foreach (string id in s_controls)
				{
					FrameworkElement control = Find(view, id);

					Assert.IsFalse(control.IsEnabled, id + " is disabled for the test.");
					Assert.AreEqual(HtClient, HitTest(handle, control), id + ": the area of a disabled button is client, not caption.");
				}

				// The empty part of the bar is still the caption, so that the bar drags the window. The bar has an empty part on each side of the command center; the wider one
				// is probed, since which one has room depends on the width of the window.
				FrameworkElement box = Find(view, "CommandCenter");
				double boxLeft = box.TranslatePoint(new Point(0.0, 0.0), window).X;
				double boxRight = box.TranslatePoint(new Point(box.ActualWidth, 0.0), window).X;
				FrameworkElement forward = Find(view, "Forward");
				double forwardRight = forward.TranslatePoint(new Point(forward.ActualWidth, 0.0), window).X;
				double launchLeft = Find(view, "LaunchGame").TranslatePoint(new Point(0.0, 0.0), window).X;
				(double from, double to) gap = boxLeft - forwardRight >= launchLeft - boxRight ? (forwardRight, boxLeft) : (boxRight, launchLeft);

				Assert.IsTrue(gap.to - gap.from >= 8.0, $"The bar has an empty part to drag (Forward ends at {forwardRight}, the command center spans {boxLeft} to {boxRight}, Launch starts at {launchLeft}).");
				Assert.AreEqual(HtCaption, HitTest(handle, new Point((gap.from + gap.to) / 2.0, 20.0), window), "The empty part of the bar is the caption.");
			}
			finally
			{
				window.Close();
			}
		});
	}

	// The end-to-end form of the rule above: the double-click the window gets over a disabled button carries the answer of its hit test, and
	// with client there the window keeps its state. It guards the whole path, should the hit test or the chrome change.
	[TestMethod]
	public void ADoubleClickOnADisabledTitleBarButtonLeavesTheStateOfTheWindowAlone()
	{
		using ShellParts parts = new(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			_ = WpfTestHost.Await(parts.OpenAsync("Verdant Temple", EngineIds.Ten));

			Window window = Show(parts, out TitleBarView view);

			try
			{
				IntPtr handle = new WindowInteropHelper(window).Handle;

				DisableAll(view);

				foreach (string id in s_controls)
				{
					FrameworkElement control = Find(view, id);
					Point screen = control.PointToScreen(new Point(control.ActualWidth / 2.0, control.ActualHeight / 2.0));

					// What the system does for a double-click: it asks where the pointer is, then sends the second click of that area to the window.
					IntPtr area = SendMessage(handle, WmNcHitTest, IntPtr.Zero, Pack(screen));
					Assert.AreEqual(HtClient, (int)area, id + ": the pointer is over client area.");

					bool posted = PostMessage(handle, WmNcLButtonDblClk, area, Pack(screen));

					Assert.IsTrue(posted, id + ": the message is posted.");

					// The message queue is empty once the posted message is handled; the window must still be normal.

					WpfTestHost.Flush();

					Assert.AreEqual(WindowState.Normal, window.WindowState, id + ": a double-click on a disabled button does not maximize the window.");
				}
			}
			finally
			{
				window.Close();
			}
		});
	}

	internal static Window Show(ShellParts parts, out TitleBarView view)
	{
		view = new TitleBarView { DataContext = parts.TitleBar };

		var window = new Window
		{
			Style = (Style)Application.Current.FindResource("CustomWindowStyle"),
			Content = new Border(),
			// Windows shrinks a window that is wider than the screen to it, so the bar is laid out at a width that every runner's screen holds (1024 x 768).
			Width = 1000,
			Height = 300,
			WindowStartupLocation = WindowStartupLocation.Manual,
			Left = -10000,
			Top = -10000,
			ShowInTaskbar = false,
			ShowActivated = false
		};

		WindowOptions.SetTitleBarHeight(window, 40.0);
		WindowOptions.SetTitleBarContent(window, view);

		window.Show();
		window.UpdateLayout();
		WpfTestHost.Flush();

		return window;
	}

	private static void DisableAll(DependencyObject view)
	{
		// Back and Forward are disabled by the empty history; the others stand for a command that cannot run.
		foreach (string id in s_controls)
			Find(view, id).IsEnabled = false;

		WpfTestHost.Flush();
	}

	internal static FrameworkElement Find(DependencyObject root, string automationId)
		=> FindAll(root).FirstOrDefault(element => AutomationProperties.GetAutomationId(element) == automationId) ?? throw new AssertFailedException("The " + automationId + " control.");

	private static IEnumerable<FrameworkElement> FindAll(DependencyObject root)
	{
		int count = VisualTreeHelper.GetChildrenCount(root);

		for (int index = 0; index < count; index++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, index);

			if (child is FrameworkElement element)
				yield return element;

			foreach (FrameworkElement deeper in FindAll(child))
				yield return deeper;
		}
	}

	private static int HitTest(IntPtr handle, FrameworkElement control)
		=> HitTest(handle, new Point(control.ActualWidth / 2.0, control.ActualHeight / 2.0), control);

	private static int HitTest(IntPtr handle, Point point, FrameworkElement relativeTo)
		=> (int)SendMessage(handle, WmNcHitTest, IntPtr.Zero, Pack(relativeTo.PointToScreen(point)));

	private static IntPtr Pack(Point screen)
		=> (IntPtr)((((int)screen.Y & 0xFFFF) << 16) | ((int)screen.X & 0xFFFF));

	[DllImport("user32.dll", EntryPoint = "SendMessageW")]
	private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

	[DllImport("user32.dll", EntryPoint = "PostMessageW")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
}
