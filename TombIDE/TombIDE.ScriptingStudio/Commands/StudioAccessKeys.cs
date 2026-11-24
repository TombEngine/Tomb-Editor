using System;
using System.Collections.Generic;

namespace TombIDE.ScriptingStudio.Commands;

/// <summary>
/// The access keys of the items of the menus of the studio (Alt, the letter of the menu, then the letter of the item), the one table of the catalog: the host gives each command the
/// key of its id when the command declares none (<c>CommandHostOptions.GetAccessKey</c>).
/// </summary>
/// <remarks>
/// <para>
/// A key is a character of the title of the command, which the menu marks at its first occurrence, so the letters are those of the English titles; a title of another language that lacks
/// the letter shows no mark. No two items of one menu share a letter, and a test checks that and that every id and every letter exists. The common items have keys, the long tail of
/// the Edit and Document menus has none (a menu of fifty items cannot give every item a distinct letter).
/// </para>
/// <para>
/// The keys of the menu bar itself are strings of the string table (<c>MenuKeys</c> in <c>TombIDE.json</c>), because a title of another language needs another letter.
/// </para>
/// </remarks>
internal static class StudioAccessKeys
{
	private static readonly Dictionary<string, char> s_keys = new(StringComparer.Ordinal)
	{
		// File
		["file.new"] = 'N',
		["file.open"] = 'O',
		["file.save"] = 'S',
		["file.saveAs"] = 'A',
		["file.saveAll"] = 'l',
		["file.close"] = 'C',
		["file.closeAll"] = 'e',
		["file.exit"] = 'x',

		// Edit
		["edit.undo"] = 'U',
		["edit.redo"] = 'R',
		["edit.cut"] = 't',
		["edit.copy"] = 'C',
		["edit.paste"] = 'P',
		["edit.find"] = 'F',
		["edit.replace"] = 'e',
		["edit.findNext"] = 'N',
		["edit.findPrevious"] = 'v',
		["edit.findAll"] = 'l',
		["edit.selectAll"] = 'A',
		["edit.goToDefinition"] = 'D',

		// Document
		["document.reindent"] = 'R',
		["document.trimTrailingWhitespace"] = 'T',
		["document.commentLines"] = 'C',
		["document.uncommentLines"] = 'U',
		["edit.toggleBookmark"] = 'B',
		["edit.previousBookmark"] = 'P',
		["edit.nextBookmark"] = 'N',
		["edit.clearBookmarks"] = 'l',
		["document.indentUsingSpaces"] = 's',
		["document.indentUsingTabs"] = 'a',
		["document.changeTabSize"] = 'z',
		["document.detectIndentation"] = 'D',

		// Options and Build
		["options.open"] = 'T',
		["lua.restartServer"] = 'R',
		["build.run"] = 'B',

		// View
		["view.toolbar"] = 'T',
		["view.statusBar"] = 'S',
		["view.zoomIn"] = 'I',
		["view.zoomOut"] = 'u',
		["view.zoomReset"] = 'R',
		["view.toggleWordWrap"] = 'W',
		["view.toggleRenderWhitespace"] = 'h',
		["view.toggleIndentationGuides"] = 'G',
		["view.pane.explorer"] = 'E',
		["view.pane.outline"] = 'O',
		["view.pane.scriptCatalog"] = 'C',
		["view.pane.problems"] = 'P',
		["view.pane.output"] = 'l',
		["view.pane.findInFiles"] = 'F',
		["view.focusNextPart"] = 'N',
		["view.focusPreviousPart"] = 'v',

		// View > Layout
		["view.layout.default"] = 'D',
		["view.layout.classic"] = 'C',
		["view.layout.reset"] = 'R',
		["view.layout.save"] = 'S',
		["view.layout.delete"] = 'e',

		// Help
		["irisScript.openManual"] = 'S',
		["gameFlow.openManual"] = 'S',
		["gameFlow.openExtraCommandsManual"] = 'E',
		["help.luaBasics"] = 'L',
		["help.about"] = 'A'
	};

	/// <summary>
	/// Gets every command id that has a key, with the key.
	/// </summary>
	public static IReadOnlyDictionary<string, char> All => s_keys;

	/// <summary>
	/// Gets the access key of a command.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <returns>The character of its title, or <see langword="null"/> when the command has no key.</returns>
	public static char? Of(string commandId)
		=> s_keys.TryGetValue(commandId, out char key) ? key : null;
}
