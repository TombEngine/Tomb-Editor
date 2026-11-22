using System.Collections.Generic;

namespace TombLib.Scripting.Integration;

/// <summary>
/// Describes a level to register in the scripts of an engine, as the "Generate script section" option needs it.
/// </summary>
/// <param name="LevelName">The name of the level.</param>
/// <param name="DataFileName">The name of the level data file.</param>
/// <param name="AmbientSoundId">The identifier of the ambient sound of the level.</param>
/// <param name="Horizon">Whether the level has a horizon.</param>
/// <param name="Extras">Engine-specific values, or <see langword="null"/> when there are none.</param>
public sealed record LevelRegistration(
	string LevelName,
	string DataFileName,
	int AmbientSoundId,
	bool Horizon,
	IReadOnlyDictionary<string, string>? Extras = null);
