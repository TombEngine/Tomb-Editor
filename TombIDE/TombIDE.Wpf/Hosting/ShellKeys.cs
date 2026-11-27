using Microsoft.Extensions.DependencyInjection;
using NLog;
using System;
using System.Threading.Tasks;
using System.Windows;
using TombIDE.Wpf.Studio;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Input;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// Brings the keyboard shortcuts of the shell to life ([SHELL-HOTKEYS]): the key bindings of the workbench are loaded (with the overrides of the user), the registry of the shortcuts follows
/// them, and the router sends the key presses of the window to them.
/// </summary>
public static class ShellKeys
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Loads the key bindings and attaches them to the window. Without the bindings the shortcuts are only the defaults on display; a failure is logged and the IDE works with its buttons.
	/// </summary>
	/// <param name="provider">The services.</param>
	/// <param name="window">The window whose key presses are routed.</param>
	/// <returns>A task that ends when the shortcuts work.</returns>
	public static async Task StartAsync(IServiceProvider provider, Window window)
	{
		try
		{
			WorkbenchKeyBindings keys = await provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

			provider.GetRequiredService<WpfShortcutBindings>().Attach(keys);

			var router = new WorkbenchKeyRouter(keys);
			IDisposable attachment = router.Attach(window);

			// While the focus is in a Scripting Studio the studio has the keys first; Launch Game and the project switcher take what it lets through.
			IDisposable? fallThrough = provider.GetService<StudioFocus>() is { } studioFocus ? StudioKeyFallThrough.Attach(window, keys, studioFocus) : null;

			window.Closed += (_, _) =>
			{
				fallThrough?.Dispose();
				attachment.Dispose();
				router.Dispose();
			};
		}
		catch (Exception exception)
		{
			s_logger.Error(exception, "The keyboard shortcuts could not be started.");
		}
	}
}
