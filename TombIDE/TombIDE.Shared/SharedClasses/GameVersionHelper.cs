using TombIDE.Shared.NewStructure;
using TombLib.LevelData;

namespace TombIDE.Shared.SharedClasses;

/// <summary>
/// Provides helper methods for querying game-version-specific capabilities and defaults.
/// </summary>
public static class GameVersionHelper
{
	/// <summary>
	/// Gets the default ambient sound ID for the given project's game version.
	/// </summary>
	/// <param name="project">The target game project.</param>
	/// <returns>The default ambient sound ID for the project's game version, or 0 if the game version is unrecognized.</returns>
	public static int GetDefaultAmbientSoundId(IGameProject project) => project.GameVersion switch
	{
		TRVersion.Game.TR2 => 33,
		TRVersion.Game.TR3 => 28,

		// The first music track of the level of the template of the engine (the TRX gameflow.json5 presets). TombIDE has no project of the original
		// Tomb Raider 1: a TR1 project is a TR1X one (TR1XGameProject reports TR1).
		TRVersion.Game.TR1 or TRVersion.Game.TR1X => 57,
		TRVersion.Game.TR2X => 29,
		TRVersion.Game.TR3X => 34,

		TRVersion.Game.TR4
		or TRVersion.Game.TRNG
		or TRVersion.Game.TombEngine => 110,

		_ => 0
	};

	/// <summary>
	/// Determines whether automatic script generation is supported for the target project.
	/// </summary>
	/// <param name="project">The target game project.</param>
	/// <remarks>The original Tomb Raider 1 has no script. The TRX games (TR1X, TR2X, TR3X) register the level in <c>gameflow.json5</c> (plan T41).</remarks>
	/// <returns><see langword="true"/> if script generation is supported; otherwise, <see langword="false"/>.</returns>
	public static bool IsScriptGenerationSupported(IGameProject project)
		=> project.GameVersion is not TRVersion.Game.TR1 || IsTrxProject(project);

	/// <summary>
	/// Determines whether the project runs on one of the TRX engines (TR1X, TR2X, TR3X), which keep their levels in <c>gameflow.json5</c>.
	/// </summary>
	/// <param name="project">The target game project.</param>
	/// <remarks>A TR1X project reports the game version <see cref="TRVersion.Game.TR1"/>, so the project type decides for it, not the version alone.</remarks>
	/// <returns><see langword="true"/> if the project is a TRX project; otherwise, <see langword="false"/>.</returns>
	public static bool IsTrxProject(IGameProject project)
		=> project is TR1XGameProject || project.GameVersion is TRVersion.Game.TR1X or TRVersion.Game.TR2X or TRVersion.Game.TR3X;

	/// <summary>
	/// Determines whether the horizon setting is available for the target project.
	/// </summary>
	/// <param name="project">The target game project.</param>
	/// <returns><see langword="true"/> if the horizon setting is available; otherwise, <see langword="false"/>.</returns>
	public static bool IsHorizonSettingAvailable(IGameProject project)
		=> project.GameVersion is TRVersion.Game.TR4 or TRVersion.Game.TRNG or TRVersion.Game.TombEngine;
}
