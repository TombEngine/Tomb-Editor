using Nickelony.Toolkit.Windowing;
using Nickelony.Toolkit.Windowing.Wpf;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using TombIDE.Core.Settings;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// Remembers the size, the position and the maximized state of the main window between two runs (<see cref="IdeSettings.MainWindow"/>). The window opens where it was, moved onto the nearest
/// work area and shrunk to it when the screens changed (<see cref="WindowPlacementRules"/>, which uses the planner of the Toolkit); only a placement that is not usable gives the default size,
/// centered.
/// </summary>
/// <remarks>
/// The size is saved in device-independent units. A window that is moved to a monitor of another scale gets the size of that monitor's pixels from WPF (it answers the change of scale), so after
/// the move the size is set again from the saved units, which is what keeps the size from growing or shrinking by the ratio of the scales at each start.
/// </remarks>
public sealed class ShellWindowPlacement
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private WindowPlacement? _latest;

	/// <summary>
	/// Gets the placement that the last close of the window had, or <see langword="null"/> when the window did not close yet.
	/// </summary>
	public WindowPlacement? Latest => _latest;

	/// <summary>
	/// Moves and sizes a window that is not shown yet to the place that it had.
	/// </summary>
	/// <param name="window">The window.</param>
	/// <param name="saved">The saved placement, or <see langword="null"/>.</param>
	/// <param name="screens">The screens that exist now.</param>
	/// <returns><see langword="true"/> when the window was placed; <see langword="false"/> when it keeps its default size and the center of the screen.</returns>
	public static bool Restore(Window window, WindowPlacement? saved, IReadOnlyList<ScreenDescriptor> screens)
	{
		if (saved is null)
			return false;

		// A size that the old IDE saved in pixels is turned into units at the scale of the monitor that the window opens on: an imported size has no position, so that is the primary monitor, whose
		// scale is the one that a window that is not placed yet has.
		saved = saved.WithSizeInUnits(VisualTreeHelper.GetDpi(window).DpiScaleX);

		if (WindowPlacementRules.Resolve(saved, screens, VisualTreeHelper.GetDpi(window).DpiScaleX, window.MinWidth, window.MinHeight) is not { } plan)
			return false;

		window.WindowStartupLocation = WindowStartupLocation.Manual;
		window.FitToScreens(plan.Bounds);

		// The move may have changed the scale of the window: the size is set again, in units, for the monitor that the window is on now, and the window is fitted a second time at that size.
		double scale = VisualTreeHelper.GetDpi(window).DpiScaleX;
		WindowBounds area = screens[Math.Clamp(plan.ScreenIndex, 0, screens.Count - 1)].WorkingArea;

		window.Width = Math.Clamp(saved.Width, window.MinWidth, Math.Max(window.MinWidth, area.Width / scale));
		window.Height = Math.Clamp(saved.Height, window.MinHeight, Math.Max(window.MinHeight, area.Height / scale));
		window.FitToScreens(window.GetBounds());

		if (saved.IsMaximized)
			window.WindowState = WindowState.Maximized;

		return true;
	}

	/// <summary>
	/// Starts noting the place of the window whenever it is asked to close, so that the last place before it closes for good is known (a minimized window keeps the place that was noted before).
	/// </summary>
	/// <param name="window">The window.</param>
	public void Follow(Window window)
		=> window.Closing += (_, _) => Note(window);

	/// <summary>
	/// Writes the place of the window to the settings, when one was noted.
	/// </summary>
	/// <param name="settings">The settings of the IDE.</param>
	public void Save(IIdeSettingsStore settings)
	{
		if (_latest is not { } placement)
			return;

		try
		{
			_ = settings.UpdateAsync(current => current with { MainWindow = placement }).GetAwaiter().GetResult();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The place of the main window could not be saved.");
		}
	}

	private void Note(Window window)
	{
		if (window.WindowState == WindowState.Minimized)
			return;

		try
		{
			_latest = WindowPlacement.Capture(window.GetBounds(), VisualTreeHelper.GetDpi(window).DpiScaleX, window.WindowState == WindowState.Maximized);
		}
		catch (InvalidOperationException exception)
		{
			s_logger.Warn(exception, "The place of the main window could not be read.");
		}
	}
}
