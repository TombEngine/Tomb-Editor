using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.State;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The settings slice of the composition root: the registry, the user and project files, and the typed access of the project scope.
/// </summary>
public static class StudioSettingsServiceCollectionExtensions
{
	/// <summary>
	/// Registers the settings registry (with the settings of the studio core), the user store, the agent settings of the suite, and per project scope the project store,
	/// <see cref="ISettings"/> and the step that reads the files when the studio is mounted.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// Needs the hosting and project state slices. The host registers the <see cref="StudioSettingsOptions"/> (the user file and the agent settings of the suite) before this slice. Modules register
	/// their descriptors with <see cref="ISettingsRegistry"/> while they are bound.
	/// </remarks>
	public static IServiceCollection AddStudioSettings(this IServiceCollection services)
	{
		services.AddSingleton<ISettingsRegistry>(static _ =>
		{
			var registry = new SettingsRegistry();
			registry.Register(StudioSettings.All);
			registry.Register(EditorSettings.All);
			registry.Register(FindWidgetSettings.All);

			return registry;
		});

		services.AddSingleton(static provider => new UserSettingsStore(
			provider.GetRequiredService<StudioSettingsOptions>().UserSettingsFile,
			provider.GetRequiredService<ILoggerFactory>().CreateLogger<UserSettingsStore>()));

		// The agent settings of the suite: one store over the file of the Windows account, which the other tools of the suite write too. It is read when it is first needed.
		services.AddSingleton(static provider =>
		{
			var store = new SuiteAgentSettingsStore(
				provider.GetRequiredService<StudioSettingsOptions>().AgentSettingsFile,
				provider.GetRequiredService<ILoggerFactory>().CreateLogger<SuiteAgentSettingsStore>());

			store.Load();

			return store;
		});

		services.AddScoped(static provider => new ProjectSettingsStore(
			provider.GetRequiredService<ProjectStateService>().SettingsFilePath,
			prepareWrite: null,
			provider.GetRequiredService<ILoggerFactory>().CreateLogger<ProjectSettingsStore>()));

		services.AddScoped(static provider => new SettingsService(
			provider.GetRequiredService<ISettingsRegistry>(),
			provider.GetRequiredService<UserSettingsStore>(),
			provider.GetRequiredService<ProjectSettingsStore>(),
			provider.GetRequiredService<ILoggerFactory>().CreateLogger<SettingsService>(),
			post: provider.GetService<IUiDispatcher>() is { } dispatcher ? CreatePost(dispatcher) : null));

		services.AddScoped<ISettings>(static provider => provider.GetRequiredService<SettingsService>());
		services.AddScoped<IStudioStartupStep, SettingsLoadStep>();

		return services;
	}

	// A write or a reload can finish on a pool thread; the notifications reach every handler on the UI thread, without a hop when they already are there.
	private static Action<Action> CreatePost(IUiDispatcher dispatcher)
		=> action =>
		{
			if (dispatcher.CheckAccess())
				action();
			else
				dispatcher.Post(action);
		};
}
