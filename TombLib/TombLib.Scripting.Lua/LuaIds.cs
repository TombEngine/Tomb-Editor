using TombLib.Scripting.Languages;

namespace TombLib.Scripting.Lua;

/// <summary>
/// The identifier that engine profiles use to refer to the Lua language.
/// </summary>
public static class LuaIds
{
	/// <summary>
	/// The identifier of the Lua language.
	/// </summary>
	public static readonly ScriptLanguageId Language = new("lua");
}
