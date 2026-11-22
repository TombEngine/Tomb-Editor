# Old WinForms TombIDE ScriptingStudio: feature-parity inventory (origin/develop @ 87657e25)

Companion to `SCRIPTING-STUDIO-REDESIGN-PLAN.md` (phase 10). Generated on 2026-11-20 from `origin/develop` by a read-only research pass.

Everything is read from `origin/develop` using `git show` and `git grep`. Nothing was checked out or modified.

## 0. Scope notes and traps

**Paths.** `S` = `TombIDE/TombIDE.ScriptingStudio`, `SH` = `TombIDE/TombIDE.Shared`, `TL` = `TombLib`.

**Dead code in `S` (do not port):**
- `S/StudioBase.cs`, `S/StudioBase.Designer.cs`, `S/FileHandling.cs`, `S/UI/UIElement.cs` and every `*Presets.cs` under `S/UI/**` are `<Compile Remove>` in `S/TombIDE.ScriptingStudio.csproj`.
- The live shell is `S/Bases/StudioBase.cs`. It uses `UICommand` and loads embedded XML presets from `S/UI/{StudioModePresets,DocumentModePresets}/**`.

**Studio selection** (`TombIDE/TombIDE/Forms/FormMain.cs`, lines 55-62):

| Project game version | Studio class |
|---|---|
| TR4, TRNG | `ClassicScriptStudio` |
| TR2, TR3 | `GameFlowScriptStudio` |
| TR1, TR2X, TR3X | `Tomb1MainStudio` (the TRX "T1M" studio, JSON5 `gameflow.json5`) |
| TombEngine | `LuaStudio` |

- The Studio sits on the main window's "Scripting Studio" tab.
- The sidebar button flashes orange when `ScriptEditor_ContentChangedEvent` fires (`TombIDE/TombIDE/Controls/SideBar.cs`, lines 99-105).
- For TombEngine, the sidebar "Plugin Manager" slot opens the script folder in VS Code instead (`FormMain.cs`, line 247).

**Menu and toolbar assembly** (`S/ToolStrips/StudioMenuStrip.cs`, `StudioToolStrip.cs`, `S/UI/Objects/*`):
- Items come from two XML sets: StudioMode (set once per studio) and DocumentMode (switches with the active tab).
- `LangKey` resolves through `TombIDE.Shared.Strings.Default` (English only; a PL file exists at `SH/Resources/Localization/PL/TombIDE.xml` but `Strings.Default` is hard-wired to English). If the key is missing, the key itself is shown.
- `Icon` is a `Properties.Resources.<name>` property.
- `Keys` is a field name in `S/UI/UIKeys.cs`.
- `KeysDisplay` is a literal display string, with no binding.
- Top-level menu order is by `Position`: File 0, Edit 1, Document 2 (from DocumentMode), Options 3, View 4, Help 5. With DocumentMode None, the Document menu is removed.
- Toolbar = StudioMode items first, then DocumentMode items appended. The Document strip's first element is a separator.

**Not implemented or unwired (latent items):**
- `ReindentOnSave` is in `IDEConfiguration`, `UICommand` and `Localization`, but no menu XML contains it and no code reads it. There is no reindent-on-save.
- `UIKeys.Reindent` (Ctrl+R), `TrimWhitespace` (Ctrl+Shift+R), `CommentOut` (Ctrl+Shift+C), `Uncomment` (Ctrl+Shift+U) and `Replace` (Ctrl+H) are defined but never assigned via `Keys=` in any XML. Only the editors' own key handlers (below) apply.
- `GameFlowScriptStudio` sets `EditorTabControl.PlainTextTypeOverride = typeof(GameFlowScriptStudio)`. This looks like a bug and is effectively inert, because TR2/TR3 `.txt` always maps to `GameFlowEditor`.
- `Tomb1MainSettingsControl` saves new colour schemes through `FormSaveSchemeAs(ColorSchemeType.GameFlowScript)`. They are written as `.gflsch` into the GameFlow scheme folder, although the control lists `*.t1msch`. This is an existing bug.
- Lua: `ScriptPresenceCheck` is hard-coded `ScriptDefined = true // TEMP`. The Lua Content Explorer provider is null (TODO), the colour-scheme group is disabled ("Not implemented yet"), and the autocomplete checkbox is disabled with text "-".
- The Settings dialog's "Global" tab (`tabPage_Global`) is empty and has no tree node.

## 1. Menus

Display text is the English localisation. "KD" = `KeysDisplay` string only (the editor itself handles the key). Labels that are not in the localisation file fall back to the key, e.g. "Find".

### 1a. File, Edit, Options, View, Help (StudioMode XML in `S/UI/StudioModePresets/MenuStrips/{ClassicScript,GameFlowScript,Lua,Tomb1Main}.xml`)

Columns: **CS** = ClassicScript (TR4 and TRNG, identical), **GF** = GameFlow (TR2 and TR3, identical), **TEN** = Lua, **T1M** = Tomb1Main.

| Menu | Item (order, " - " = separator) | Shortcut | Icon | Action | CS | GF | TEN | T1M |
|---|---|---|---|---|---|---|---|---|
| File | New File... | Ctrl+N | New_16 | `FileExplorer.CreateNewFile()` (see section 6) | Y | Y | Y | Y |
| File | - | | | | Y | Y | Y | Y |
| File | Save | Ctrl+S | Save_16 | Save the active tab (enabled only if content changed) | Y | Y | Y | Y |
| File | Save As... | none | none | `FormFileCreation` in SavingAs mode, then save (enabled when a tab exists) | Y | Y | Y | Y |
| File | Save All | Ctrl+Shift+S | SaveAll_16 | Save the most recently modified tab of every distinct file (enabled when any file is unsaved) | Y | Y | Y | Y |
| File | - | | | | Y | Y | N | N |
| File | Build Script... | F9 | Play_16 | Save All, then compile (section 8) | Y | Y | N | N |
| File | - | | | | Y | Y | Y | Y |
| File | Exit | Alt+F4 | Exit_16 | `IDE.RequestProgramClose()`, which closes the main window; `ProgramClosingEvent` asks every unsaved file Yes/No/Cancel | Y | Y | Y | Y |
| Edit | Undo / "Can't Undo" | KD Ctrl+Z | Undo_16 | Text changes dynamically, enabled via `CanUndo` | Y | Y | Y | Y |
| Edit | Redo / "Can't Redo" | KD Ctrl+Y | Redo_16 | Same, via `CanRedo` | Y | Y | Y | Y |
| Edit | - | | | | Y | Y | Y | Y |
| Edit | Cut, Copy, Paste | KD Ctrl+X, Ctrl+C, Ctrl+V | Cut_16, Copy_16, Clipboard_16 | `CurrentEditor.Cut/Copy/Paste` | Y | Y | Y | Y |
| Edit | - | | | | Y | Y | Y | Y |
| Edit | Find | KD "Ctrl+F / Ctrl+H" | Search_16 | Opens `FormFindReplace` pre-filled with the selection (section 7) | Y | Y | Y | Y |
| Edit | - | | | | Y | Y | Y | Y |
| Edit | Select All | KD Ctrl+A | none | `CurrentEditor.SelectAll()` | Y | Y | Y | Y |
| Options | Use New #INCLUDE Method (check) | none | none | Toggles `IDEConfiguration.UseNewIncludeMethod`, saves configs | Y | N | N | N |
| Options | Show Logs After Build (check) | none | none | Toggles `ShowCompilerLogsAfterBuild` | Y | Y | N | N |
| Options | - | | | | Y | Y | N | N |
| Options | Text Editor Settings... | none | Settings_16 | `FormTextEditorSettings` (section 9) | Y | Y | Y | Y |
| View | Restore Default Layout | none | none | Reset dock layout to the studio default (section 4) | Y | Y | Y | Y |
| View | - | | | | Y | Y | Y | Y |
| View | Content Explorer (check) | none | none | Toggle pane | Y | Y | N | Y |
| View | File Explorer (check) | none | none | Toggle pane | Y | Y | Y | Y |
| View | Reference Browser (check) | none | none | Toggle pane | Y | N | N | N |
| View | Compiler Logs (check) | none | none | Toggle pane | Y | Y | N | N |
| View | Search Results (check) | none | none | Toggle pane | Y | Y | Y | Y |
| View | - | | | | Y | Y | Y | Y |
| View | Tool Strip (check) | none | none | Toggles `ToolStrip.Visible` (not persisted) | Y | Y | Y | Y |
| View | Status Strip (check) | none | none | Toggles `StatusStrip.Visible` (not persisted) | Y | Y | Y | Y |
| Help | Scripting Documentation... | none | none | CS: opens `Resources/ClassicScript/TRNG Script Reference Manual.pdf` (silent no-op if missing). GF: `Resources/GameFlow/TRGameflow.pdf` | Y | Y | N | N |
| Help | tomb3 Extra Commands... | none | none | Opens `Resources/GameFlow/TRGameflow extra commands.pdf` (shown for TR2 as well as TR3) | N | Y | N | N |
| Help | Lua Basics... | none | none | Opens `https://github.com/MontyTRC89/TombEngine/wiki/Basics-of-Lua-Programming` | N | N | Y | N |
| Help | - (only where a doc item precedes it) | | | | Y | Y | Y | N |
| Help | About... | none | About_16 | `FormAbout(Resources.AboutScreen_800)`: title "About {ProductName}", draws "Version x (.NET y, 64-bit)", with links | Y | Y | Y | Y |

