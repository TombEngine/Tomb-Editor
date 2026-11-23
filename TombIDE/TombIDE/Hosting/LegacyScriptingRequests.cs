#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.Shared;
using TombIDE.Shared.SharedClasses;
using TombLib.Scripting.Integration;

namespace TombIDE.Hosting;

/// <summary>
/// The requests of ProjectMaster answered by the old studio: each is translated into the <c>IDE.ScriptEditor_*</c> event or message that the old
/// studio listens to (plan T27; "TombIDE's host adapter translates the old events"). It goes away with the old studio and the events.
/// </summary>
/// <param name="ide">The TombIDE instance.</param>
internal sealed class LegacyScriptingRequests(IDE ide) : IScriptingStudioRequests
{
	/// <inheritdoc/>
	public Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken = default)
		=> Task.FromResult(new LevelScriptStatus(ide.ScriptEditor_IsScriptDefined(levelName), ide.ScriptEditor_IsStringDefined(levelName)));

	/// <inheritdoc/>
	public Task RegisterLevelAsync(LevelRegistration level, CancellationToken cancellationToken = default)
	{
		// The old studio appends text that the project model generates; the new integrations generate it themselves (phase 6).
		ScriptGenerationResult? generated = ScriptGenerator.GenerateScripts(level.LevelName, level.DataFileName, ide.Project.GameVersion, level.AmbientSoundId, level.Horizon);

		if (generated is { HasOutput: true })
		{
			ide.ScriptEditor_AppendScript(generated);

			if (generated.HasContent)
				ide.ScriptEditor_AddNewLevelString(level.LevelName);
		}

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public Task RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken = default)
	{
		ide.ScriptEditor_RenameLevel(oldName, newName);

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public Task AddPluginEntryAsync(string pluginName, CancellationToken cancellationToken = default)
	{
		ide.ScriptEditor_AddNewPluginEntry(pluginName);

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public Task AddNgStringAsync(string text, CancellationToken cancellationToken = default)
	{
		ide.ScriptEditor_AddNewNGString(text);

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public Task PluginsChangedAsync(CancellationToken cancellationToken = default)
	{
		ide.ScriptEditor_ReloadSyntaxHighlighting();

		return Task.CompletedTask;
	}
}
