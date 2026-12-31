namespace TombIDE.Fixtures;

/// <summary>
/// The Tomb Editor project (<c>.prj2</c>) settings that a new level gets. Paths are relative to the project folder.
/// </summary>
/// <param name="LevelFormat">The level format that Tomb Editor compiles for (<c>TR1X</c>, not <c>TR1</c>).</param>
/// <param name="AggressiveTexturePacking">Whether textures are packed aggressively.</param>
/// <param name="TexturePadding">The padding around packed textures.</param>
/// <param name="TenLuaScriptFile">The Lua script of the level, with Tomb Editor variables.</param>
/// <param name="GameDirectory">The game folder.</param>
/// <param name="GameExecutable">The game executable.</param>
/// <param name="ScriptDirectory">The script folder.</param>
/// <param name="GameLevelFile">The level data file that the level compiles to.</param>
public sealed record LevelSetupExpectation(
	string LevelFormat,
	bool AggressiveTexturePacking,
	int TexturePadding,
	string TenLuaScriptFile,
	string GameDirectory,
	string GameExecutable,
	string ScriptDirectory,
	string GameLevelFile);