Notes:
- View-menu check state is refreshed on dock-panel content change and on visibility change (`UpdateViewMenu`).
- Options check items are re-synced from `IDEConfiguration` after settings apply (`UpdateSettings`).
- The Tool Strip and Status Strip toggles live in the View menu range `UICommand.ToolStrip..StatusStrip`.

### 1b. Document menu (DocumentMode XML in `S/UI/DocumentModePresets/MenuStrips/*.xml`)

The menu is inserted at position 2 when the active tab's editor type is recognised. DocumentMode comes from `FileHelper.GetDocumentModeOfEditor`:

| Editor type | DocumentMode |
|---|---|
| `ClassicScriptEditor` | ClassicScript |
| `StringEditor` | Strings |
| `LuaEditor` | Lua |
| `GameFlowEditor` | GameFlowScript |
| `Tomb1MainEditor` | Tomb1Main |
| any other (plain `TextEditorBase`) | PlainText |
| no tabs | None (menu hidden) |

| Item | Shortcut | Icon | Action | CS | GF | Lua | T1M | Plain | Strings |
|---|---|---|---|---|---|---|---|---|---|
| Convert > Tabs to Spaces | none | none | `Content = ConvertTabsToSpaces(Content, 4)` | Y | Y | Y | Y | Y | N |
| Convert > Spaces to Tabs | none | none | Same, spaces to tabs (width 4) | Y | Y | Y | Y | Y | N |
| - | | | | Y | Y | Y | Y | Y | N |
| Reindent Code | none | none | `TidyCode()` (section 5) | Y | N | Y | N | N | N |
| Trim Ending Whitespace | none | none | `TidyCode(true)` | Y | Y | Y | Y | Y | N |
| - | | | | Y | N | Y | N | N | N |
| Comment out Selected Lines | none | Comment_16 | Prefix with `CommentPrefix` | Y | Y | Y | Y | N | N |
| Uncomment Selected Lines | none | Uncomment_16 | Remove prefix | Y | Y | Y | Y | N | N |
| - | | | | Y | Y | Y | Y | N | N |
| Toggle Bookmark | Ctrl+B | Bookmark_16 | Toggle on the caret line | Y | Y | Y | Y | Y | N |
| Go to Previous Bookmark | Ctrl+, (KD "Ctrl+Comma") | PrevBookmark_16 | Wraps around | Y | Y | Y | Y | Y | N |
| Go to Next Bookmark | Ctrl+. (KD "Ctrl+Period") | NextBookmark_16 | Wraps around | Y | Y | Y | Y | Y | N |
| Clear All Bookmarks... | Ctrl+Shift+B | ClearBookmarks_16 | Yes/No prompt: "Are you sure you want to clear all bookmarks from the current document?" | Y | Y | Y | Y | Y | N |
| Go to Previous Section | Ctrl+Left | Left_16 | Previous grid tab; also selects the node in Content Explorer | N | N | N | N | N | Y |
| Go to Next Section | Ctrl+Right | Right_16 | Next grid tab | N | N | N | N | N | Y |
| - | | | | | | | | | Y |
| Clear Selected String | Delete | Eraser_16 | Sets the string cell to "NULL" | N | N | N | N | N | Y |
| - | | | | | | | | | Y |
| Remove Last String in Current Section | Ctrl+Delete | Trash_16 | See section 11 | N | N | N | N | N | Y |

### 1c. Editor context menus (`S/UI/DocumentModePresets/ContextMenus/*.xml`, class `S/ToolStrips/EditorContextMenu.cs`)

| Mode | Items in order |
|---|---|
| ClassicScript | Cut, Copy, Paste,  - , Comment out, Uncomment,  - , Toggle Bookmark (Ctrl+B),  - , "Type First Available ID if Applicable" (F1, Asterisk_16), "New File at Caret Position..." (Ctrl+F5, New_16) |
| GameFlow, Lua, Tomb1Main | Cut, Copy, Paste,  - , Comment out, Uncomment,  - , Toggle Bookmark (Ctrl+B) |
| PlainText | Cut, Copy, Paste,  - , Toggle Bookmark |
| Strings | Cut, Copy, Paste |

- The menu is assigned to the WPF `ElementHost` (text editors) or the editor control (string editor) on every UI update.
- Right-click moves the caret to the mouse position when there is no selection (`TextEditorBase.MoveCaretToMousePosition`).
- The three CS-only commands run in `ClassicScriptStudio.HandleDocumentCommands`:
  - `TypeFirstAvailableId` calls `editor.InputFreeIndex()`, which types the next free index for the current command via `GlobalParser.GetNextFreeIndex`.
  - `NewFileAtCaret` calls `CreateNewFileAtCaretPosition`: new-file dialog, then types `\n#INCLUDE "<path relative to the editor file's folder>"` at the caret with autocomplete suppressed.

### 1d. Tab context menu (`S/Controls/EditorTabControl.cs`)
- Items: Save, Close,  - , Open Containing Folder. The Save, Close and Open Containing Folder icons are Save_16, Delete_16 and ForwardArrow_16.
- Right-click selects the tab and shows the menu on that tab.
- Open Containing Folder calls `SharedMethods.OpenInExplorer(filePath)`.

## 2. Toolbar (`S/UI/StudioModePresets/ToolStrips/*.xml` then `S/UI/DocumentModePresets/ToolStrips/*.xml`)

All buttons are icon-only `ToolStripButton`, with the localised text as the tooltip. The exception is Build, a `ToolStripDropDownButton` showing icon and text with no arrow.

### 2a. Studio part

| # | Button | Icon | Tooltip | Action | CS / GF | TEN / T1M |
|---|---|---|---|---|---|---|
| 1 | New File | New_16 | "New File..." | Same as the File menu | Y | Y |
| 2 | - | | | | Y | Y |
| 3 | Save | Save_16 | "Save" | | Y | Y |
| 4 | Save All | SaveAll_16 | "Save All" | | Y | Y |
| 5 | - | | | | Y | Y |
| 6 | Undo | Undo_16 | "Undo" / "Can't Undo" (dynamic) | | Y | Y |
| 7 | Redo | Redo_16 | "Redo" / "Can't Redo" (dynamic) | | Y | Y |
| 8 | - | | | | Y | Y |
| 9 | Cut | Cut_16 | "Cut" | | Y | Y |
| 10 | Copy | Copy_16 | "Copy" | | Y | Y |
| 11 | Paste | Clipboard_16 | "Paste" | | Y | Y |
| 12 | - | | | | Y | N |
| 13 | Build Script... (wide, icon plus text) | Play_16 | text label | Build | Y | N |

### 2b. Document part (appended after the studio part)

