using System;
using System.Collections.Generic;
using System.Linq;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Languages.GameFlow;
using TombIDE.ScriptingStudio.Languages.IrisScript;
using TombIDE.ScriptingStudio.Languages.Lua;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Palette;

namespace TombIDE.ScriptingStudio.Commands;

/// <summary>
/// The one table of the menu bar of the studio: for each command its menu, its group and its place, in the order of the menus. The menus are those of Visual Studio Code:
/// File, Edit, Selection, View, Go, Build and Help.
/// </summary>
/// <remarks>
/// <para>
/// The places that declare a command say nothing about the menus, so a change of a menu is a row of this table. The host gives a command the menu and the group of its row when the command is
/// registered, with the order of the row, so the menus follow the rows whatever order the commands register in (<see cref="CommandMenuLayout"/>). A command that no row names is in no menu: it is reached by its key, the palette or a context menu
/// (Focus Next Part and Focus Previous Part, which VS Code puts in no menu either; Find All; the six indentation commands, which the status bar offers; Rename Symbol, which the context menu of
/// the editor offers; Restart Lua Language Server). Command ids and keys do not change with the menus, so the stored key files load as they did.
/// </para>
/// <para>
/// A group is a run of rows with the same number in one top-level menu, submenus included, with a divider between two groups; the first row of a submenu that begins a group puts the divider before the
/// submenu. The order of a row is its place in the table. A command that its language can never run hides itself (<c>WithSupport</c>), and the dividers and the submenus around it go with it.
/// </para>
/// </remarks>
internal static class StudioMenuTable
{
	private const string File = "File";
	private const string Preferences = "File/Preferences";
	private const string Edit = "Edit";
	private const string Selection = "Selection";
	private const string TransformLines = "Selection/Transform Lines";
	private const string View = "View";
	private const string Appearance = "View/Appearance";
	private const string LayoutMenu = "View/Layout";
	private const string Go = "Go";
	private const string Bookmarks = "Go/Bookmarks";
	private const string Build = "Build";
	private const string Help = "Help";

