namespace TombIDE.Core.Engines;

/// <summary>
/// Which kind of project layout an engine has. It groups engines that share a script layout and a level script style; consumers still ask the
/// <see cref="EngineDefinition"/> what an engine supports instead of deciding on the family.
/// </summary>
public enum EngineFamily
{
	/// <summary>The Lua based engine: <c>Gameflow.lua</c> and <c>Strings.lua</c>.</summary>
	TombEngine,

	/// <summary>The engines that keep their levels in <c>gameflow.json5</c> files below a fixed <c>cfg</c> folder.</summary>
	Trx,

	/// <summary>The engines with a <c>Script.txt</c> and a language file per language in a script folder that the user chooses.</summary>
	Classic
}
