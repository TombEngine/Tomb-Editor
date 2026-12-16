using System;

namespace TombIDE.Core.Engines;

/// <summary>
/// What a new level of an engine gets, and how the level scripts of the engine work.
/// </summary>
public sealed record LevelDefaults
{
	/// <summary>The default ambient sound id of a new level.</summary>
	public required int AmbientSoundId { get; init; }

	/// <summary>How a level is registered in the scripts of the engine.</summary>
	public required LevelScriptTarget ScriptTarget { get; init; }

	/// <summary>Which entries of the scripts a level rename changes.</summary>
	public required LevelRenameEntries RenameEntries { get; init; }

	/// <summary>The folder of the music and sound files, relative to the engine folder.</summary>
	public required string AudioFolder { get; init; }

	/// <summary>The texture packing that new levels need, or <see langword="null"/> for the defaults of the level editor.</summary>
	public TexturePacking? TexturePacking { get; init; }

	/// <summary>The default wad of a new level, relative to the project folder, or <see langword="null"/>.</summary>
	public string? DefaultWad { get; init; }

	/// <summary>The level editor setting of the Lua script of a level, with the variables of the level editor, or <see langword="null"/> for the default.</summary>
	public string? LuaScriptFile { get; init; }
}

/// <summary>
/// The texture packing of a new level.
/// </summary>
/// <param name="Aggressive">Whether textures are packed aggressively.</param>
/// <param name="Padding">The padding around packed textures.</param>
public sealed record TexturePacking(bool Aggressive, int Padding);

/// <summary>
/// How a level is registered in the scripts of an engine.
/// </summary>
public enum LevelScriptTarget
{
	/// <summary>A section in <c>Script.txt</c> and a language entry.</summary>
	ClassicScript,

	/// <summary>A Lua file of the level.</summary>
	LuaFile,

	/// <summary>An entry in a <c>gameflow.json5</c> file.</summary>
	GameflowFile
}

/// <summary>
/// The entries of the scripts that a level rename changes.
/// </summary>
[Flags]
public enum LevelRenameEntries
{
	/// <summary>The entry in the main script.</summary>
	Script = 1,

	/// <summary>The entry in the language file.</summary>
	Language = 2,

	/// <summary>Both entries.</summary>
	Both = Script | Language
}
