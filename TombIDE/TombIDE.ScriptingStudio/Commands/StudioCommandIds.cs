namespace TombIDE.ScriptingStudio.Commands;

/// <summary>
/// The ids of the commands of the studio, in the <c>area.action</c> form (plan T4). A slice adds the ids of its own commands here, so the
/// key declarations, the menu placement and the tests name one string.
/// </summary>
public static class StudioCommandIds
{
	/// <summary>Goes back to the previous place in the navigation history.</summary>
	public const string NavigationBack = "navigation.back";

	/// <summary>Goes forward again in the navigation history.</summary>
	public const string NavigationForward = "navigation.forward";

	/// <summary>Goes to the place of the last edit.</summary>
	public const string NavigationLastEdit = "navigation.lastEdit";

	/// <summary>Asks for a name and creates a new file.</summary>
	public const string FileNew = "file.new";

	/// <summary>Opens a file that the user picks.</summary>
	public const string FileOpen = "file.open";

	/// <summary>Saves the document of the active tab as another file.</summary>
	public const string FileSaveAs = "file.saveAs";

	/// <summary>Saves every document with unsaved text.</summary>
	public const string FileSaveAll = "file.saveAll";

	/// <summary>Closes TombIDE (after asking about unsaved text).</summary>
	public const string FileExit = "file.exit";

	/// <summary>Undoes the last change of the focused editor.</summary>
	public const string EditUndo = "edit.undo";

	/// <summary>Redoes the change that was undone.</summary>
	public const string EditRedo = "edit.redo";

	/// <summary>Cuts the selection of the focused control to the clipboard.</summary>
	public const string EditCut = "edit.cut";

	/// <summary>Copies the selection of the focused control to the clipboard.</summary>
	public const string EditCopy = "edit.copy";

	/// <summary>Pastes the clipboard into the focused control.</summary>
	public const string EditPaste = "edit.paste";

	/// <summary>Selects all the text of the focused control.</summary>
	public const string EditSelectAll = "edit.selectAll";

	/// <summary>Opens the find bar of the active editor.</summary>
	public const string EditFind = "edit.find";

	/// <summary>Opens the find bar of the active editor with the replace box.</summary>
	public const string EditReplace = "edit.replace";

	/// <summary>Selects the next match of the find bar of the active editor (opens the bar when it is closed).</summary>
	public const string EditFindNext = "edit.findNext";

	/// <summary>Selects the previous match of the find bar of the active editor.</summary>
	public const string EditFindPrevious = "edit.findPrevious";

	/// <summary>Lists the matches of the scope of the find bar of the active editor in the Find in Files pane.</summary>
	public const string EditFindAll = "edit.findAll";

	/// <summary>Makes the selection of the active editor larger, to the next enclosing construct.</summary>
	public const string EditExpandSelection = "edit.expandSelection";

	/// <summary>Makes the selection of the active editor smaller again.</summary>
	public const string EditShrinkSelection = "edit.shrinkSelection";

	/// <summary>Goes to the definition of the symbol at the caret; where the language has no definition there and a catalog serves it, shows the catalog entry (F12).</summary>
	public const string EditGoToDefinition = "edit.goToDefinition";

	/// <summary>Goes to the definition of the type of the symbol at the caret.</summary>
	public const string EditGoToTypeDefinition = "edit.goToTypeDefinition";

	/// <summary>Goes to the implementation of the symbol at the caret.</summary>
	public const string EditGoToImplementation = "edit.goToImplementation";

	/// <summary>Removes the whitespace at the end of every line of the active document.</summary>
	public const string DocumentTrimTrailingWhitespace = "document.trimTrailingWhitespace";

	/// <summary>
	/// Reindents the document with the formatting provider of its language.
	/// </summary>
	public const string DocumentReindent = "document.reindent";

	/// <summary>
	/// Opens the target of the link at the caret (an include, a require).
	/// </summary>
	public const string EditOpenLink = "edit.openLink";

	/// <summary>Comments out the selected lines with the line comment of the language.</summary>
	public const string DocumentCommentLines = "document.commentLines";

	/// <summary>Removes the line comment of the selected lines.</summary>
	public const string DocumentUncommentLines = "document.uncommentLines";

	/// <summary>Sets or clears the bookmark of the caret line.</summary>
	public const string EditToggleBookmark = "edit.toggleBookmark";

	/// <summary>Moves the caret to the next bookmark of the document.</summary>
	public const string EditNextBookmark = "edit.nextBookmark";

	/// <summary>Moves the caret to the previous bookmark of the document.</summary>
	public const string EditPreviousBookmark = "edit.previousBookmark";

