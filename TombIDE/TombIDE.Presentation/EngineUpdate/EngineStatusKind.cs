namespace TombIDE.Presentation.EngineUpdate;

/// <summary>
/// Where the engine of a project stands, as the engine item of the status bar and the notice of the Level Manager show it (design V09).
/// </summary>
public enum EngineStatusKind
{
	/// <summary>The status was not read yet.</summary>
	Unknown,

	/// <summary>The engine has no version check (TRLE, or an engine that the IDE cannot update): the item names the engine only.</summary>
	NotChecked,

	/// <summary>The installed version is the version of the latest package.</summary>
	Latest,

	/// <summary>A newer package is there and the project can be updated (the update can still be blocked by the game that runs).</summary>
	UpdateAvailable,

	/// <summary>The installed version is too old to be updated automatically, or the next release needs a manual migration.</summary>
	ManualUpdate,

	/// <summary>The installed version is newer than the latest package that this TombIDE has.</summary>
	NewerThanIde,

	/// <summary>The IDE has no package of the engine, or the version of the package cannot be read.</summary>
	PackageUnavailable
}

/// <summary>
/// The tone of the state that the engine item shows after the version.
/// </summary>
public enum EngineItemTone
{
	/// <summary>No state is shown.</summary>
	None,

	/// <summary>The engine is up to date (a tick).</summary>
	Good,

	/// <summary>The engine needs the user (the warning icon).</summary>
	Warning
}
