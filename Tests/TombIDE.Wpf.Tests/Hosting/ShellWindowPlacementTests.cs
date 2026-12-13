using Nickelony.Toolkit.Windowing;
using System.Windows;
using TombIDE.Core.Settings;
using TombIDE.Wpf.Hosting;
using TombIDE.Wpf.Tests.Infrastructure;

namespace TombIDE.Wpf.Tests.Hosting;

/// <summary>
/// The main window opens where it was when a screen that exists now shows enough of that place, and at its default size, centered, otherwise. The window is made and never shown.
/// </summary>
[TestClass]
public class ShellWindowPlacementTests
{
	private static readonly ScreenDescriptor[] s_screens = [new(new WindowBounds(0, 0, 3840, 2100), IsPrimary: true)];

	[TestMethod]
	public void NothingSaved_OrAPlaceOffEveryScreen_KeepsTheDefaultSizeCentered() => WpfTestHost.Run(() =>
	{
		var window = new Window { Width = 1280, Height = 800, WindowStartupLocation = WindowStartupLocation.CenterScreen, ShowActivated = false };

		Assert.IsFalse(ShellWindowPlacement.Restore(window, null, s_screens));
		Assert.IsFalse(ShellWindowPlacement.Restore(window, new WindowPlacement(9000, 9000, 1000, 600, true), s_screens));
		Assert.AreEqual(WindowStartupLocation.CenterScreen, window.WindowStartupLocation);
		Assert.AreEqual(WindowState.Normal, window.WindowState);
		Assert.AreEqual(1280.0, window.Width);
	});

	[TestMethod]
	public void APlaceOnAScreen_PlacesTheWindowManually_AndAMaximizedWindowOpensMaximized() => WpfTestHost.Run(() =>
	{
		var window = new Window { Width = 1280, Height = 800, WindowStartupLocation = WindowStartupLocation.CenterScreen, ShowActivated = false };

		Assert.IsTrue(ShellWindowPlacement.Restore(window, new WindowPlacement(100, 100, 1000, 600, true), s_screens));
		Assert.AreEqual(WindowStartupLocation.Manual, window.WindowStartupLocation);
		Assert.AreEqual(WindowState.Maximized, window.WindowState);
	});
}
