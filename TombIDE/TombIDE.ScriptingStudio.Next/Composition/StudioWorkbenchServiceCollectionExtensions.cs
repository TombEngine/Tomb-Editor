using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System;
using System.Linq;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Surfaces;
using TombLib.Workbench.Wpf.DependencyInjection;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The workbench slice of the composition root: the window with its menu row, toolbar row, docking and status bar, and the workbench services
/// it uses (key bindings, command surface, palette, message boxes).
/// </summary>
public static class StudioWorkbenchServiceCollectionExtensions
{
	/// <summary>
	/// Registers the WPF half of the workbench, the key bindings and the palette, the command texts, and per project scope the window
	/// with the startup steps that register its commands and build it.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// <para>
	/// Needs the commands, hosting, settings and documents slices. The startup steps run in registration order, so this slice is composed last:
	/// the window is built after the settings are read and the commands of the scope are registered. The slices that come later add their
	/// <c>IKeyBindingContributor</c> before the key bindings are created (the first resolve of the factory fixes the key catalog).
	/// </para>
	/// </remarks>
	public static IServiceCollection AddStudioWorkbench(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddWorkbenchWpf();
		// The options can be registered before the slice (the settings do the same), so a test or a host moves the files.
		StudioWorkbenchOptions options = services
			.Where(static descriptor => descriptor.ServiceType == typeof(StudioWorkbenchOptions))
			.Select(static descriptor => descriptor.ImplementationInstance)
			.OfType<StudioWorkbenchOptions>()
			.FirstOrDefault() ?? StudioWorkbenchOptions.Default;

		services.TryAddSingleton(options);
		services.AddWorkbenchKeyBindings(options.KeyBindingsFile);
		services.AddWorkbenchPalette();

		services.TryAddSingleton<ICommandTextProvider, StudioCommandText>();

		services.AddScoped<WorkbenchFactory>();

		services.AddScoped<ViewCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<ViewCommands>());
		services.AddScoped<IStudioStartupStep, WorkbenchStartup>();

		return services;
	}
}
