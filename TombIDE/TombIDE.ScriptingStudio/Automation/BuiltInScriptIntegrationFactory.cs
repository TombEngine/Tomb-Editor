using Microsoft.Extensions.Logging;
using TombLib.Scripting;
using TombLib.Scripting.Engines.Integration;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;

namespace TombIDE.ScriptingStudio.Automation;

/// <summary>
/// Creates a built-in engine script integration of <c>TombLib.Scripting.Engines</c> for the workspace of the project, over the documents of the studio.
/// </summary>
/// <param name="id">The id of the integration.</param>
/// <param name="snapshots">The current text of the project files: the open buffers of the editors, and the files that are closed.</param>
/// <param name="loggers">The logger factory of the integrations that warn.</param>
internal sealed class BuiltInScriptIntegrationFactory(ScriptIntegrationId id, IDocumentSnapshotSource snapshots, ILoggerFactory? loggers = null) : IScriptIntegrationFactory
{
	/// <inheritdoc/>
	public ScriptIntegrationId Id => id;

	/// <inheritdoc/>
	public IEngineScriptIntegration Create(ScriptWorkspace workspace)
		=> ScriptIntegrationRegistry.Create(id, workspace, snapshots, loggers)
			?? throw new System.InvalidOperationException($"There is no built-in script integration '{id}'.");
}
