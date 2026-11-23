using TombIDE.Shared.NewStructure;
using TombLib.Scripting.Integration;

namespace TombIDE.ProjectMaster.Services.Level.Setup;

/// <summary>
/// Result of a level setup operation.
/// </summary>
public sealed record LevelSetupResult
{
	/// <summary>
	/// The created level project. Null if creation failed.
	/// </summary>
	public ILevelProject? CreatedLevel { get; init; }

	/// <summary>
	/// How to register the level in the scripts, if requested. The studio generates the script entry and the language string from it.
	/// </summary>
	public LevelRegistration? Registration { get; init; }

	/// <summary>
	/// Indicates whether the operation was successful.
	/// </summary>
	public bool Success => CreatedLevel is not null;
}
