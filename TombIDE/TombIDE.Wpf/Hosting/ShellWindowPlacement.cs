using Nickelony.Toolkit.Windowing;
using Nickelony.Toolkit.Windowing.Wpf;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using TombIDE.Core.Settings;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// Remembers the size, the position and the maximized state of the main window between two runs (<see cref="IdeSettings.MainWindow"/>). The place is used again only when a screen that
/// exists now shows enough of it (<see cref="WindowPlacementRules"/>); otherwise the window opens at its default size, centered.
/// </summary>
public sealed class ShellWindowPlacement
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private WindowPlacement? _latest;

	/// <summary>
	/// Gets the placement that the last close of the window had, or <see langword="null"/> when the window did not close yet.
	/// </summary>
	public WindowPlacement? Latest => _latest;

	/// <summary>
	/// Moves and sizes a window that is not shown yet to the place that it had, when that place can be used.
	/// </summary>
	/// <param name="window">The window.</param>
	/// <param name="saved">The saved placement, or <see langword="null"/>.</param>
	/// <param name="screens">The screens that exist now.</param>
	/// <returns><see langword="true"/> when the window was placed; <see langword="false"/> when it keeps its default size and the center of the screen.</returns>
	public static bool Restore(Window window, WindowPlacement? saved, IReadOnlyList<ScreenDescriptor> screens)
	{
		if (saved is null || WindowPlacementRules.Resolve(saved, screens) is not { } bounds)
			return false;

		window.WindowStartupLocation = WindowStartupLocation.Manual;
		window.FitToScreens(bounds);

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
			WindowBounds bounds = window.GetBounds();

			_latest = new WindowPlacement(bounds.X, bounds.Y, bounds.Width, bounds.Height, window.WindowState == WindowState.Maximized);
		}
		catch (InvalidOperationException exception)
		{
			s_logger.Warn(exception, "The place of the main window could not be read.");
		}
	}
}
