using Nickelony.Toolkit.KeyBindings;
using System.Collections.Generic;
using TombIDE.ScriptingStudio.Commands;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The keys of the classic WinForms TombIDE where the studio follows the standard of Visual Studio and VS Code instead (owner rule of 2026-11-23): a user who wants the old keys
/// takes this preset on the page of the shortcuts. It lists only the commands whose keys differ.
/// </summary>
internal static class KeyboardClassicPreset
{
	/// <summary>
	/// Gets the keys of the preset, by command.
	/// </summary>
	/// <param name="keys">The key bindings, which know the platform of the primary modifier.</param>
	/// <returns>The keys of each command that the preset changes.</returns>
	public static IReadOnlyDictionary<string, IReadOnlyList<KeyChord>> Create(WorkbenchKeyBindings keys)
	{
		_ = keys;

		return new Dictionary<string, IReadOnlyList<KeyChord>>
		{
			[StudioCommandIds.BuildRun] = [new KeyChord(new KeyStroke(KeyCode.F9, KeyModifiers.None))],
			[StudioCommandIds.EditToggleBookmark] = [new KeyChord(new KeyStroke(KeyCode.B, KeyModifiers.Control))],
			[StudioCommandIds.EditLookUpInCatalog] = [new KeyChord(new KeyStroke(KeyCode.F12, KeyModifiers.None))],
			[StudioCommandIds.EditGoToDefinition] = [],
			[StudioCommandIds.FileCloseAll] = [new KeyChord(new KeyStroke(KeyCode.W, KeyModifiers.Control | KeyModifiers.Shift))]
		};
	}
}