| DocumentMode | Buttons |
|---|---|
| ClassicScript, GameFlow, Lua, Tomb1Main |  - , Comment (Comment_16), Uncomment (Uncomment_16),  - , Toggle Bookmark (Bookmark_16), Prev Bookmark (PrevBookmark_16), Next Bookmark (NextBookmark_16), Clear Bookmarks (ClearBookmarks_16) |
| PlainText |  - , the four bookmark buttons only |
| Strings |  - , Prev Section (Left_16), Next Section (Right_16),  - , Clear String (Eraser_16),  - , Remove Last String (Trash_16) |

Toolbar tooltip texts are the English localisation strings from section 1.

## 3. Keyboard shortcuts

### 3a. Menu and toolbar (defined in `S/UI/UIKeys.cs`, assigned via XML `Keys=`)

| Shortcut | Command |
|---|---|
| Ctrl+N | New File |
| Ctrl+S | Save |
| Ctrl+Shift+S | Save All |
| F9 | Build |
| Alt+F4 | Exit |
| Ctrl+B | Toggle Bookmark (menu and context menu) |
| Ctrl+, | Previous Bookmark |
| Ctrl+. | Next Bookmark |
| Ctrl+Shift+B | Clear Bookmarks |
| Ctrl+Left | Strings: previous section |
| Ctrl+Right | Strings: next section |
| Delete | Strings: clear selected string |
| Ctrl+Delete | Strings: remove last string |
| F1 | CS: type first available ID (context menu) |
| Ctrl+F5 | CS: new file at caret (context menu) |

### 3b. Editor-level handlers written in the repo

| Where | Shortcut | Behaviour |
|---|---|---|
| `S/Bases/StudioBase.cs` `TextEditor_KeyDown` | Ctrl+F and Ctrl+H (both) | Open Find and Replace with the selected text |
| `ClassicScriptEditor.TextEditor_KeyDown` | F12 | Definition lookup. If a hover tooltip is open, uses the hovered word. Otherwise uses the word at the caret. Directive words starting `#` map to Directive; numerics map to Decimal |
| `ClassicScriptStudio.TextEditor_KeyDown` | F5 (without Ctrl) | Open the `#INCLUDE` file on the caret line. Error box "Couldn't find the target file." if missing |
| `ClassicScriptStudio.TextEditor_MouseDoubleClick` | Ctrl + left double-click | Same include opening |
| `ClassicScriptEditor.TextArea_TextEntering` | Ctrl+Space | Force the autocomplete window (the space is swallowed) |
| `GameFlowEditor` | Ctrl+Space | Autocomplete of all GameFlow keywords |
| `Tomb1MainEditor` | Ctrl+Space | Schema-based completion, only valid when the caret is at end of a word or in whitespace |
| `TextEditorBase.PreviewMouseWheel` | Ctrl + wheel | Zoom (step 15, min 25, max 400, base 100) |
| `TextEditorBase.HandleAutoClosing` | typing `(`, `{`, `[`, `"` | Auto-close (section 5). Typing the closing char over an identical next char skips it |
| `StringEditor.ProcessCmdKey` | Ctrl+Z, Ctrl+Y (when not in cell edit) | Grid undo/redo |
| `ExtendedDarkDataGridView.ProcessCmdKey` | Ctrl+X, Ctrl+C, Ctrl+V (not editing) | Cell cut, copy, paste |
| `ExtendedDarkDataGridView.ProcessCmdKey` | Ctrl+C (editing) | Copy from the editing textbox |
| `ExtendedDarkDataGridView.ProcessCmdKey` | Delete (while editing) | Swallowed, so Delete does not clear the cell |
| `StringEditor.OnMouseWheel` | Ctrl + wheel | Zoom (same limits) |
| `FileExplorer.treeView_KeyDown` | Enter | Open selected file |
| `FileExplorer.treeView_KeyDown` | F2 | Rename |
| `FileExplorer.treeView_KeyDown` | Delete | Delete (recycle bin) |
| `FileExplorer` context menu | F2 and Delete | Shown as shortcut keys on the Rename and Delete items |
| Main `FormMain.OnKeyDown` | F3 | Opens the project folder in Explorer (not studio) |

### 3c. Inherited from AvalonEdit

These are inherited from `ICSharpCode.AvalonEdit 6.0.1.278` (`Libs/ICSharpCode.AvalonEdit.dll`) and are not defined in the repo, so the list is an unverified recap of the library's behaviour. The editors are subclasses of `TextEditor` and also inherit Undo/Redo, clipboard and Select All, indent/dedent on Tab/Shift+Tab, word-wise navigation, Home/End, Ctrl+Home/End, Insert overwrite, mouse selection, drag/drop text and the standard AvalonEdit key bindings. The CompletionWindow supplies Up/Down/Enter/Tab/Esc.

## 4. Panes and tool windows (`S/ToolWindows/*`; layouts in `SH/DefaultLayouts.cs`)

The docking framework is `DarkUI.Docking.DarkDockPanel`:
- Dragging (message filters `DockContentDragFilter` and `DockResizeFilter`), splitter resize, tab groups and a close "x" are DarkUI behaviours.
- The dock layout is saved per studio into `TombIDEConfiguration.xml` on `ProgramClosingEvent`: `CS_DockPanelState`, `GFL_DockPanelState`, `T1M_DockPanelState`, `Lua_DockPanelState` (`SH/IDEConfiguration.cs`).
- Toggling via View adds the pane (to its `DefaultDockArea`) or removes it.

| Pane (serialization key) | Purpose | Default area (class) | Default layout position and size | CS | GF | TEN | T1M |
|---|---|---|---|---|---|---|---|
| `EditorTabControlDocument` | The document area with the tab strip | Document | Document region, size 0x0 (fill) | Y | Y | Y | Y |
| `ContentExplorer` | Outline tree with a search box "Search Content..." (section 5) | Left | Left region 250x300 | Y | Y | N (menu item absent, layout absent) | Y |
| `FileExplorer` | Script-folder tree (section 6) | Right | Right region 250x300 | Y | Y | Y | Y |
| `ReferenceBrowser` | CS reference data tables | Bottom | Bottom region 300x200, tab group `[ReferenceBrowser, CompilerLogs, SearchResults]`, visible `ReferenceBrowser` | Y | N | N | N |
| `CompilerLogs` | Read-only RichTextBox of build output. "ERROR:" is coloured red and "Completed compilation" light green; auto-scrolls to the bottom | Bottom (size 400x200) | In the CS bottom group | Y | Y (toggle only) | N | N |
| `SearchResults` | Find All results tree | Bottom (size 400x200) | In the CS bottom group | Y | Y (not in layout, auto-added) | Y (not in layout) | Y (not in layout) |

Layout summary:
- GF and T1M default layouts: Document + Left `ContentExplorer` 250x300 + Right `FileExplorer` 250x300.
- Lua default layout: Document + Right `FileExplorer` only.
- GF View menu lacks Reference Browser. T1M and Lua View menus lack Compiler Logs and Reference Browser.
- `SearchResults` is auto-added to Bottom and made visible when Find All runs (`FormFindReplace_FindAllPerformed`).
- `CompilerLogs` is auto-added to Bottom when a build finishes, subject to the section 8 rules.
- `DummyLayout` (Document, Left ContentExplorer, Right FileExplorer, Bottom SearchResults) is used internally to initialise the dock panel before applying the saved layout.

**ContentExplorer** (`S/ToolWindows/ContentExplorer.cs`):
- Rebuilt on every content-changed worker run. The `ContentNodesProviderBase` background worker takes the filter text from a `SearchTextBox`.
- Click navigates via `CurrentEditor.GoToObject(text, tag)`.
- Per-mode providers:

| Mode | Tree |
|---|---|
| ClassicScript | Roots Sections, Levels, Includes, Defines (empty roots removed). Sections excludes "Level" and only known section names. Levels from `Name=` lines. Includes from `#INCLUDE "..."`. Defines from `#DEFINE NAME VALUE` |
| GameFlow | Roots Sections (known, excluding LEVEL and END) and Levels (from `LEVEL:` lines) |
| Tomb1Main | Flat list of level titles. From `"title": "..."`, or from comment lines `// 3: Name` or `// Level 3. Name` (`Patterns.LevelCommentName`) |
| Strings | Section headers; click selects that section tab (`GoToObject` matches `[name]`) |
| Lua, PlainText | None |

