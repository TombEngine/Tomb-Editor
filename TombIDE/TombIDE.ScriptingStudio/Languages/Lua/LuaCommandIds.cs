namespace TombIDE.ScriptingStudio.Languages.Lua;

/// <summary>
/// The ids of the commands of the Lua module, in the form <c>area.action</c>.
/// </summary>
public static class LuaCommandIds
{
	/// <summary>
	/// Restarts the Lua language server of every Lua binding whose server runs.
	/// </summary>
	public const string RestartServer = "lua.restartServer";
}
