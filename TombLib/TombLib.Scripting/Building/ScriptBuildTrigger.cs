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
	Save,

	/// <summary>
	/// An agent asked for the build and waits for its end, so no builder waits for the user.
	/// </summary>
	Agent
}