**SearchTextBox**:
- It is a `DarkTextBox` with a placeholder label that hides on focus and re-shows when empty on leave.
- Placeholder strings are "Search Content...", "Search References...", plus unused "Search Functions..." and "Search Files...".

**ReferenceBrowser** (CS only):
- Left tree has 10 nodes, in this order: Mnemonic Constants, Enemy Damage Values, Keyboard Scancodes, OCB List, Old Commands List, New Commands List, Sound (SFX) Indices, Moveable Slot Indices, Static Object Indices, Variable Placeholders.
- Right pane is a search box plus a read-only grid loaded from `Resources/ClassicScript/<Name>.xml` (`DefaultPaths.ReferencesDirectory`).
- Mnemonic Constants additionally gets plugin mnemonics via `MnemonicData.AddPluginMnemonics`.
- The text filter is a `LIKE` over all columns, tab-joined, with `%` and `*` stripped.
- Friendly column headers: Decimal Value, Hexadecimal Value, Macro, Argument N (range), Variable, Description, Sounds.
- Right-click on a cell shows a context menu with Copy (copies the cell value).
- Double-click on a row opens `FormReferenceInfo` for these node types:

| Node | Column used | Reference type |
|---|---|---|
| Mnemonic Constants | col 2 | MnemonicConstant |
| Old Commands | col 0 | OldCommand |
| New Commands | col 0 | NewCommand |
| OCB List | col 0 | OCB |

**FormReferenceInfo** (`S/Forms/FormReferenceInfo.cs`; opened from F12, hover or double-click):
- A modeless, single instance that is hidden rather than closed.
- Each looked-up keyword gets a tab named UPPERCASE. Re-lookup selects the existing tab.
- Body text is `RddaReader.GetKeywordDescription` from `Resources/ClassicScript/Descriptions/*.rdda` (Mnemonic Constants, NEW Commands, OCBs, OLD Commands).
- Empty result: message "No description found for the X flag.", or "Couldn't identify the hexadecimal/decimal value for the given context.", and the tab is discarded.
- Middle-click closes a tab. Window title is "Information about X".
- Two checkboxes, persisted in `IDEConfiguration`: "Keep this window always on top" (`InfoBox_AlwaysOnTop`, default true) and "Close all tabs after window closes" (`InfoBox_CloseTabsOnClose`, default false).

**FormNGCompilingStatus** (`S/Forms/FormNGCompilingStatus.cs`) has "Compiling NG Script..." and "DEBUG MODE" label modes. It is not referenced by any studio code on this branch (unused).

## 5. Editor features per language

Base class `TL/TombLib.Scripting/Bases/TextEditorBase.cs` is an AvalonEdit `TextEditor` subclass used by all four. Common behaviours:
- Content-changed worker (300 ms debounce) compares the editor against the file and sets `IsContentChanged`, which drives the `*` on the tab and enabling Save.
- Backup file `<file>.backup` is written while dirty and deleted on save, on equality, or on dispose. It is used for session restore (section 12).
- Bookmarks are a tinted line highlight (`BookmarkRenderer`, ARGB(40,128,128,255) full-width) and are persisted as line numbers in `<file>.bkmrk`. The sidecar is deleted when no bookmarks remain, and restored on load.
- Error hover tooltip text is "Error:\n<message>", drawn with a red zig-zag underline (`ErrorRenderer`, ARGB 192,255,0,0).
- Zoom via Ctrl+wheel scales `FontSize = DefaultFontSize * zoom / 100`.
- Default look: current-line highlight, a 1px SteelBlue selection border, scroll below document allowed, line numbers.
- Auto-close pairs `(` `)`, `{` `}`, `[` `]`, `"` `"` with skip-over. Quotes are not auto-closed if the next char is already `"`.
- Comment out/uncomment uses a per-language `CommentPrefix` and preserves leading whitespace; blank lines are left alone.
- "Convert" uses tab width 4.
- `TidyCode` base = trim trailing whitespace.
- Syntax highlighting and colour schemes are per language. Scheme groups (what the settings page exposes):

