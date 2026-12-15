namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// Where the last build of a level is, as the end of its row shows it (design V10): nothing yet, waiting in the queue, running with its percentage, done, or failed.
/// </summary>
public enum LevelBuildState
{
	/// <summary>The level was not built since the project opened.</summary>
	None,

	/// <summary>The level waits for a build that is running.</summary>
	Queued,

	/// <summary>The level is being built.</summary>
	Running,

	/// <summary>The last build of the level succeeded.</summary>
	Succeeded,

	/// <summary>The last build of the level failed.</summary>
	Failed
}
