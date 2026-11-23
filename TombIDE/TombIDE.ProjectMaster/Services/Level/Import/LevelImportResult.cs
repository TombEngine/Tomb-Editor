using TombIDE.Shared.NewStructure;
using TombLib.Scripting.Integration;

namespace TombIDE.ProjectMaster.Services.Level.Import;

/// <summary>
/// Result of a level import operation.
/// </summary>
public sealed record LevelImportResult
{
	/// <summary>
	/// The imported level project. Null if import failed.
	/// </summary>
	public ILevelProject? ImportedLevel { get; init; }

	/// <summary>
	/// How to register the level in the scripts, if requested.
	/// </summary>
	public LevelRegistration? Registration { get; init; }

	/// <summary>
	/// Indicates whether the operation was successful.
	/// </summary>
	public bool Success => ImportedLevel is not null;
}
