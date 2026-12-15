using Nickelony.Toolkit.KeyBindings;
using System.Collections.Generic;
using TombIDE.ScriptingStudio.Commands;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The keys of the classic WinForms TombIDE where the studio follows the standard of Visual Studio and VS Code instead (owner rule of 2026-11-23): a user who wants the old keys
/// takes this preset on the page of the shortcuts. It lists only the commands whose keys differ. F1, "type first available ID" of the classic TombIDE, is a default key of the studio again (owner round 6, F101), so
/// the preset has no entry for it and agrees with the classic keys on F1.
/// </summary>
public static class KeyboardClassicPreset
{
	/// <summary>
	/// Gets the keys of the preset, by command: the keys of each command that the preset changes.
	/// </summary>
	public static IReadOnlyDictionary<string, IReadOnlyList<KeyChord>> Keys { get; } = Create();

	private static Dictionary<string, IReadOnlyList<KeyChord>> Create()
	{
		return new Dictionary<string, IReadOnlyList<KeyChord>>
		{
			[StudioCommandIds.BuildRun] = [new KeyChord(new KeyStroke(KeyCode.F9, KeyModifiers.None))],
			[StudioCommandIds.EditToggleBookmark] = [new KeyChord(new KeyStroke(KeyCode.B, KeyModifiers.Control))],

			// The other bookmark keys of the classic TombIDE (parity recheck P18). Ctrl+Comma is Options and Ctrl+Shift+B is Build by default; the preset takes them from those commands (Build has F9 here).
			[StudioCommandIds.EditPreviousBookmark] = [new KeyChord(new KeyStroke(KeyCode.Comma, KeyModifiers.Control))],
			[StudioCommandIds.EditNextBookmark] = [new KeyChord(new KeyStroke(KeyCode.Period, KeyModifiers.Control))],
			[StudioCommandIds.EditClearBookmarks] = [new KeyChord(new KeyStroke(KeyCode.B, KeyModifiers.Control | KeyModifiers.Shift))],
			[StudioCommandIds.EditLookUpInCatalog] = [new KeyChord(new KeyStroke(KeyCode.F12, KeyModifiers.None))],
			[StudioCommandIds.EditGoToDefinition] = [],
			[StudioCommandIds.FileCloseAll] = [new KeyChord(new KeyStroke(KeyCode.W, KeyModifiers.Control | KeyModifiers.Shift))]
		};
	}
}
