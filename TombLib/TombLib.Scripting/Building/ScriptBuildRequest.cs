using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Building;

/// <summary>
/// Describes one build.
/// </summary>
/// <remarks>
/// The request does not name the workspace: a builder is created for one <see cref="ScriptWorkspace"/> and keeps it, so a
/// request that carried the workspace again could disagree with the builder.
/// </remarks>
/// <param name="Builder">The builder binding of the engine profile that this request runs.</param>
/// <param name="Trigger">Why the build runs.</param>
/// <param name="SavedFilePath">
/// The full path of the file the user saved when <paramref name="Trigger"/> is <see cref="ScriptBuildTrigger.Save"/>, so a
/// builder that only needs to know what changed can tell; <see langword="null"/> for a build the user ran.
/// </param>
public sealed record ScriptBuildRequest(
	BuilderBinding Builder,
	ScriptBuildTrigger Trigger = ScriptBuildTrigger.Command,
	string? SavedFilePath = null);
