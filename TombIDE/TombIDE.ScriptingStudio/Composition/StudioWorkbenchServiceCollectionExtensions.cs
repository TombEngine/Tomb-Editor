using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System;
using System.Linq;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Navigation;
using TombIDE.ScriptingStudio.StatusBar;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombIDE.ScriptingStudio.Workbench.Session;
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
		services.AddWorkbenchWpf();
		// The host registers the options before the slice (the settings slice takes its options the same way), because the key bindings file is read while the slice is composed.
		StudioWorkbenchOptions options = services
			.Where(static descriptor => descriptor.ServiceType == typeof(StudioWorkbenchOptions))
			.Select(static descriptor => descriptor.ImplementationInstance)
			.OfType<StudioWorkbenchOptions>()
			.FirstOrDefault() ?? throw new InvalidOperationException("Register the StudioWorkbenchOptions before the workbench slice: the host says where the files of the workbench are.");

		services.TryAddSingleton(options);
		// A host that has a quick pick and a history of its own registers its hosting before the slice; without one the studio stands alone.
		services.TryAddSingleton(StudioShellHosting.Standalone);
		services.AddWorkbenchKeyBindings(options.KeyBindingsFile, options.KeyBindingsStore is { } store ? _ => store(options.KeyBindingsFile) : null);
		services.AddWorkbenchPalette();
		services.AddScoped<ShellPaletteLink>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<ShellPaletteLink>());

		services.TryAddSingleton<ICommandTextProvider, StudioCommandText>();

		services.AddSingleton<NamedLayoutStore>();
		services.AddScoped<StatusBarService>();
		services.AddScoped<IStatusBarContributor, EditorStatusContributor>();
		services.AddScoped<IStatusBarContributor, StringTableStatusContributor>();
		services.AddScoped<IStatusBarContributor, EncodingStatusContributor>();
		services.AddScoped<IStatusBarContributor, LanguageStatusContributor>();
		services.AddScoped<StudioSurfaceHost>();
		services.AddScoped<StudioPaneCatalog>();
		services.AddScoped<StudioPaneHost>();
		services.AddScoped<IStudioPaneRegistry>(static provider => provider.GetRequiredService<StudioPaneHost>());
		services.AddScoped<StudioLayoutService>();
		services.AddScoped<EditorContextMenus>();
		services.AddScoped<IStudioEditorMenus>(static provider => provider.GetRequiredService<EditorContextMenus>());

		services.AddScoped<WorkbenchFactory>();

		// The steps run in this order: the named layouts are read, the commands of the scope are registered, the window is built, and last the
		// session of the project is restored (it needs the window) and, when the studio stops, saved.
		services.AddScoped<IStudioStartupStep, NamedLayoutLoadStep>();

		services.AddScoped<ViewCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<ViewCommands>());

		services.AddScoped<LayoutCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<LayoutCommands>());

		services.AddScoped<IStudioStartupStep, WorkbenchStartup>();

		// The pane toggles need the dock, so they register once the window is built.
		services.AddScoped<PaneCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<PaneCommands>());

		// A program without extensions gives the studio no panels, and the step does nothing.
		services.AddScoped<ExtensionPanes>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<ExtensionPanes>());
		services.AddScoped<IStudioStopStep>(static provider => provider.GetRequiredService<ExtensionPanes>());

		services.AddScoped<StudioParts>();
		services.AddScoped<PartCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<PartCommands>());

		services.AddScoped<SessionPersistence>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<SessionPersistence>());
		services.AddScoped<IStudioStopStep>(static provider => provider.GetRequiredService<SessionPersistence>());

		return services;
	}
}
