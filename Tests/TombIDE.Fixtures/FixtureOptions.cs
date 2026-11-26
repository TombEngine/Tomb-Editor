namespace TombIDE.Fixtures;

/// <summary>
/// The layout choices of a generated fixture project. The defaults are what a new project of the current TombIDE looks like.
/// </summary>
public sealed record FixtureOptions
{
	/// <summary>
	/// A project with no <c>Engine</c> folder and no launcher: the engine files lie in the project folder (the "legacy project structure" of plan section 2).
	/// </summary>
	public bool LegacyStructure { get; init; }

	/// <summary>
	/// The engine executable has the name of an older release (<c>Tomb1Main.exe</c>, <c>TR2X.exe</c> or <c>TR3X.exe</c>). Only the TRX engines have one.
	/// </summary>
	public bool LegacyExecutableName { get; init; }

	/// <summary>
	/// A Tomb Engine project without the <c>Bin</c> folder (<c>Engine/TombEngine.exe</c>).
	/// </summary>
	public bool TenWithoutBin { get; init; }

	/// <summary>
	/// The script files of a classic engine are in a folder of this name instead of <c>Script</c>, in the project folder.
	/// </summary>
	public string? CustomScriptFolder { get; init; }

	/// <summary>
	/// The name of the folder that holds the levels (<c>Levels</c> or <c>maps</c>).
	/// </summary>
	public string LevelsFolderName { get; init; } = "Levels";

	/// <summary>
	/// Adds a level whose folder is outside of the project folder and is only listed in the project file.
	/// </summary>
	public bool WithExternalLevel { get; init; } = true;
}