	/// <summary>Clears every bookmark of the document, after the question.</summary>
	public const string EditClearBookmarks = "edit.clearBookmarks";

	/// <summary>Opens the settings of the text editor.</summary>
	public const string OptionsOpen = "options.open";

	/// <summary>Opens the Options window on the shortcut table, in a studio that stands alone.</summary>
	public const string OptionsKeyboardShortcuts = "options.keyboardShortcuts";

	/// <summary>Shows the About dialog.</summary>
	public const string HelpAbout = "help.about";

	/// <summary>Opens the page about Lua programming of the TombEngine wiki, for a TombEngine project.</summary>
	public const string HelpLuaBasics = "help.luaBasics";

	/// <summary>Makes the text of the active editor larger.</summary>
	public const string ViewZoomIn = "view.zoomIn";

	/// <summary>Makes the text of the active editor smaller.</summary>
	public const string ViewZoomOut = "view.zoomOut";

	/// <summary>Resets the zoom of the active editor.</summary>
	public const string ViewZoomReset = "view.zoomReset";

	/// <summary>Shows the file of the active editor in its text editor ("View Code"), beside its designer when that is open. It had the id <c>irisScript.viewCode</c>.</summary>
	public const string ViewCode = "view.code";

	/// <summary>Shows the file of the active editor in its designer ("View Designer"), beside its text editor when that is open. It had the id <c>irisScript.openStringTable</c>.</summary>
	public const string ViewDesigner = "view.designer";

	/// <summary>Moves the keyboard focus to the next part of the window: the editor, the side panes, the bottom panes, the status bar.</summary>
	public const string ViewFocusNextPart = "view.focusNextPart";

	/// <summary>Moves the keyboard focus to the previous part of the window.</summary>
	public const string ViewFocusPreviousPart = "view.focusPreviousPart";

	/// <summary>The prefix of the commands that show or hide a pane; the rest is the id of the pane.</summary>
	public const string ViewPanePrefix = "view.pane.";

	/// <summary>Saves the document of the active tab.</summary>
	public const string FileSave = "file.save";

	/// <summary>Closes the active tab unless it is pinned (Ctrl+W and the File menu).</summary>
	public const string FileClose = "file.close";

	/// <summary>Closes the active tab, pinned or not (the Close of the tab menu).</summary>
	public const string TabClose = "tab.close";

	/// <summary>Closes every tab that is not pinned.</summary>
	public const string FileCloseAll = "file.closeAll";

	/// <summary>Closes the other unpinned tabs of the group of the active tab.</summary>
	public const string TabCloseOthers = "tab.closeOthers";

	/// <summary>Closes the unpinned tabs to the right of the active tab.</summary>
	public const string TabCloseToTheRight = "tab.closeToTheRight";

	/// <summary>Closes the unpinned tabs whose documents have no unsaved text.</summary>
	public const string TabCloseSaved = "tab.closeSaved";

	/// <summary>Makes the active preview tab a tab that the next preview does not replace.</summary>
	public const string TabKeepOpen = "tab.keepOpen";

	/// <summary>Pins the active tab.</summary>
	public const string TabPin = "tab.pin";

	/// <summary>Unpins the active tab.</summary>
	public const string TabUnpin = "tab.unpin";

	/// <summary>Shows the tab that was shown before the active one (Ctrl+Tab).</summary>
	public const string TabRecent = "tab.recent";

	/// <summary>Shows the tab that was shown least recently (Ctrl+Shift+Tab).</summary>
	public const string TabLeastRecent = "tab.leastRecent";

	/// <summary>Shows the tab to the right of the active one in its group, and the first tab after the last one (Ctrl+PageDown).</summary>
	public const string TabNext = "tab.next";

	/// <summary>Shows the tab to the left of the active one in its group, and the last tab before the first one (Ctrl+PageUp).</summary>
	public const string TabPrevious = "tab.previous";

	/// <summary>Shows the file of the active tab in Explorer.</summary>
	public const string TabOpenContainingFolder = "tab.openContainingFolder";

	/// <summary>Shows or hides the toolbar row.</summary>
	/// <summary>
	/// Builds the script with every builder of the engine profile.
	/// </summary>
	public const string BuildRun = "build.run";

	public const string ViewToolbar = "view.toolbar";

	/// <summary>Shows or hides the status bar.</summary>
	public const string ViewStatusBar = "view.statusBar";

	/// <summary>Switches to the built-in default layout.</summary>
	public const string ViewLayoutDefault = "view.layout.default";

	/// <summary>Switches to the built-in classic layout.</summary>
	public const string ViewLayoutClassic = "view.layout.classic";