	/// <summary>
	/// Gets the rows of the table.
	/// </summary>
	public static IReadOnlyList<MenuEntry> Entries { get; } =
	[
		// File
		new(StudioCommandIds.FileNew, File, 1),
		new(StudioCommandIds.FileOpen, File, 1),
		new(StudioCommandIds.FileSave, File, 2),
		new(StudioCommandIds.FileSaveAs, File, 2),
		new(StudioCommandIds.FileSaveAll, File, 2),
		new(StudioCommandIds.OptionsOpen, Preferences, 3),
		new(AgentCommandIds.Toggle, Preferences, 3),
		new(AgentCommandIds.CopySetup, Preferences, 3),
		new(StudioCommandIds.FileClose, File, 4),
		new(StudioCommandIds.FileCloseAll, File, 4),
		new(StudioCommandIds.FileExit, File, 5),

		// Edit
		new(StudioCommandIds.EditUndo, Edit, 1),
		new(StudioCommandIds.EditRedo, Edit, 1),
		new(StudioCommandIds.EditCut, Edit, 2),
		new(StudioCommandIds.EditCopy, Edit, 2),
		new(StudioCommandIds.EditPaste, Edit, 2),
		new(StudioCommandIds.EditFind, Edit, 3),
		new(StudioCommandIds.EditReplace, Edit, 3),
		new(StudioCommandIds.EditFindNext, Edit, 3),
		new(StudioCommandIds.EditFindPrevious, Edit, 3),
		new(StudioCommandIds.SearchFindInFiles, Edit, 4),
		new(StudioCommandIds.SearchReplaceInFiles, Edit, 4),
		new(StudioCommandIds.DocumentCommentLines, Edit, 5),
		new(StudioCommandIds.DocumentUncommentLines, Edit, 5),
		new(StudioCommandIds.DocumentReindent, Edit, 6),
		new(StudioCommandIds.DocumentTrimTrailingWhitespace, Edit, 6),

		// Selection
		new(StudioCommandIds.EditSelectAll, Selection, 1),
		new(StudioCommandIds.EditExpandSelection, Selection, 1),
		new(StudioCommandIds.EditShrinkSelection, Selection, 1),
		new(EditorCommandIds.EditDuplicateLineUp, Selection, 2),
		new(EditorCommandIds.EditDuplicateLineDown, Selection, 2),
		new(EditorCommandIds.EditMoveLineUp, Selection, 2),
		new(EditorCommandIds.EditMoveLineDown, Selection, 2),
		new(EditorCommandIds.EditInsertLineAbove, Selection, 3),
		new(EditorCommandIds.EditInsertLineBelow, Selection, 3),
		new(EditorCommandIds.EditDeleteLine, Selection, 3),
		new(EditorCommandIds.EditJoinLines, Selection, 3),
		new(EditorCommandIds.EditSortLinesAscending, TransformLines, 4),
		new(EditorCommandIds.EditSortLinesDescending, TransformLines, 4),
		new(EditorCommandIds.EditReverseLines, TransformLines, 4),
		new(EditorCommandIds.EditRemoveDuplicateLines, TransformLines, 4),
		new(EditorCommandIds.EditToggleCase, Selection, 5),

		// View
		new(PaletteModes.Commands.CommandId, View, 1),
		new(StudioCommandIds.ViewToolbar, Appearance, 2),
		new(StudioCommandIds.ViewStatusBar, Appearance, 2),
		new(EditorCommandIds.ViewToggleMinimap, Appearance, 2),
		new(EditorCommandIds.ViewToggleScrollMap, Appearance, 2),
		new(EditorCommandIds.ViewToggleRenderWhitespace, Appearance, 2),
		new(EditorCommandIds.ViewToggleIndentationGuides, Appearance, 2),
		new(StudioCommandIds.ViewZoomIn, Appearance, 3),
		new(StudioCommandIds.ViewZoomOut, Appearance, 3),
		new(StudioCommandIds.ViewZoomReset, Appearance, 3),
		new(StudioCommandIds.ViewPanePrefix + StudioPaneIds.Explorer, View, 4),
		new(StudioCommandIds.ViewPanePrefix + StudioPaneIds.Outline, View, 4),
		new(StudioCommandIds.ViewPanePrefix + StudioPaneIds.ScriptCatalog, View, 4),
		new(StudioCommandIds.ViewPanePrefix + StudioPaneIds.Problems, View, 5),
		new(StudioCommandIds.ViewPanePrefix + StudioPaneIds.Output, View, 5),
		new(StudioCommandIds.ViewPanePrefix + StudioPaneIds.FindInFiles, View, 5),
		new(StudioCommandIds.ViewPanePrefix + StudioPaneIds.References, View, 5),
		new(StudioCommandIds.ViewPanePrefix + "*", View, 5),
		new(StudioCommandIds.ViewLayoutDefault, LayoutMenu, 6),
		new(StudioCommandIds.ViewLayoutClassic, LayoutMenu, 6),
		new(StudioCommandIds.ViewLayoutUserPrefix + "*", LayoutMenu, 6),
		new(StudioCommandIds.ViewLayoutReset, LayoutMenu, 7),
		new(StudioCommandIds.ViewLayoutSave, LayoutMenu, 7),
		new(StudioCommandIds.ViewLayoutDelete, LayoutMenu, 7),
		new(EditorCommandIds.ViewToggleWordWrap, View, 8),
		new(StudioCommandIds.ViewCode, View, 9),
		new(StudioCommandIds.ViewDesigner, View, 9),

		// Go
		new(StudioCommandIds.NavigationBack, Go, 1),
		new(StudioCommandIds.NavigationForward, Go, 1),
		new(StudioCommandIds.NavigationLastEdit, Go, 1),
		new(PaletteModes.Files.CommandId, Go, 2),
		new(PaletteModes.DocumentSymbols.CommandId, Go, 2),
		new(PaletteModes.WorkspaceSymbols.CommandId, Go, 2),
		new(PaletteModes.Line.CommandId, Go, 2),
		new(StudioCommandIds.EditGoToDefinition, Go, 3),
		new(StudioCommandIds.EditGoToTypeDefinition, Go, 3),
		new(StudioCommandIds.EditGoToImplementation, Go, 3),
		new(StudioCommandIds.EditFindReferences, Go, 3),
		new(EditorCommandIds.EditGoToBracket, Go, 4),
		new(StudioCommandIds.EditOpenLink, Go, 4),
		new(StudioCommandIds.SearchNextResult, Go, 5),
		new(StudioCommandIds.SearchPreviousResult, Go, 5),
		new(StudioCommandIds.EditToggleBookmark, Bookmarks, 6),
		new(StudioCommandIds.EditNextBookmark, Bookmarks, 6),
		new(StudioCommandIds.EditPreviousBookmark, Bookmarks, 6),
		new(StudioCommandIds.EditClearBookmarks, Bookmarks, 6),
		new(StudioCommandIds.EditLookUpInCatalog, Go, 7),

		// Build
		new(StudioCommandIds.BuildRun, Build, 1),

		// Help
		new(IrisScriptCommandIds.OpenManual, Help, 1),
		new(GameFlowCommandIds.OpenManual, Help, 1),
		new(GameFlowCommandIds.OpenExtraCommandsManual, Help, 1),
		new(StudioCommandIds.HelpLuaBasics, Help, 1),
		new(StudioCommandIds.OptionsKeyboardShortcuts, Help, 2),
		new(StudioCommandIds.HelpAbout, Help, 3)
	];

