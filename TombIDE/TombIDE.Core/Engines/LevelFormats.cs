using System;
using TombLib.LevelData;

namespace TombIDE.Core.Engines;

/// <summary>
/// The level format that the level editor compiles for, as the <c>.prj2</c> files of the levels of a project say it. The format is the one thing that the level editor needs to know
/// about the engine, and the <see cref="EngineDefinition.LevelFormat"/> of every engine names a value of it.
/// </summary>
public static class LevelFormats
{
	/// <summary>
	/// Gets the game version of the level editor that an engine compiles for.
	/// </summary>
	/// <param name="engine">The engine.</param>
	/// <returns>The game version (<c>TR1X</c> for the engine that the legacy IDE called <c>TR1</c>).</returns>
	public static TRVersion.Game GameOf(EngineDefinition engine)
		=> Enum.Parse<TRVersion.Game>(engine.LevelFormat);

	/// <summary>
	/// Sets the game version of the settings of a level to the one of an engine.
	/// </summary>
	/// <param name="settings">The settings of the level.</param>
	/// <param name="engine">The engine.</param>
	public static void Apply(LevelSettings settings, EngineDefinition engine)
		=> settings.GameVersion = GameOf(engine);

	/// <summary>
	/// Tells whether the settings of a level have the game version of an engine.
	/// </summary>
	/// <param name="settings">The settings of the level.</param>
	/// <param name="engine">The engine.</param>
	/// <returns><see langword="true"/> when the level compiles for the engine.</returns>
	public static bool Matches(LevelSettings settings, EngineDefinition engine)
		=> settings.GameVersion == GameOf(engine);
}
