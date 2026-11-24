namespace TombIDE.ScriptingStudio.Languages.Lua;

/// <summary>
/// The ids of the commands of the Lua module (plan T4: <c>area.action</c>).
/// </summary>
public static class LuaCommandIds
{
	/// <summary>
	/// Restarts the Lua language server of every Lua binding whose server runs.
	/// </summary>
	public const string RestartServer = "lua.restartServer";

	/// <summary>
	/// Opens the page about Lua programming of the TombEngine wiki (the Help entry of WinForms).
	/// </summary>
	public const string OpenBasics = "lua.openBasics";
}
