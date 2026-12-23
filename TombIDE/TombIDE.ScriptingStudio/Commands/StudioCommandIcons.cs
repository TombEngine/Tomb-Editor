using System;
using System.Collections.Generic;
using System.Linq;

namespace TombIDE.ScriptingStudio.Commands;

/// <summary>
/// The icons of the commands of the studio, the one table of the catalog: the host gives each command the icon of its id when the command declares none
/// (<c>CommandHostOptions.GetIcon</c>), so a command shows the same picture in the menu bar, in every context menu and on every toolbar.
/// </summary>
/// <remarks>
/// <para>
/// An icon is the id of a vector icon of <c>TombLib.Icons</c> (<c>Category/Name</c>). One verb has one icon in every family of commands (Copy of the Edit menu and Copy of the explorer,
/// Close of the File menu and Close of a tab, Rename, Delete, Undo, Redo, Open Containing Folder), and a test lists every group of ids that mean the same thing. A command in a menu that
/// has no row here is in <see cref="Bare"/>, with the reason beside it: Visual Studio Code leaves most commands of its menus bare too, and a picture that no
/// one can tell from the next (the line commands, the go to commands) is worse than none.
/// </para>
/// </remarks>
internal static class StudioCommandIcons
{
	private static readonly Dictionary<string, string> s_icons = new(StringComparer.Ordinal)
	{
		// File
		["file.new"] = "General/create_new",
		["file.open"] = "General/folder",
		["file.save"] = "General/Save",
		["file.saveAs"] = "General/Save_As",
		["file.saveAll"] = "General/SaveAll",
		["options.open"] = "General/options",
		["file.close"] = "General/close",
		["file.closeAll"] = "General/close-all",
		["file.exit"] = "Misc/exit",

		// Edit
		["edit.undo"] = "General/undo",
		["edit.redo"] = "General/redo",
		["edit.cut"] = "Actions/cut",
		["edit.copy"] = "General/copy",
		["edit.paste"] = "General/paste",
		["edit.find"] = "General/search",
		["edit.replace"] = "General/Find-and-replace",
		["edit.findNext"] = "General/ArrowDown",
		["edit.findPrevious"] = "General/ArrowUp",
		["search.findInFiles"] = "General/search",
		["search.replaceInFiles"] = "General/Find-and-replace",
		["document.commentLines"] = "Misc/script-comment",
		["document.uncommentLines"] = "Misc/script-uncomment",

		// Selection
		["edit.moveLineUp"] = "General/ArrowUp",
		["edit.moveLineDown"] = "General/ArrowDown",
		["edit.deleteLine"] = "General/trash",

		// View
		["view.toggleWordWrap"] = "General/word-wrap",
		["view.layout.reset"] = "General/undo",
		["view.layout.save"] = "General/Save",
		["view.layout.delete"] = "General/trash",

		// Go (the chevrons are white glyphs that the icon source turns dark on the light palettes, so they follow the palette)
		["navigation.back"] = "General/angle_left",
		["navigation.forward"] = "General/angle_right",
		["search.nextResult"] = "General/ArrowDown",
		["search.previousResult"] = "General/ArrowUp",
		["edit.rename"] = "General/edit",
		["edit.toggleBookmark"] = "Misc/script-bookmark",
		["edit.nextBookmark"] = "Misc/script-nextbookmark",
		["edit.previousBookmark"] = "Misc/script-prevbookmark",
		["edit.clearBookmarks"] = "Misc/script-clearbookmarks",

		// Build
		["build.run"] = "Actions/play",

		// Help
		["irisScript.openManual"] = "General/help",
		["gameFlow.openManual"] = "General/help",
		["gameFlow.openExtraCommandsManual"] = "General/help",
		["help.luaBasics"] = "General/help",
		["options.keyboardShortcuts"] = "General/keyboard",
		["help.about"] = "General/AboutIcon",

		// The language modules
		["irisScript.newInclude"] = "General/create_new",
		["lua.restartServer"] = "Actions/refresh",

		// The tabs
		["tab.close"] = "General/close",
		["tab.pin"] = "General/pin",
		["tab.unpin"] = "General/pinned",
		["tab.openContainingFolder"] = "General/folder",
		["view.code"] = "Misc/ide-script",
		["view.designer"] = "General/Multiline-text",

		// The File Explorer
		["explorer.newFile"] = "General/create_new",
		["explorer.newFolder"] = "General/new-folder",
		["explorer.refresh"] = "Actions/refresh",
		["explorer.collapseAll"] = "General/collapse-all",
		["explorer.revealActiveFile"] = "General/target",
		["explorer.showAllFiles"] = "General/Invisible",
		["explorer.openContainingFolder"] = "General/folder",
		["explorer.openProjectFolder"] = "General/folder",
		["explorer.viewCode"] = "Misc/ide-script",
		["explorer.viewDesigner"] = "General/Multiline-text",
		["explorer.rename"] = "General/edit",
		["explorer.delete"] = "General/trash",
		["explorer.cut"] = "Actions/cut",
		["explorer.copy"] = "General/copy",
		["explorer.paste"] = "General/paste",
		["explorer.undo"] = "General/undo",
		["explorer.redo"] = "General/redo",

		// The Outline
		["outline.expandAll"] = "General/expand-all",
		["outline.collapseAll"] = "General/collapse-all"
	};

