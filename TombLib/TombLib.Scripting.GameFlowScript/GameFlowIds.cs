using TombLib.Scripting.Building;
using TombLib.Scripting.Languages;

namespace TombLib.Scripting.GameFlowScript;

/// <summary>
/// The identifiers that engine profiles use to refer to GameFlow and its builders.
/// </summary>
public static class GameFlowIds
{
	/// <summary>
	/// The identifier of the GameFlow language.
	/// </summary>
	public static readonly ScriptLanguageId Language = new("gameFlow");

	/// <summary>
	/// The builder of TR2 scripts, which runs the classic GameFlow compiler for Tomb Raider 2.
	/// </summary>
	public static readonly ScriptBuilderId GameFlow2Builder = new("gameFlow2");

	/// <summary>
	/// The builder of TR3 scripts: the classic compiler for Tomb Raider 3, or the version 2 compiler of an engine from 2.0 on.
	/// </summary>
	public static readonly ScriptBuilderId GameFlow3Builder = new("gameFlow3");
}
