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
/// the letter shows no mark. No two items of one menu share a letter, and a test checks that and that every id and every letter exists. Every item of the menus has one.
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

		// File > Preferences
		["options.open"] = 'T',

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
		["search.findInFiles"] = 'i',
		["search.replaceInFiles"] = 'l',
		["document.commentLines"] = 'm',
		["document.uncommentLines"] = 'o',
		["document.reindent"] = 'a',
		["document.trimTrailingWhitespace"] = 'W',

		// Selection
		["edit.selectAll"] = 'A',
		["edit.expandSelection"] = 'E',
		["edit.shrinkSelection"] = 'k',
		["edit.duplicateLineUp"] = 'U',
		["edit.duplicateLineDown"] = 'D',
		["edit.moveLineUp"] = 'M',
		["edit.moveLineDown"] = 'v',
		["edit.insertLineAbove"] = 'b',
		["edit.insertLineBelow"] = 'w',
		["edit.deleteLine"] = 'l',
		["edit.joinLines"] = 'J',
		["edit.toggleCase"] = 'C',

		// Selection > Transform Lines
		["edit.sortLinesAscending"] = 'A',
		["edit.sortLinesDescending"] = 'D',
		["edit.reverseLines"] = 'R',
		["edit.removeDuplicateLines"] = 'm',

		// View
		["palette.commands"] = 'n',
		["view.pane.explorer"] = 'E',
		["view.pane.outline"] = 'O',
		["view.pane.scriptCatalog"] = 'S',
		["view.pane.problems"] = 'P',
		["view.pane.output"] = 'l',
		["view.pane.findInFiles"] = 'F',
		["view.pane.references"] = 'R',
		["view.toggleWordWrap"] = 'W',
		["irisScript.viewCode"] = 'd',
		["irisScript.openStringTable"] = 'T',

		// View > Appearance
		["view.toolbar"] = 'T',
		["view.statusBar"] = 'S',
		["view.toggleMinimap"] = 'M',
		["view.toggleScrollMap"] = 'c',
		["view.toggleRenderWhitespace"] = 'h',
		["view.toggleIndentationGuides"] = 'G',
		["view.zoomIn"] = 'I',
		["view.zoomOut"] = 'u',
		["view.zoomReset"] = 'R',

		// View > Layout
		["view.layout.default"] = 'D',
		["view.layout.classic"] = 'C',
		["view.layout.reset"] = 'R',
		["view.layout.save"] = 'S',
		["view.layout.delete"] = 'e',

		// Go
		["navigation.back"] = 'k',
		["navigation.forward"] = 'F',
		["navigation.lastEdit"] = 'L',
		["palette.files"] = 'o',
		["palette.documentSymbols"] = 'E',
		["palette.workspaceSymbols"] = 'W',
		["palette.line"] = 'n',
		["edit.goToDefinition"] = 'D',
		["edit.goToTypeDefinition"] = 'y',
		["edit.goToImplementation"] = 'I',
		["edit.findReferences"] = 's',
		["edit.goToBracket"] = 'r',
		["edit.openLink"] = 'p',
		["search.nextResult"] = 'x',
		["search.previousResult"] = 'v',
		["edit.lookUpInCatalog"] = 'u',

		// Go > Bookmarks
		["edit.toggleBookmark"] = 'g',
		["edit.nextBookmark"] = 'N',
		["edit.previousBookmark"] = 'P',
		["edit.clearBookmarks"] = 'l',

		// Build
		["build.run"] = 'B',

		// Help
		["irisScript.openManual"] = 'S',
		["gameFlow.openManual"] = 'S',
		["gameFlow.openExtraCommandsManual"] = 'E',
		["help.luaBasics"] = 'L',
		["options.keyboardShortcuts"] = 'K',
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
