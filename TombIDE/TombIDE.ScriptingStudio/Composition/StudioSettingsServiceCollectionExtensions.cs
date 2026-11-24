using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.State;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The settings slice of the composition root: the registry, the user and project files, and the typed access of the project scope (plan T43).
/// </summary>
public static class StudioSettingsServiceCollectionExtensions
{
	/// <summary>
	/// Registers the settings registry (with the settings of the studio core), the user store, and per project scope the project store,
	/// <see cref="ISettings"/> and the step that reads the files when the studio is mounted.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// Needs the hosting and project state slices. The user file is <c>&lt;ProgramDir&gt;\Configs\ScriptingStudioSettings.json</c> unless a <see cref="StudioSettingsOptions"/> is
	/// registered first. Modules register their descriptors with <see cref="ISettingsRegistry"/> while they are bound.
	/// </remarks>
	public static IServiceCollection AddStudioSettings(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.TryAddSingleton(StudioSettingsOptions.Default);

		services.AddSingleton<ISettingsRegistry>(static _ =>
		{
			var registry = new SettingsRegistry();
			registry.Register(StudioSettings.All);
			registry.Register(EditorSettings.All);
			registry.Register(FindWidgetSettings.All);
			registry.Register(AgentSettings.All);

			return registry;
		});

		services.AddSingleton(static provider => new UserSettingsStore(
			provider.GetRequiredService<StudioSettingsOptions>().UserSettingsFile,
			provider.GetRequiredService<ILoggerFactory>().CreateLogger<UserSettingsStore>()));

		// The user scope is one store to the settings service; the settings of the Windows account go to their own file through it. An account with no file for them (no application data
		// folder) gets a store that holds nothing and refuses writes, so the settings stay off; they never fall back to the folder of the installation.
		services.AddSingleton(static provider => new AccountRoutedSettingsStore(
			provider.GetRequiredService<UserSettingsStore>(),
			provider.GetRequiredService<StudioSettingsOptions>().AccountSettingsFile is { } accountFile
				? new AccountSettingsStore(accountFile, provider.GetRequiredService<ILoggerFactory>().CreateLogger<AccountSettingsStore>())
				: new UnavailableSettingsStore(),
			AgentSettings.IsAgentSetting,
			provider.GetRequiredService<ILoggerFactory>().CreateLogger<AccountRoutedSettingsStore>()));

		services.AddScoped(static provider => new ProjectSettingsStore(
			provider.GetRequiredService<ProjectStateService>().SettingsFilePath,
			prepareWrite: null,
			provider.GetRequiredService<ILoggerFactory>().CreateLogger<ProjectSettingsStore>()));

		services.AddScoped(static provider => new SettingsService(
			provider.GetRequiredService<ISettingsRegistry>(),
			provider.GetRequiredService<AccountRoutedSettingsStore>(),
			provider.GetRequiredService<ProjectSettingsStore>(),
			provider.GetRequiredService<ILoggerFactory>().CreateLogger<SettingsService>(),
			post: provider.GetService<IUiDispatcher>() is { } dispatcher ? CreatePost(dispatcher) : null));

		services.AddScoped<ISettings>(static provider => provider.GetRequiredService<SettingsService>());
		services.AddScoped<IStudioStartupStep, SettingsLoadStep>();

		return services;
	}

	// A write or a reload can finish on a pool thread; the notifications reach every handler on the UI thread (phase 5 review #7), without a hop when they already are there.
	private static Action<Action> CreatePost(IUiDispatcher dispatcher)
		=> action =>
		{
			if (dispatcher.CheckAccess())
				action();
			else
				dispatcher.Post(action);
		};
}
