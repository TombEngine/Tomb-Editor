using Microsoft.Extensions.DependencyInjection;
using NLog;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using TombIDE.Studio;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.Input;

namespace TombIDE.Hosting;

/// <summary>
/// Brings the keyboard shortcuts of the shell to life: the key bindings of the workbench are loaded (with the overrides of the user), the registry of the shortcuts follows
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

			provider.GetRequiredService<ShortcutTexts>().Attach(keys);

			var studioFocus = provider.GetService<StudioFocus>();
			bool hasExtensionCommands = provider.GetRequiredService<ExtensionCommands>().All.Any();
			var router = new WorkbenchKeyRouter(keys, gate: hasExtensionCommands && studioFocus is not null ? new StudioKeyGate(studioFocus) : null);
			IDisposable attachment = router.Attach(window);

			// While the focus is in a Scripting Studio the studio has the keys first; Launch Game, the project switcher and the commands of extensions take what it lets through.
			IDisposable? fallThrough = studioFocus is not null ? StudioKeyFallThrough.Attach(window, keys, studioFocus) : null;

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
