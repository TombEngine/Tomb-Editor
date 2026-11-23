using System.Collections.Generic;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Languages.Lua;

/// <summary>
/// The settings of the Lua module (plan T35, T43), declared once; the module registers them while a Lua binding is active.
/// </summary>
/// <remarks>
/// The language server is configured by the <c>.luarc.json</c> of the project (T32), never by a setting of the studio, so the page holds only what is about the
/// studio's use of the server.
/// </remarks>
public static class LuaSettings
{
	/// <summary>
	/// Serves the Lua files with the Lua language server. Off, the files keep their highlighting, folding and editing behaviours and no server starts. It applies
	/// to a server that starts after the change, and to a running one when it is restarted.
	/// </summary>
	public static SettingDescriptor<bool> UseServer { get; } = new(
		"lua.server.enabled",
		"Lua",
		defaultValue: true,
		new LocalizedText("~TombIDE.Settings.lua.server.enabled.Title", "Use the Lua language server"),
		new LocalizedText("~TombIDE.Settings.lua.server.enabled.Description", "Completion, diagnostics, navigation and the other language features of Lua files come from the Lua language server. A change applies when the server restarts."));

	/// <summary>
	/// Gets every setting of the module, in the order of its page.
	/// </summary>
	public static IReadOnlyList<SettingDescriptor> All { get; } = [UseServer];
}