	/// <summary>
	/// Gets the ids of the commands that are in no menu on purpose, so a command that is in neither this list nor <see cref="Entries"/> is a mistake that a test finds. An id that ends with
	/// <c>*</c> is the start of a family of ids.
	/// </summary>
	public static IReadOnlyList<string> Unplaced { get; } =
	[
		// Visual Studio Code has these in no menu (the keys and the palette reach them), or another surface offers them (the status bar, the context menu of the editor).
		StudioCommandIds.ViewFocusNextPart,
		StudioCommandIds.ViewFocusPreviousPart,
		StudioCommandIds.EditFindAll,
		StudioCommandIds.EditRename,
		EditorCommandIds.DocumentIndentUsingSpaces,
		EditorCommandIds.DocumentIndentUsingTabs,
		EditorCommandIds.DocumentChangeTabSize,
		EditorCommandIds.EditTriggerCompletion,
		EditorCommandIds.DocumentDetectIndentation,
		EditorCommandIds.DocumentConvertIndentationToSpaces,
		EditorCommandIds.DocumentConvertIndentationToTabs,
		LuaCommandIds.RestartServer,
		IrisScriptCommandIds.TypeFirstAvailableId,
		IrisScriptCommandIds.NewInclude,

		// The context menus of the tabs, the explorer, the outline and the lists of problems offer these.
		"tab.*",
		"explorer.*",
		"outline.*",
		"problems.*",

		// The other modes of the palette are reached from the palette and by their keys.
		PaletteModes.DocumentSymbolsByKind.CommandId,
		PaletteModes.OpenEditors.CommandId,
		PaletteModes.ScriptCatalog.CommandId,
		PaletteModes.TabSize.CommandId,
		PaletteModes.Modes.CommandId,

		// The commands that the agent bridge serves (editor.*, files.*, script.check, api.*, build.start, search.query) are for agents and scripts, not for a person's menu. The switch
		// of the bridge and the setup of the agents are the user's, in File > Preferences.
		"editor.*",
		"files.*",
		AgentCommandIds.CheckScript,
		"api.*",
		"build.start",
		"search.query"
	];

	/// <summary>
	/// Gets the table, in the order of the menus and of the items, for the command host.
	/// </summary>
	public static CommandMenuLayout Layout { get; } = new(Entries);

	/// <summary>
	/// Tells whether a command is one that no menu lists on purpose.
	/// </summary>
	/// <param name="commandId">The id of the command.</param>
	/// <returns><see langword="true"/> when <see cref="Unplaced"/> names the id or a family that holds it.</returns>
	public static bool IsUnplaced(string commandId)
		=> Unplaced.Any(entry => entry.EndsWith('*') ? commandId.StartsWith(entry[..^1], StringComparison.Ordinal) : string.Equals(entry, commandId, StringComparison.Ordinal));
}
