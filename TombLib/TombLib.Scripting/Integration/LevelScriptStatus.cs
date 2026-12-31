namespace TombLib.Scripting.Integration;

/// <summary>
/// Says what the scripts of an engine already contain about one level.
/// </summary>
/// <param name="ScriptEntryDefined">Whether the level has an entry in the engine script.</param>
/// <param name="StringDefined">Whether the level name has an entry in the engine language strings.</param>
public sealed record LevelScriptStatus(bool ScriptEntryDefined, bool StringDefined);
