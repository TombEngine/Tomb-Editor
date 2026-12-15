using System.Collections.Generic;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Languages.Trx;

/// <summary>
/// The settings of the TRX module (plan T43), declared once; the module registers them while a TRX binding is active.
/// </summary>
public static class TrxSettings
{
	/// <summary>
	/// Closes a typed <c>{</c> or <c>[</c> with <c>},</c> or <c>],</c>, so the next entry of a list or an object needs no comma typed ("Auto add commas" of WinForms, on by default).
	/// </summary>
	public static SettingDescriptor<bool> AutoAddCommas { get; } = new(
		"trx.autoAddCommas",
		"TRX",
		defaultValue: true,
		new LocalizedText("~TombIDE.Settings.trx.autoAddCommas.Title", "Add a comma after a closed bracket"),
		new LocalizedText("~TombIDE.Settings.trx.autoAddCommas.Description", "Typing { or [ in a game flow file inserts the closing bracket followed by a comma, so the entries of a list need no comma typed."));

	/// <summary>
	/// Gets every setting of the module, in the order of its page.
	/// </summary>
	public static IReadOnlyList<SettingDescriptor> All { get; } = [AutoAddCommas];
}
