#nullable enable

using Microsoft.Extensions.DependencyInjection;
using NLog;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting.Integration;

namespace TombIDE.Hosting;

/// <summary>
/// The requests of ProjectMaster, forwarded to the studio of the opened project (plan T27, T40). ProjectMaster resolves this one object from the
/// service locator; <c>FormMain</c> attaches the requests of its studio when it creates it and detaches them when the studio stops.
/// </summary>
/// <remarks>
/// A request that arrives while no studio is attached (before the project opens, after the studio stopped) changes nothing and is logged, and
/// a status request answers that nothing is defined, as the old <c>IDE</c> did when nobody listened.
/// </remarks>
internal sealed class StudioRequestRelay : IScriptingStudioRequests
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private IScriptingStudioRequests? _target;

	/// <summary>
	/// Sets the studio that answers the requests.
	/// </summary>
	/// <param name="target">The requests of the studio, or <see langword="null"/> to detach.</param>
	public void Attach(IScriptingStudioRequests? target)
		=> _target = target;

	/// <inheritdoc/>
	public Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken = default)
		=> _target?.GetLevelStatusAsync(levelName, cancellationToken) ?? Task.FromResult(new LevelScriptStatus(false, false));

	/// <inheritdoc/>
	public Task RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken = default)
		=> Forward(static (target, state, token) => target.RegisterLevelAsync(state, token), level, cancellationToken, "register the level '" + level.LevelName + "'");

	/// <inheritdoc/>
	public Task RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken = default)
		=> Forward(static (target, state, token) => target.RenameLevelAsync(state.OldName, state.NewName, token), (OldName: oldName, NewName: newName), cancellationToken, $"rename the level '{oldName}'");

	/// <inheritdoc/>
	public Task AddPluginEntryAsync(string pluginName, CancellationToken cancellationToken = default)
		=> Forward(static (target, state, token) => target.AddPluginEntryAsync(state, token), pluginName, cancellationToken, "add the plugin entry '" + pluginName + "'");

	/// <inheritdoc/>
	public Task AddNgStringAsync(string text, CancellationToken cancellationToken = default)
		=> Forward(static (target, state, token) => target.AddNgStringAsync(state, token), text, cancellationToken, "add the string '" + text + "'");

	/// <inheritdoc/>
	public Task PluginsChangedAsync(CancellationToken cancellationToken = default)
		=> Forward(static (target, _, token) => target.PluginsChangedAsync(token), 0, cancellationToken, "refresh the plugins");

	/// <inheritdoc/>
	public Task<bool> ChangeTextAsync(string file, Func<string, IReadOnlyList<ScriptTextChange>?> compute, string description, CancellationToken cancellationToken = default)
		=> _target?.ChangeTextAsync(file, compute, description, cancellationToken) ?? Task.FromResult(false);

	/// <inheritdoc/>
	public Task<bool> OpenAtAsync(string file, int line, int column, CancellationToken cancellationToken = default)
		=> _target?.OpenAtAsync(file, line, column, cancellationToken) ?? Task.FromResult(false);

	/// <inheritdoc/>
	public Task<bool> HasUnsavedChangesAsync(string file, CancellationToken cancellationToken = default)
		=> _target?.HasUnsavedChangesAsync(file, cancellationToken) ?? Task.FromResult(false);

	private Task Forward<TState>(Func<IScriptingStudioRequests, TState, CancellationToken, Task> request, TState state, CancellationToken cancellationToken, string action)
	{
		IScriptingStudioRequests? target = _target;

		if (target is null)
		{
			s_logger.Warn("Cannot {0}: no Scripting Studio is attached.", action);

			return Task.CompletedTask;
		}

		return request(target, state, cancellationToken);
	}
}

/// <summary>
/// Registers the relay for ProjectMaster.
/// </summary>
internal static class StudioRequestRelayServiceCollectionExtensions
{
	/// <summary>
	/// Registers <see cref="StudioRequestRelay"/> as a singleton and as the <see cref="IScriptingStudioRequests"/> that ProjectMaster resolves.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	public static IServiceCollection AddStudioRequestRelay(this IServiceCollection services)
	{
		services.AddSingleton<StudioRequestRelay>();
		services.AddSingleton<IScriptingStudioRequests>(static provider => provider.GetRequiredService<StudioRequestRelay>());

		return services;
	}
}