	/// <summary>
	/// Gets the ids of the commands that are in a menu and have no icon on purpose, so a command of a menu that is in neither this list nor the table is a mistake that a test finds. An id
	/// that ends with <c>*</c> is the start of a family of ids.
	/// </summary>
	public static IReadOnlyList<string> Bare { get; } =
	[
		// A choice that the menu shows with a check mark (a view option, a pane, a layout), which takes the place of the icon.
		"view.toolbar",
		"view.statusBar",
		"view.toggleMinimap",
		"view.toggleScrollMap",
		"view.toggleRenderWhitespace",
		"view.toggleIndentationGuides",
		"view.pane.*",
		"view.layout.default",
		"view.layout.classic",
		"view.layout.user.*",
		"agent.toggle",

		// Zoom: the plus and the minus of the library read as add and remove, and no magnifier with them exists.
		"view.zoomIn",
		"view.zoomOut",
		"view.zoomReset",

		// Commands whose name says all that a picture could, or that no existing glyph tells from its neighbors: the line and selection commands, the go to commands, the palette.
		"agent.copySetup",
		"edit.selectAll",
		"edit.expandSelection",
		"edit.shrinkSelection",
		"edit.duplicateLineUp",
		"edit.duplicateLineDown",
		"edit.insertLineAbove",
		"edit.insertLineBelow",
		"edit.joinLines",
		"edit.sortLinesAscending",
		"edit.sortLinesDescending",
		"edit.reverseLines",
		"edit.removeDuplicateLines",
		"edit.toggleCase",
		"document.reindent",
		"document.trimTrailingWhitespace",
		"navigation.lastEdit",
		"edit.goToDefinition",
		"edit.goToTypeDefinition",
		"edit.goToImplementation",
		"edit.findReferences",
		"edit.goToBracket",
		"edit.openLink",
		"edit.lookUpInCatalog",
		"palette.*",
		"irisScript.typeFirstAvailableId",

		// The three close rules of a tab: Visual Studio Code has no icon for them, and a picture of a tab strip with an arrow does not read at 16 pixels.
		"tab.closeOthers",
		"tab.closeToTheRight",
		"tab.closeSaved",

		// Keep Open: Visual Studio Code has none, and a pin-like picture beside Pin and Unpin would read as Pin.
		"tab.keepOpen"
	];

	/// <summary>
	/// Gets every command id that has an icon, with the icon.
	/// </summary>
	public static IReadOnlyDictionary<string, string> All => s_icons;

	/// <summary>
	/// Gets the icon of a command.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <returns>The icon id, or <see langword="null"/> when the command has no icon.</returns>
	public static string? Of(string commandId)
		=> s_icons.TryGetValue(commandId, out string? icon) ? icon : null;

	/// <summary>
	/// Tells whether a command is one that has no icon on purpose.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <returns><see langword="true"/> when <see cref="Bare"/> names the id or a family that holds it.</returns>
	public static bool IsBare(string commandId)
		=> Bare.Any(entry => entry.EndsWith('*') ? commandId.StartsWith(entry[..^1], StringComparison.Ordinal) : string.Equals(entry, commandId, StringComparison.Ordinal));
}
