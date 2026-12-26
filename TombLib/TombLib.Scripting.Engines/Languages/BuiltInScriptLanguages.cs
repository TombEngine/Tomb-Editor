using System.Collections.Generic;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Lua;
using TombLib.Scripting.TRX;

namespace TombLib.Scripting.Engines.Languages;

/// <summary>
/// The languages that ship with the application.
/// </summary>
public static class BuiltInScriptLanguages
{
	/// <summary>
	/// Creates one instance of every built-in language.
	/// </summary>
	/// <param name="irisScriptHost">
	/// The host of the IrisScript language (the dispatcher and the open buffers of the application), or <see langword="null"/> for a
	/// language that only reads options and writes scripts, which is all that reading an engine profile needs.
	/// </param>
	/// <param name="irisScriptLabels">The texts of the IrisScript language, or <see langword="null"/> for the English defaults.</param>
	/// <returns>The languages, in a fixed order: IrisScript, GameFlow, TRX, Lua.</returns>
	public static IReadOnlyList<IScriptLanguage> Create(IrisScriptLanguageHost? irisScriptHost = null, IrisScriptLabels? irisScriptLabels = null)
		=> [new IrisScriptLanguage(irisScriptHost, irisScriptLabels), new GameFlowLanguage(), new TrxLanguage(), new LuaLanguage()];
}
