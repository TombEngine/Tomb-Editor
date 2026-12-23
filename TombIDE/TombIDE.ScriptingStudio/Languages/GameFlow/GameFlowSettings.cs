using System.Collections.Generic;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Languages.GameFlow;

/// <summary>
/// The settings of the GameFlow module, declared once; the module registers them while a GameFlow binding is active.
/// </summary>
/// <remarks>
/// GameFlow has no build on save: its compilers are external programs that run in their own console, which a save must not start, so the module declares no
/// <c>gameFlow.build.onSave</c> and the build on save service finds none for the language.
/// </remarks>
public static class GameFlowSettings
{
	/// <summary>
	/// Keeps the window of the GameFlow compiler open until the user closes it ("Show Logs After Build" of the old studio, which tied it to the pause of the compiler). On unless the user turns it off: the window is the only place that says why a build failed.
	/// </summary>
	public static SettingDescriptor<bool> PauseCompiler { get; } = new(
		"gameFlow.build.pauseCompiler",
		"GameFlow",
		defaultValue: true,
		new LocalizedText("~TombIDE.Settings.gameFlow.build.pauseCompiler.Title", "Keep the compiler window open after the build"),
		new LocalizedText("~TombIDE.Settings.gameFlow.build.pauseCompiler.Description", "The window of the GameFlow compiler waits for a key when it finishes, so its messages can be read."));

	/// <summary>
	/// Gets every setting of the module, in the order of its page.
	/// </summary>
	public static IReadOnlyList<SettingDescriptor> All { get; } = [PauseCompiler];
}