| Language | Scheme groups |
|---|---|
| CS | Sections, Values, References, StandardCommands, NewCommands, Comments, Background, Foreground |
| GF | Comments, Sections, SpecialProperties, Properties, Constants, Values, Background, Foreground |
| Lua | Comments, Values, Statements, Operators, SpecialOperators (UI present but disabled; editor loads `Configs/TextEditors/ColorSchemes/Lua/Default.xml` XSHD with a fixed #202020 background and white foreground) |
| T1M | Comments, Constants, Collections, Properties, Values, Strings, Background, Foreground |

| Feature | ClassicScript (TR4, TRNG) | GameFlow (TR2, TR3) | Lua (TEN) | Tomb1Main (TR1/TR2X/TR3X) |
|---|---|---|---|---|
| Editor class, ext, comment | `ClassicScriptEditor`, `.txt`, `;` | `GameFlowEditor`, `.txt`, `//` | `LuaEditor`, `.lua`, `--` | `Tomb1MainEditor`, `.json5`, `//` |
| Completion triggers | New line: when the line has exactly one typed char, list = all old commands + new commands (`Name=`), sections (`[Name]`), `#INCLUDE `, `#DEFINE `, `#FIRST_ID `. After space following `=`, `,`, `_`, `+`, `-`, `*`, `/`: argument values (mnemonic constants matching the `(prefix_...)` hint, or ENABLED/DISABLED). On typing `_` or Ctrl+Space with no context: mnemonic constants starting with the word. On `"` in an `#INCLUDE` line: file picker listing all `*.txt` under the script folder except the current one. Ctrl+Space forces. Suppressed while `SuppressAutocomplete` | New line with 1 typed char, or Ctrl+Space: all section keywords + special properties + properties (each inserted as `KEY: `) + constants | None (`Autocomplete` is an empty TODO class) | On `"`, or on an empty line with 1 letter, or on `""`, or Ctrl+Space: JSON-schema-driven (`gameflow.schema.json`) properties/definitions plus `true`/`false`/`null`. Filtering: prefix with quote, prefix, then contains; the list closes itself when no matches remain |
| Hover / tooltips | Hovering a command, section header, `#directive`, mnemonic constant, hex or decimal value: "For more information about the "X" {type}, Press F12." For constants with a flag context: `{name}\n{hex}\n{decimal}` plus the F12 hint. Hover is suppressed on lines that have an error | Error tooltip only | Error tooltip only | Schema property hover: `"name"\nType: ...\n\n<description>` (from the JSON schema) |
| Signature / argument hint | Status-bar `SyntaxPreview`: shows the command syntax (from `CommandParser.GetCommandSyntax`, with Customize/Parameters subcommand handling) with the current argument bold and underlined. Syntax-colour matches the CS scheme | None | None | None |
| Go to definition / info | F12 opens `FormReferenceInfo` (see section 4). Include opening via F5 or Ctrl+double-click | None | None | None |
| Find references | None | None | None | None |
| Error detection | Live, 500 ms idle (toggle `LiveErrorUnderlining`): invalid section name; NG string without index (message "NG string must start with an index.\n\nExample:\n0: First String\n1: Second String"); invalid command; command in wrong section; misplaced `>`; invalid argument count; empty arguments. Skipped inside Strings sections; ExtraNG lines checked for the `N:` prefix | None | None | Live, only when engine version is 4.8 or later: properties and constants removed in a later version produce an error naming the version |
| Auto-close defaults | Brackets and quotes on; parentheses and braces forced off in constructor | All off | Parens, braces, brackets, quotes all on | Braces, brackets and quotes on; parentheses off. With `AutoAddCommas` the closer inserted is `},` or `],` |
| Bracket auto-spacing | None | None | None | Pressing Enter between `{}` or `[]` inserts an extra line and indent |
| Folding | None found on this branch | None | None | None |
| Tidy / reformat | Reindent: `CodeCleaner`, which applies pre/post `=` spacing, pre/post `,` spacing and optional space reduction per the `Tidy_*` settings, then trims trailing whitespace; Trim only: trims | Trim only (Reindent absent from the menu) | Reindent = trim (`BasicCleaner`) | Trim only |
| Bookmarks, zoom, comment/uncomment | Yes (shared base) | Yes | Yes | Yes |
| Section separators | `SectionRenderer` draws a 0.5px grey line above each `[Section]` header, toggle `ShowSectionSeparators` | None | None | None |
| Content-explorer navigation | `GoToObject` (scroll and select the line) | Same | None | Same (by level title) |
| IDE hooks | `TryAddNewPluginEntry` etc. (section 10) | rename + presence | language file only | rename + presence |

CS vs TRNG editor behaviour is identical. Only the build differs (section 8).

Other editor details:
- The CS editor ignores errors for text with no `[Section]` header, in that it skips the wrong-section check.
- CS keyword counts: 54 new commands, 40 old commands, 10 sections (Language, Level, Options, PCExtensions, PSXExtensions, Title, Strings, PSXStrings, PCStrings, ExtraNG).
- GF sections: END, OPTIONS, TITLE, FRONTEND, GYM, LEVEL, SEQUENCE, DEMOLEVEL, GAME_STRINGS, PC_STRINGS, PSX_STRINGS. Special properties: DESCRIPTION, GameStrings, PCGameStrings, PSXGameStrings.

## 6. File explorer (`S/ToolWindows/FileExplorer.cs`, forms in `S/Forms`)

**Root and filters:**
- The tree root is the project script directory (`Project.GetScriptRootDirectory()`), with recursive `FileSystemWatcher` and folder watcher; the tree refreshes on create, delete, rename.
- Expand state and selection are preserved across refresh.
- Per-studio file filter and comment prefix:

| Studio | Filter | New-file header comment prefix | Excluded folder |
|---|---|---|---|
| CS | `*.txt` | `;` | none |
| GF | `*.txt` | `//` | none |
| T1M | `*.json5` | `//` | none |
| TEN | `*.lua` | `--` | `Scripts\Engine` (suffix-matched; also ignored by Open, Changed, Created, Deleted, Renamed handlers and by the Save As and New File dialogs) |

**Open behaviour:**
- Double-click or Enter opens the file. Folders do nothing on open (`ExpandOnDoubleClick` is false).
- The extension must match the filter.

**Context menu** (order and enable rules):

| Item | Enabled when |
|---|---|
| New File... | always |
| New Folder... | always |
| - | |
| View in Default Editor | selection is a file (opens the default editor type: Strings for string files, else Text) |
| View Code | selection is a file (opens as `EditorType.Text`, i.e. a plain text/CS editor) |
| - | |
| Rename Item... (F2) | enabled unless root node, `script.txt`, or `english.txt` |
| Delete Item (Delete) | same rule |
| - | |
| Open Item in Explorer | any selected node (`SharedMethods.OpenInExplorer`) |

**Protected items:** the root node, `<root>\script.txt` and `<root>\english.txt` (case-insensitive path equality) cannot be renamed or deleted. Nothing else is protected.

**New file dialog** (`FormFileCreation`):
- Title "Creating New File..." (Save As reuses it with "Saving As...", labels "Where to Save:" and button "Save").
- Contents: a folder tree (all folders expanded, excluded nodes removed) with the initial selection set to the explorer's current folder (or root); a "File Name:" box defaulting to "untitled" with all text selected; a "File Format:" combo (`.txt`, `.json5`, `.lua`) defaulting from the studio's filter (json5 index 1, lua index 2, else txt).
- Validation: `PathHelper.RemoveIllegalPathSymbols`, trim. It errors on empty ("Invalid file name.") or a name that already exists case-insensitively in the target folder ("A file with the same name already exists in that directory."). The file is created empty immediately.
- `FileExplorer.CreateNewFile` writes the header `"{CommentPrefix} FILE: {path relative to root}\n"` into the new file and opens it.
- Returns the path (used by "New File at Caret Position...").

**New folder dialog** (`FormFolderCreation`, title "Creating New Folder..."): same tree, "Folder Name:" defaulting to "New Folder". Duplicate message "A folder with the same name already exists in that directory.". It creates the directory in the explorer handler after OK.

**Rename dialog** (`FormRenameItem`, "Rename Selected Item"):
- "Name:" is pre-filled with the name without extension and the extension is preserved.
- It validates the illegal-character-stripped name. An unchanged name cancels. It uses `File.Move` or `Directory.Move`, and errors are shown in a message box.
- Open tabs of the file are retargeted via `RenameDocumentTabPage` (`FileRenamed` to `EditorTabControl`).

**Delete:**
- Confirm "Are you sure you want to move the "X" file into the recycle bin?" or "...folder and all its contents into the recycle bin?" with the title "Are you sure?".
- It uses `Microsoft.VisualBasic.FileIO.FileSystem` with `RecycleOption.SendToRecycleBin` and `UIOption.AllDialogs`.
- Tabs whose file no longer exists and is unmodified are closed (`CloseInvalidTabPages`). Modified ones stay.

**Drag and drop:** none in the file explorer or tab control. `EditorTabControl.AllowDrop = true` has no handlers. `treeView.MaxDragChange = 20` is set but unused.

**External change handling:**
- `FileChanged` events (NotifyFilter `LastWrite | FileName`) are queued only when the main window is not foreground (`IsMainWindowFocued` is false).
- A `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)` in `FormMain` runs `EditorTabControl.TryRunFileReloadQueue()` when the window regains focus. For each affected open tab whose content differs from disk, one Yes/No prompt: "The file "{0}"\n\nhas been modified in another program.\nWould you like to reload it?" (title "Reload?"). Yes reloads the content. No re-runs the changed worker, marking the tab dirty.

**Editor-type detection when opening** (`S/Helpers/EditorTypeHelper.cs`, `FileHelper.cs`):

| Project | File | Editor |
|---|---|---|
| TR1, TR2X, TR3X | `.json5` | Tomb1Main editor (other files: plain text) |
| TombEngine | `.lua` | Lua editor (other files: plain text) |
| TR2, TR3 | `.txt` | GameFlow editor |
| TR4, TRNG | `.txt` containing any of the sections `PSXExtensions`, `PCExtensions`, `Language`, `Options`, `Title`, `Level` | ClassicScript editor |
| TR4, TRNG | `.txt` containing `[Strings]`, `[PSXStrings]`, `[PCStrings]` or `[ExtraNG]` | StringEditor when type is Strings (the default type for such files), else ClassicScript editor ("View Code") |
| TR4, TRNG | other `.txt` | Plain text editor, replaced by `ClassicScriptEditor` via `PlainTextTypeOverride` |
| TR4, TRNG | any other extension | Not opened |

- Tab title is `<filename>` for Text-type editors, `<filename> [Strings]` for string editors, with `*` when dirty.
- The same file can be open as two tabs (Text and Strings). Editing in one syncs the content to the sibling on tab switch, save, close or `EnsureTabFileSynchronization`.

## 7. Find and replace (`TL/TombLib.Scripting/Forms/FormFindReplace.cs`)

The dialog is a single, modeless, fixed-size "Find & Replace" window. It is hidden, not closed, and the initial text is applied only when it was hidden. Ctrl+F and Ctrl+H open the same dialog.

**Controls:**
- "Find:" and "Replace:" textboxes.
- Buttons: Find, Find All, `<` and `>` (find prev/next), Replace, Replace All, and `<`/`>` for replace-prev/next.
- "Search Direction" group: Down (default) / Up.
- "Mode" group: Normal (default) / Regular Expressions.
- "Options" group: Case Sensitive, Match Whole Words.
- "Where To Look" group: Current Document (default) / All Opened Tabs.
- A coloured status label.

**Semantics:**
- Search is regex-based. Normal mode escapes the pattern. Case-insensitive unless Case Sensitive is ticked. Whole words wraps in `\b...\b`.
- A pattern starting with `*` becomes empty, which matches everywhere.
- Next/previous searches from the selection end/start. When no matches remain in the document it reports at the document edge and moves the caret to the start/end.
  - Warnings are yellow, e.g. "Reached the end of the document with no more matches found.", "Reached the start of the first tab document...", "Reached the end of the last tab document...".
  - Errors are red, e.g. "Invalid input.", "No matches found in the current document.", "Unsupported document.", "No matches found.".
  - Success is green, e.g. "N matches found in the current document." (all-tabs mode adds "M in all tabs combined.").
- All-Tabs scope hops tabs in order. Non-text tabs (string editor) are skipped.
- Replace replaces the selected match (Normal literal; Regex applies `Regex.Replace` to the selection so captures work), then moves on.
- **Replace All:**
  - Current scope: replaces the whole document through the selection/undo stack.
  - All-Tabs scope: asks "Are you sure you want to replace all matching items across all tabs?" (title "Are you sure?").
  - The status line shows "Replaced N matches."
  - The shell's `FormFindReplace` is constructed with the `EditorTabControl`, so a lone `TextEditorBase` is not used in the studio.
- **Find All:**
  - Builds a result source per file: file path, and for each match the line number, line text, matched text and the occurrence index within the line.
  - The shell raises `FindAllPerformed`, which adds `SearchResults` to Bottom if missing, makes it the visible tab and fills it.
  - The status label is "N matches found in the current document." or "N matches found in M tabs."

**Search Results pane** (`S/ToolWindows/SearchResults.cs`):
- Root node per file: "{path} (Match count: {n})", expanded. Child node: "(Line: {n}) {line text}".
- Double-click on a child selects the Text-type tab of that file, selects the matching segment (re-matched within the line), and scrolls to the line. The root node ignores double-click.
- It is cleared on each Find All. There is no "Replace in results".

## 8. Build / compile behaviour

All studios first run Save All.

| Game | Studio behaviour |
|---|---|
| TR4 | `TR4Compiler.Compile(scriptRoot, engineRoot)` (`TL/TombLib.Scripting.ClassicScript/Utils/TR4Compiler.cs`). Copies all non-`.backup` files from the script folder to `TIDE/DOS/TR4` (dir tree preserved; `.txt` files are normalised by stripping ` =` space-before-equals, trailing whitespace trimmed, written as Windows-1252). Runs `DOSBox.exe` (from `TIDE/DOS`, `-noconsole`) with `mount C 'TIDE/DOS/TR4'`, `C:`, `script script.txt >> logs.txt`, `exit`, and waits. Reads `logs.txt` as the log text. Copies `Script.dat` and `English.dat` (if produced) into the project engine folder, overwriting. Then deletes everything in the DOS TR4 folder except `SCRIPT.EXE` and `DOS4GW.EXE`. Throws if the compiler path contains `'`. Logs go to CompilerLogs; the pane is auto-shown (bottom, made visible) if `ShowCompilerLogsAfterBuild` is true. Exceptions show an error box |
| TRNG | `NGCompiler.Compile(scriptRoot, engineRoot, UseNewIncludeMethod)`. Requires the Windows libraries (`mscomctl`, `richtx32`, `picformat32`, `comdlg32`); if missing, runs the library-registration executable and fails with "The required libraries are not registered." if that cannot run. Copies the script folder to `TIDE/NGC/VGE/Script` (after deleting the old copy, same `.txt` normalisation, `.backup` skipped). If `UseNewIncludeMethod` is on, `#include "file"` lines in `Script.txt` are expanded recursively, with `; // // // // <FILE> // // // //` marker comments and loop guards, before compiling. Runs `NG_Center.exe "...\Script.txt" -Log -NoMsgBox -NoWait -Concise` and waits. Fixes the log: replaces the VGE path with the project engine path and the typo "ERROR: unknonw " with "unknown". Success is "no `ERROR:` in the log". Copies `Script.dat` and `English.dat` to the project engine folder. Reads `VGE/LastCompilerLog.txt` into CompilerLogs. On failure shows the message box "Script compilation yielded an error. Please check the logs." and force-shows CompilerLogs even if the option is off |
| TR2 (classic) and TR3 (below 2.0) | `ScriptCompiler.ClassicCompile(scriptRoot, engineRoot\data, isTR3, pause = ShowLogsAfterBuild)`. Copies all non-`.backup` files into `TIDE/GFL`. Writes `compile.bat` with `gameflow -Game 2|3` plus `@pause` when the option is on. Runs the batch (a visible console that pauses), and waits. If `tombpc.dat` exists, copies it to `engineRoot\data\tombpc.dat` (success). Cleans the folder except `gameFlow.exe`. UI log text: "Script compiled successfully!" or "ERROR: Couldn't compile script.", placed in the CompilerLogs pane; the pane is not auto-shown here |
| TR3 with engine EXE product version at least 2.0.0.0 | `ScriptCompiler.CompileTR3Version2Plus(scriptRoot, engineRoot\data, pause)`. Same pattern in `TIDE/GF3` with `TRGameFlow Script.txt`. It reads `Script.dat` and copies it as `tombpc.dat`. Cleans the folder except `TRGameFlow.exe` |
| TombEngine | No build (menu item absent; `Build()` is a no-op) |
| TR1X/TR2X/TR3X | No build (menu item absent; `Build()` is a no-op) |

- The engine version is read from `Project.GetEngineExecutableFilePath()` via `FileVersionInfo.ProductVersion`.
- There is no "Build and Play" in the Scripting Studio. The only play-related thing is the Play_16 icon on the Build button.
- Errors (exceptions) are shown with a `DarkMessageBox` titled "Error".

## 9. Settings (stored via `XmlUtils` XML)

**Storage locations** (`GlobalPaths.cs`, `ConfigurationBase.cs`):
- Per-language editor config: `<ProgramDir>/Configs/TextEditors/<name>.xml` where name is `ClassicScriptConfiguration.xml`, `GameFlowScriptConfiguration.xml`, `LuaConfiguration.xml`, `Tomb1MainConfiguration.xml`.
- Colour schemes: `<ProgramDir>/Configs/TextEditors/ColorSchemes/<Lang>/<name><ext>` where Lang is ClassicScript, GameFlowScript, Lua, Tomb1Main with extensions `.cssch`, `.gflsch`, `.luasch`, `.t1msch` (shipped: Monokai, NG_Center, Obsidian, VS15 for CS, GF and T1M; Lua ships only `Default.xml`).
- Global IDE config: `<ProgramDir>/Configs/TombIDEConfiguration.xml` (`SH/IDEConfiguration.cs`).
- Config load falls back to a fresh default object on any exception.

**Per-language fields (`TextEditorConfigBase`):**

| Option | Type | Default | CS | GF | Lua | T1M |
|---|---|---|---|---|---|---|
| FontSize (UI shows value minus 4, range 4..32, i.e. stored 8..36) | double | 16 (UI 12) | Y | Y | Y | Y |
| FontFamily (installed-fonts combo) | string | Consolas | Y | Y | Y | Y |
| UndoStackSize (16..1024) | int | 256 | Y | Y | Y | Y |
| AutocompleteEnabled ("Enable autocomplete") | bool | true | Y | Y | disabled in UI | Y |
| LiveErrorUnderlining | bool | true | Y | not in UI | not in UI | not in UI |
| AutoCloseParentheses | bool | true (forced false for CS, GF, T1M in constructors) | not in UI | not in UI | Y | not in UI |
| AutoCloseBraces | bool | true (forced false for CS and GF) | not in UI | not in UI | Y | Y |
| AutoCloseBrackets ("Auto close brackets [ ]") | bool | true (GF false) | Y | not in UI | Y | Y |
| AutoCloseQuotes | bool | true (GF false) | Y | not in UI | Y | Y |
| WordWrapping | bool | false | Y | Y | Y | Y |
| HighlightCurrentLine | bool | true | Y | Y | Y | Y |
| ShowLineNumbers | bool | true | Y | Y | Y | Y |
| ShowVisualSpaces / ShowVisualTabs | bool | false | Y | Y | Y | Y |
| SelectedColorSchemeName | string | "VS15" | Y | Y | not applied | Y |
| ShowSectionSeparators | bool | true | CS only | | | |
| Tidy_PreEqualSpace ("Insert spaces" before `=`) | bool | false | CS only | | | |
| Tidy_PostEqualSpace | bool | true | CS only | | | |
| Tidy_PreCommaSpace | bool | false | CS only | | | |
| Tidy_PostCommaSpace | bool | true | CS only | | | |
| Tidy_ReduceSpaces ("Reduce the amount of spaces") | bool | true | CS only | | | |
| AutoAddCommas ("Auto add commas ','") | bool | true | | | | T1M only |

The StringEditor reuses the CS config for font, family and undo size. `StringEditorDefaults` (12 / Consolas / 256) is unused by settings.

**Global IDE config fields relevant to the Studio** (`IDEConfiguration`, default in parentheses):
- `UseNewIncludeMethod` (true), `ShowCompilerLogsAfterBuild` (true), `ReindentOnSave` (false, unused).
- `InfoBox_AlwaysOnTop` (true), `InfoBox_CloseTabsOnClose` (false).
- `CS_DockPanelState` (`ClassicScriptLayout`), `GFL_DockPanelState` (`GameFlowScriptLayout`), `T1M_DockPanelState` (`Tomb1MainLayout`), `Lua_DockPanelState` (`LuaLayout`).
- `VSCodePath`, `DoNotAskToInstallLuaExtension` (VS Code integration for TEN).
- Window and project fields (`IDE_OpenMaximized`, `IDE_WindowSize`, etc.) are main-window, not Studio.

**Settings dialog (`FormTextEditorSettings`, "Text Editor Settings"):**
- Left tree with 4 nodes: "TR4 / TRNG Script", "TR2 / TR3 Script", "TR1X / TR2X Script", "Lua". The node matching the active studio is pre-selected.
- Right pane: one settings page per language, each with a live read-only preview editor containing sample text, plus a colour-scheme editor.
- Colour scheme editor:
  - Per-group colour button (a colour dialog), with a right-click context menu for Bold and Italic.
  - A schemes combo, "~UNTITLED" for unsaved edits, and a Save button (prompts a scheme name, validates no duplicate, writes the scheme file).
  - Delete scheme moves it to the recycle bin and is disallowed for the last scheme.
  - Import scheme (OpenFileDialog filter e.g. "Classic Script Scheme|*.cssch") copies it into the schemes folder.
  - Open schemes folder launches Explorer.
- Buttons: "Apply" (also closes: it is `DialogResult.OK`, and the AcceptButton), "Cancel", and "Reset settings to default" for the selected language (confirm "Are you sure you want to reset all settings for the selected language to default?", title "Reset?").
- Applying re-creates `ConfigurationCollection` and calls `ApplyUserSettings` on all open editors. For CS it also reloads the status-bar syntax preview.

## 10. IDE automation (events on `IDE.Instance`, defined in `SH/IDE.cs`; events marshal to the UI thread)

| Event / request | Raised by | CS (TR4/TRNG) | GF (TR2/TR3) | T1M | Lua (TEN) |
|---|---|---|---|---|---|
| `ProgramClosingEvent` (`CanClose` result via `IDE.CanClose()`) | Main window close path | Studio asks `AskSaveAll` (Yes/No/Cancel per modified file); saves the dock state to `IDEConfiguration` | same | same | same |
| `RequestProgramCloseEvent` | Studio Exit menu | Main form calls `Close()` | | | |
| `ScriptEditor_AppendScriptEvent(ScriptGenerationResult)` | `SectionLevelList.OnLevelAdded` after creating a level | Appends `"\n"+GameFlowScript+"\n"` at the end of `Script.txt` and scrolls to the end | Appends to the root `Script.txt` | Ignored (generator for TRX is a TODO) | Appends `Gameflow.lua` text; inserts `LanguageScript` into `Strings.lua`; creates generated files (e.g. `Levels\<name>.lua` with LevelFuncs stubs), restricted to paths under the script root |
| `ScriptEditor_AddNewLevelStringEvent(levelName)` | `SectionLevelList.OnLevelAdded` when the result has content | Opens `English.txt` (Text mode). Fills the first line matching `EMPTY STRING SLOT n`; otherwise adds an ExtraNG string | Not handled | Not handled | Not handled (Lua adds its strings through the append request) |
| `ScriptEditor_AddNewPluginEntryEvent(pluginString)` | `PluginManager.InstallPlugin` (TRNG) | In `Script.txt`'s `[Options]` section adds `Plugin= <next free index>, <pluginString>, IGNORE` at the end of the section. Skips if `[Options]` is missing or the plugin is already defined | Not handled | | |
| `ScriptEditor_AddNewNGStringEvent(ngString)` | `PluginManager.InstallPlugin` | In `English.txt`'s `[ExtraNG]` section adds `N: <ngString>` after the last numbered line (or `0:` for the first). Skips if already defined or no ExtraNG section | Not handled | | |
| `ScriptEditor_ScriptPresenceCheckEvent(levelName)` and `IDE.ScriptDefined` | `FormRenameLevel` via `ScriptEditor_IsScriptDefined` | `DocumentParser.IsLevelScriptDefined` on `Script.txt` | Same, on GF `Script.txt` | Same, on `gameflow.json5` | Always returns true |
| `ScriptEditor_StringPresenceCheckEvent(string)` and `IDE.StringDefined` | `FormRenameLevel` | `IsLevelLanguageStringDefined` on `English.txt` | Not handled | Not handled | Regex `"<name>"` anywhere in `Strings.lua` |
| `ScriptEditor_RenameLevelEvent(old, new)` | `FormRenameLevel` | `ScriptReplacer.RenameLevelScript` on `Script.txt` (the `Name=` line whose value equals the old name) **and** `RenameLanguageString` on `English.txt` (the first line whose cleaned text equals the old name). Saves | Renames `LEVEL:` line only | Renames the `"title":` line | Renames the quoted old string in `Strings.lua` only |
| `ScriptEditor_ReloadSyntaxHighlightingEvent` | `PluginManager.UpdatePlugins` | `ApplyUserSettings()` (refreshes plugin mnemonics and highlighting, reloads the syntax preview) | | | |
| `ScriptEditor_ContentChangedEvent` (`ScriptEditor_IndicateExternalChange`) | Studio after silent edits | Sidebar "Scripting Studio" button flashes orange | same | same | same |
| `ProjectScriptPathChangedEvent` | Project settings | Main window asks to restart ("To apply the changes, you must restart TombIDE.\nAre you sure you want to do that?"); `CanClose()` must pass first | same | same | same |

**Common "silent action" procedure** (`ClassicScriptStudio.IDEEvent_HandleSilentActions` and the same in the other studios):
1. Remember the active tab. Detect whether the script and language files are already open and whether they have unsaved changes.
2. Open the target file (open tab reused).
3. Edit.
4. `EndSilentScriptAction(indicateChange, saveAffectedFile, closeAffectedTab)`: set `LastModified`, raise the sidebar flash, save the file only if it was not dirty before, and close the tab only if the studio opened it.
5. Run `EnsureTabFileSynchronization` and re-select the previously active tab.

Script file lookup (`SH/SharedClasses/PathHelper.cs`):
- The script file is searched recursively under the script root: `gameflow.json5` (TR1/TR1X/TR2X/TR3X), `Gameflow.lua` (TEN), `Script.txt` (others).
- The language file is `English.txt` or, for TEN, `Strings.lua`, top-level only, otherwise `FileNotFoundException`.

**Generator output per game** (`SH/SharedClasses/ScriptGenerator.cs`):
- TR2 and TR3 emit `LEVEL: / LOAD_PIC / TRACK / GAME: data\<name>.tr2 / COMPLETE: / END:`.
- TR4 and TRNG emit `[Level] Name= / Level= DATA\<NAME>, <ambient> / LoadCamera= 0,0,0,0,0,0,0 / Horizon= ENABLED|DISABLED`.
- TEN emits a `TEN.Flow.Level()` block plus a `Strings.lua` entry `<name> = { "<level name>" }` plus a level `.lua` file.
- TR1X/TR2X/TR3X: generation is commented out ("TODO: Implement script insertion for TRX"), so it returns null.

**Lua language-script insertion** (`TombEngineLanguageScriptService`, used by the Lua append event):
- It finds `TEN.Flow.SetStrings(<var>)`, then the matching `local <var> =` table, finds its closing brace (ignoring comments and strings).
- It inserts the entry after the last `}` or `},` row (adding a comma if needed), or into an empty table.
- It scrolls to and selects the inserted line.

## 11. String table editor (CS `English.txt` and similar; `TL/TombLib.Scripting.ClassicScript/StringEditor.cs`, `Controls/StringDataGridView.cs`)

**Layout and parsing:**
- A tab per `[Section]` (Strings, PSXStrings, PCStrings, ExtraNG, plus any section found), each a dark `StringDataGridView`.
- Columns: ID (read-only), Hex (read-only), and a string column named after the section.
- IDs are numbered continuously across the non-ExtraNG sections (running offset). Hex is `GetShortHex(id, 4)` for normal sections and 3 digits for ExtraNG.
- Cell mode is single-cell select with wrap on and `NULL` strings in grey, others in LightSalmon. Rows auto-height to their line count.
- Row/column sorting and resizing are off. ID and Hex columns are fixed width (measured from `"00000000"` in the current font).

**Editing:**
- Empty, whitespace or `[`-leading cell values are stored as `NULL`.
- Edits are pushed on an undo stack (default 256, per the config's undo size) with a redo stack. Undo/redo re-selects the affected tab and cell. Undo/redo (menu or Ctrl+Z/Ctrl+Y) are only active outside cell edit mode.
- Ctrl+X/Ctrl+C/Ctrl+V act on the whole cell value when not in edit mode (cut sets the value to empty; the empty value then becomes NULL). Inside edit mode they use the editing TextBox.
- Select All only applies in edit mode. Delete is blocked inside the edit control.

**ExtraNG sections:**
- Only this section allows adding and deleting rows.
- Rows are `N: text` (regex `^\d+:.*`). A new row is auto-assigned the previous id + 1 (or 0) and a hex value.
- Removing rows triggers a content-changed check.

**Section commands:**
- Go to Previous/Next Section (Ctrl+Left/Ctrl+Right, bounded) and mirror the selected section in Content Explorer.
- Clear Selected String (Delete) sets the string to `NULL`, undoable.
- Remove Last String in Current Section (Ctrl+Delete):
  - Allowed only where deletion is allowed, i.e. ExtraNG.
  - Prompt "Are you sure you want to remove the last string entry?\nThis action cannot be undone!" (title "Are you sure?").
  - Elsewhere the message is "Removing strings in this section is not allowed." (title "Not allowed").

**Saving (`ContentBuilder`):**
- Regenerates the whole file with a header of 3 comment lines ("; Automatically generated document using TombIDE {version}", "; Do not add any comments into this document as they are", "; going to be removed next time the file is regenerated."). Comments in the original are lost.
- Each section header is on its own line. Strings have `;` escaped as `\x3B` and newlines as `\n`. ExtraNG rows are written `id: text`.
- Content is tracked by the same file-content comparison as text editors (dirty = built content differs from disk).

**Status and misc:**
- The status bar shows "Row: n" and "Selected: n" (selected cell count). The status bar uses "Column: n".
- Ctrl+wheel zoom (25% to 400%, step 15) rescales fonts and row heights.
- The settings (font size, family, undo size) come from the CS settings (`UpdateSettings(ConfigurationBase)` takes `ClassicScriptEditorConfiguration`).
- Context menu: Cut, Copy, Paste.
- It can be opened as a second tab of a file already open as text. The two tabs stay synchronised (section 6).

## 12. Other user-visible behaviour

**Status bar** (`S/ToolStrips/StudioStatusStrip.cs`). Only visible items are shown (left to right):

| Field | Text | Shown |
|---|---|---|
| Position | "Line: n" (text editors) or "Row: n" (string editor) | with an editor |
| Column | "Column: n" | with an editor |
| Selected | "Selected: n" (characters; cells for the string editor) | with an editor |
| Syntax preview panel | CS command syntax with current-argument underline | ClassicScript DocumentMode only |
| Zoom | "Zoom: n%" at the right | with an editor |
| Reset zoom button | Reset_16, tooltip "Reset Zoom"; enabled only when zoom is not 100 | with an editor |

**Tabs (`EditorTabControl`, `CustomTabControl.dll`):**
- Dark style, close "x" on each tab, middle-click closes.
- Hover tooltip (about 2 s) shows the path relative to the script root.
- Selecting a tab updates the entire UI (modes, status, content explorer).
- Closing the last tab sets DocumentMode None, which hides the Document menu and the document toolbar part.

**Unsaved-changes prompts:**
- Close tab: if it is the only tab of the file and dirty, then "Do you want to save changes to {file} ?" (title "Unsaved changes!") Yes/No/Cancel. Cancel or a failed save keeps the tab. If several tabs of the same file exist, the most recently modified tab's content is copied to the others.
- Save failure: a message box with the exception and Retry/Cancel.
- Application close (`ProgramClosingEvent`) and script-folder change use `AskSaveAll`.
- Replacing `ScriptRootDirectoryPath` asks to save everything first and disposes all tabs.

**Session restore:**
- On studio open (`CheckPreviousSession`), if any `*.backup` file exists anywhere under the script root, a message box: "Looks like your previous Scripting Studio session was unsuccessfully closed.\nWould you like to restore the unsaved files?" (title "Restore session?", Yes/No).
- Yes opens each original file and replaces its content with the backup text (the tab stays dirty).
- No deletes all backups.
- The initial file is then opened: the studio's main script file (`Script.txt` for TR4/TRNG and TR2/TR3, `Gameflow.lua`, `gameflow.json5`).

**Other:**
- Save As asks for a destination folder in the same tree dialog as New File (with the TEN `Scripts\Engine` folder removed from the tree), then a name and format.
- Open tabs of deleted or renamed files are closed or retitled automatically (`FileDeleted` and `FileRenamed` events).
- External changes: see section 6.
- The About dialog is the shared `TombLib.Forms.FormAbout`, with the image `S/Resources/AboutScreen_800.png`.
- Studio resources (icons): `S/Resources/Images/*.png` mapped via `Properties/Resources.resx`.

## 13. Short caveat list for the rewrite

- Parity items that do not exist in the old studio: TR1X/TR2X/TR3X Build, Content Explorer for Lua, TEN autocomplete/hover, folding, find references, reindent-on-save, any "Build and Play".
- Bugs or oddities to preserve or consciously drop:
  - the Tomb1Main scheme saved as `.gflsch`;
  - the `GameFlowScriptStudio` `PlainTextTypeOverride` typo;
  - the "Find" menu item's fallback label (no `Find` localisation key);
  - the Lua `ScriptPresenceCheck` that always answers true;
  - the "Apply" button also closing the Settings dialog.
- The Tomb1Main editor has a schema JSON (`TL/TombLib.Scripting.Tomb1Main/Resources/TRX/gameflow.schema.json`) driving completion, hover and highlighting. Its resolved path at runtime is `<Resources>/TRX/gameflow.schema.json`.
- The doc PDFs live under `<ProgramDir>/Resources/ClassicScript/` and `<ProgramDir>/Resources/GameFlow/` (sources: `TL/TombLib.Scripting.ClassicScript/Resources/ClassicScript/TRNG Script Reference Manual.pdf`, `TL/TombLib.Scripting.GameFlowScript/Resources/GameFlow/{TRGameflow.pdf,TRGameflow extra commands.pdf}`).
- Tooling shipped alongside: `SH/TIDE/DOS` (DOSBox + `TR4/SCRIPT.EXE`, `DOS4GW.EXE`), `SH/TIDE/GFL/gameflow.exe`, `SH/TIDE/GF3/TRGameflow.exe`, `SH/TIDE/NGC/*` (NG_Center + VGE virtual engine), `SH/TIDE/TEN/{API.xml,.luarc.json}` (copied into TEN projects by `TENApiService.InjectTENApi`, not a Studio feature).

## How to use this file



Phase 10 of SCRIPTING-STUDIO-REDESIGN-PLAN.md turns every row above into a parity check. A row is done when the new studio reproduces it, or when the plan's decision log records a deliberate change (for example T8-T18). Mark deliberate drops in the decision log, not here.
