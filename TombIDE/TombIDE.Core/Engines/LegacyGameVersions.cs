using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace TombIDE.Core.Engines;

/// <summary>
/// The engine ids of the <c>GameVersion</c> values that a V1 <c>.trproj</c> stores. Reading a V1 project maps the value in this one place.
/// </summary>
public static class LegacyGameVersions
{
	// TombIDE only ever created projects of the TR1X engine for TR1, so the V1 value TR1 is the tr1x engine, whatever executable the project has.
	private static readonly Dictionary<string, string> s_engineIds = new(StringComparer.Ordinal)
	{
		["TombEngine"] = EngineIds.Ten,
		["TR4"] = EngineIds.Trle,
		["TRNG"] = EngineIds.Trng,
		["TRNGCE"] = EngineIds.Trngce,
		["TR1"] = EngineIds.Tr1x,
		["TR2X"] = EngineIds.Tr2x,
		["TR3X"] = EngineIds.Tr3x,
		["TR2"] = EngineIds.Tr2Main,
		["TR3"] = EngineIds.Tomb3
	};

	/// <summary>The <c>GameVersion</c> values that a V1 project can have.</summary>
	public static IReadOnlyCollection<string> Values => s_engineIds.Keys;

	/// <summary>
	/// Maps the <c>GameVersion</c> value of a V1 project to an engine id.
	/// </summary>
	/// <param name="gameVersion">The value, as the V1 file has it (<c>TR1</c>, <c>TombEngine</c>).</param>
	/// <param name="engine">The id of the engine, when the value is known.</param>
	/// <returns><see langword="true"/> when the value is one that a V1 project can have.</returns>
	public static bool TryGetEngineId(string? gameVersion, [NotNullWhen(true)] out string? engine)
	{
		if (gameVersion is null)
		{
			engine = null;
			return false;
		}

		return s_engineIds.TryGetValue(gameVersion.Trim(), out engine);
	}
}
