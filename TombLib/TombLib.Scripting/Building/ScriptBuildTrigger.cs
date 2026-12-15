namespace TombLib.Scripting.Building;

/// <summary>
/// Says why a build runs.
/// </summary>
public enum ScriptBuildTrigger
{
	/// <summary>
	/// The user ran the Build command.
	/// </summary>
	Command,

	/// <summary>
	/// The user saved a file that a builder's triggers match (build on save).
	/// </summary>
	Save
}
