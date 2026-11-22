using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Building;

/// <summary>
/// Describes one build.
/// </summary>
/// <param name="Workspace">The workspace to build.</param>
/// <param name="Builder">The builder binding of the engine profile that this request runs.</param>
/// <param name="Trigger">Why the build runs.</param>
public sealed record ScriptBuildRequest(ScriptWorkspace Workspace, BuilderBinding Builder, ScriptBuildTrigger Trigger = ScriptBuildTrigger.Command);
