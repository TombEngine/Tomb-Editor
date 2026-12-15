using Nickelony.Toolkit.Windowing;
using System.Windows;
using TombIDE.Core.Settings;
using TombIDE.Wpf.Hosting;
using TombIDE.Wpf.Tests.Infrastructure;

namespace TombIDE.Wpf.Tests.Hosting;

/// <summary>
/// The main window opens where it was, with its size and its maximized state, also when the screens changed; and at its default size, centered, only when nothing usable was saved. The window
/// is made and never shown.
/// </summary>
[TestClass]
public class ShellWindowPlacementTests
{
	private static readonly ScreenDescriptor[] s_screens = [new(new WindowBounds(0, 0, 3840, 2100), IsPrimary: true)];

	private static Window CreateWindow()
		=> new() { Width = 1280, Height = 800, MinWidth = 1000, MinHeight = 500, WindowStartupLocation = WindowStartupLocation.CenterScreen, ShowActivated = false };

	[TestMethod]
	public void NothingSaved_OrAnUnusablePlacement_KeepsTheDefaultSizeCentered() => WpfTestHost.Run(() =>
	{
		Window window = CreateWindow();

		Assert.IsFalse(ShellWindowPlacement.Restore(window, null, s_screens));
		Assert.IsFalse(ShellWindowPlacement.Restore(window, new WindowPlacement(100, 100, 0.0, 600.0, true), s_screens));
		Assert.AreEqual(WindowStartupLocation.CenterScreen, window.WindowStartupLocation);
		Assert.AreEqual(WindowState.Normal, window.WindowState);
		Assert.AreEqual(1280.0, window.Width);
	});

	[TestMethod]
	public void APlaceOnAScreen_PlacesTheWindowManually_WithItsSize_AndAMaximizedWindowOpensMaximized() => WpfTestHost.Run(() =>
	{
		Window window = CreateWindow();

		// The final fit of the window is made against the real monitors, so the saved size fits the smallest screen a runner has (1024 x 768).
		if (SystemParameters.WorkArea.Width < 1010.0 || SystemParameters.WorkArea.Height < 600.0)
			Assert.Inconclusive("The work area of this machine is smaller than the saved size.");

		Assert.IsTrue(ShellWindowPlacement.Restore(window, new WindowPlacement(100, 100, 1010.0, 600.0, true), s_screens));
		Assert.AreEqual(WindowStartupLocation.Manual, window.WindowStartupLocation);
		Assert.AreEqual(WindowState.Maximized, window.WindowState);
		Assert.AreEqual(1010.0, window.Width, 1.0, "The saved size in units is the size, on the monitor that the window is on.");
		Assert.AreEqual(600.0, window.Height, 1.0);
	});

	[TestMethod]
	public void APlaceOffEveryScreen_StillGivesTheSavedSizeAndTheMaximizedState() => WpfTestHost.Run(() =>
	{
		Window window = CreateWindow();

		Assert.IsTrue(ShellWindowPlacement.Restore(window, new WindowPlacement(9000, 9000, 1100.0, 650.0, true), s_screens));
		Assert.AreEqual(WindowState.Maximized, window.WindowState);

		// The window is moved onto a screen that exists and keeps its size (shrunk only when that screen is smaller), never the default 1280 x 800.
		Assert.IsTrue(window.Width is >= 1000.0 and <= 1101.0, window.Width.ToString());
		Assert.IsTrue(window.Height is >= 500.0 and <= 651.0, window.Height.ToString());
	});
}