	/// <summary>The prefix of the commands that switch to a layout of the user; the number is the place in the list of the user layouts.</summary>
	public const string ViewLayoutUserPrefix = "view.layout.user.";

	/// <summary>Applies the layout in force again.</summary>
	public const string ViewLayoutReset = "view.layout.reset";

	/// <summary>Saves the arrangement under a name.</summary>
	public const string ViewLayoutSave = "view.layout.save";

	/// <summary>Deletes the layout of the user that is in force.</summary>
	public const string ViewLayoutDelete = "view.layout.delete";

	/// <summary>Starts a new file in the folder of the selected item of the File Explorer.</summary>
	public const string ExplorerNewFile = "explorer.newFile";

	/// <summary>Starts a new folder in the folder of the selected item of the File Explorer.</summary>
	public const string ExplorerNewFolder = "explorer.newFolder";

	/// <summary>Reads the folders of the File Explorer again.</summary>
	public const string ExplorerRefresh = "explorer.refresh";

	/// <summary>Collapses every folder of the File Explorer.</summary>
	public const string ExplorerCollapseAll = "explorer.collapseAll";

	/// <summary>Shows the file of the active tab in the File Explorer.</summary>
	public const string ExplorerRevealActiveFile = "explorer.revealActiveFile";

	/// <summary>Switches the File Explorer between the files the engine owns and every file.</summary>
	public const string ExplorerShowAllFiles = "explorer.showAllFiles";

	/// <summary>Shows the selected item of the File Explorer in Explorer of Windows.</summary>
	public const string ExplorerOpenContainingFolder = "explorer.openContainingFolder";

	/// <summary>Shows the project folder in the file explorer of Windows (Shift+Alt+R, the key of VS Code for "reveal in the file explorer").</summary>
	public const string ExplorerOpenProjectFolder = "explorer.openProjectFolder";

	/// <summary>Shows the selected file of the File Explorer in its text editor, for a file that has a designer.</summary>
	public const string ExplorerViewCode = "explorer.viewCode";

	/// <summary>Shows the selected file of the File Explorer in its designer, for a file that has one.</summary>
	public const string ExplorerViewDesigner = "explorer.viewDesigner";

	/// <summary>Renames the selected item of the File Explorer.</summary>
	public const string ExplorerRename = "explorer.rename";

	/// <summary>Deletes the selected items of the File Explorer (to the recycle bin).</summary>
	public const string ExplorerDelete = "explorer.delete";

	/// <summary>Cuts the selected items of the File Explorer.</summary>
	public const string ExplorerCut = "explorer.cut";

	/// <summary>Copies the selected items of the File Explorer.</summary>
	public const string ExplorerCopy = "explorer.copy";

	/// <summary>Pastes the items of the clipboard into the File Explorer.</summary>
	public const string ExplorerPaste = "explorer.paste";

	/// <summary>Undoes the last file operation of the File Explorer.</summary>
	public const string ExplorerUndo = "explorer.undo";

	/// <summary>Does the last undone file operation of the File Explorer again.</summary>
	public const string ExplorerRedo = "explorer.redo";

	/// <summary>Opens every row of the Outline.</summary>
	public const string OutlineExpandAll = "outline.expandAll";

	/// <summary>Closes every row of the Outline.</summary>
	public const string OutlineCollapseAll = "outline.collapseAll";

	/// <summary>Opens Find in Files on the find box, with the selection of the editor.</summary>
	public const string SearchFindInFiles = "search.findInFiles";

	/// <summary>Opens Find in Files with the replace row.</summary>
	public const string SearchReplaceInFiles = "search.replaceInFiles";

	/// <summary>Goes to the next result of the latest search or reference search (F4).</summary>
	public const string SearchNextResult = "search.nextResult";

	/// <summary>Goes to the previous result of the latest search or reference search (Shift+F4).</summary>
	public const string SearchPreviousResult = "search.previousResult";

	/// <summary>Opens the Problems list limited to the errors of the whole project.</summary>
	public const string ProblemsShowErrors = "problems.showErrors";

	/// <summary>Opens the Problems list limited to the warnings of the whole project.</summary>
	public const string ProblemsShowWarnings = "problems.showWarnings";

	/// <summary>Lists every reference to the name at the caret in the References pane.</summary>
	public const string EditFindReferences = "edit.findReferences";

	/// <summary>Renames the symbol at the caret in every place the language finds.</summary>
	public const string EditRename = "edit.rename";

	/// <summary>Looks up the word at the caret in the Script Catalog and shows its description beside the code.</summary>
	public const string EditLookUpInCatalog = "edit.lookUpInCatalog";
}
