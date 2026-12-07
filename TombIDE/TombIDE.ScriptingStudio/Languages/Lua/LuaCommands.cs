using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Languages.Lua;

/// <summary>
/// The commands of the Lua module (plan phase 6): restart the language server.
/// </summary>
/// <remarks>
/// <para>
/// A restart ends the feature set of every Lua binding whose server runs, and creates it again, so the new server reads the <c>.luarc.json</c> and the setting that
/// turns the server on or off again, and gives the open Lua files the new providers. A binding whose server never started has nothing to restart.
/// </para>
/// </remarks>
internal sealed class LuaCommands(IReadOnlyList<ActiveBinding> bindings, DocumentSession documents, ILocalizationService localization, ILogger<LuaCommands> logger)
{
	private const string OptionsMenu = "Options";

	/// <summary>
	/// Creates the command descriptors.
	/// </summary>
	/// <returns>The commands, in menu order.</returns>
	public IEnumerable<CommandDescriptor> Create()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(LuaCommandIds.RestartServer, CommandKind.Action, (_, cancellationToken) => RestartAsync(cancellationToken))
			.WithMenuPlacement(OptionsMenu, beginsGroup: true)
			.WithIcon("Actions/refresh")
			.WithAvailability(() => bindings.Any(static binding => binding.HasFeatures) ? null : localization["~TombIDE.Lua.NoServerRunning"]);
	}

	private async Task RestartAsync(CancellationToken cancellationToken)
	{
		foreach (ActiveBinding binding in bindings.Where(static binding => binding.HasFeatures))
		{
			cancellationToken.ThrowIfCancellationRequested();

			try
			{
				await binding.RecreateFeaturesAsync().ConfigureAwait(true);
				documents.RebindViews(binding);
			}
			catch (Exception exception) when (exception is not (OutOfMemoryException or OperationCanceledException))
			{
				// A server that does not come back is reported by its own watcher; the command ends and the other bindings are still restarted.
				logger.LogWarning(exception, "The Lua server of {Binding} could not be restarted.", binding.Key);
			}
		}
	}
}
