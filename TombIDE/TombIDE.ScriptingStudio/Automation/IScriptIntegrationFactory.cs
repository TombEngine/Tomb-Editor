using TombLib.Scripting;
using TombLib.Scripting.Integration;

namespace TombIDE.ScriptingStudio.Automation;

/// <summary>
/// Creates the script integration of one engine for a workspace (plan T33, T34).
/// </summary>
/// <remarks>
/// A module registers one as a scoped service. The request router picks the factory whose <see cref="Id"/> is the
/// <see cref="TombLib.Scripting.Profiles.ScriptEngineProfile.IntegrationId"/> of the profile of the workspace.
/// </remarks>
public interface IScriptIntegrationFactory
{
	/// <summary>
	/// Gets the identifier of the integration that this factory creates.
	/// </summary>
	ScriptIntegrationId Id { get; }

	/// <summary>
	/// Creates the integration for a workspace.
	/// </summary>
	/// <param name="workspace">The workspace of the opened project.</param>
	/// <returns>The integration; it may also implement <see cref="ITrngScriptIntegration"/> or another optional request interface.</returns>
	IEngineScriptIntegration Create(ScriptWorkspace workspace);
}
