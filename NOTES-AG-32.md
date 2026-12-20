# AG-32: scripting coverage (TombIDE)

## What was built

New commands of the Scripting Studio bridge (`tombide`, `TombIDE.exe --mcp-relay`). The ids are in `AgentCommandIds`, the
list of the bridge in `StudioAgentDefinition.CommandIds`. All of them are recommended (on in auto mode): the queries
because they only read, the writes because each is one undo step of the studio. The build stays the only command that
starts off.

| Id | Kind | What it does |
| --- | --- | --- |
| `editor.applyChange` | Action | The replacements of `editor.proposeChange` (path, oldText, newText, each found exactly once), applied at once without the review window, all or nothing, as one undo step ("Agent: Apply Change"). Answers per file: changed regions (line, removed, added), saved or not, editor version, text fingerprint, line count. |
| `files.write` | Action | Replaces the whole text of an existing file (line terminators kept as the file has them), one undo step ("Agent: Write <file>"). Same answer. |
| `files.create` | Action | Creates a file with a text and the missing folders, one undo step ("Agent: Create <file>"; Undo deletes the file, the folders stay). New files get CRLF like a new file of the studio. Refused when the file exists. |
| `files.rename` | Action | Renames or moves a file, one undo step ("Agent: Rename <old> to <new>"); its tabs follow. Refused for a file the engine needs (`requiredFiles` of the profile, as the Explorer asks before), a file with unsaved text, and a new path that exists. |
| `files.list` | Query | The files of the script folder, paged (500), with size, open, modified, read-only (library) and required flags; dot entries (`.tide`, `.API`, `.luarc.json`) left out. |
| `script.check` | Query | Waits until the language analysis has caught up with the open files (diagnostics version >= editor version, and the Problems list quiet for 750 ms), at most `timeoutSeconds` (10, up to 60), then answers errors and warnings per file and a capped list (100, up to 500). Files whose analysis did not catch up are named `Pending`. The compiler stays `build.start`. |
| `api.list` | Query | The modules of the API reference: the library folders that the languages read. For TombEngine these are the stubs of the Lua API that `LuaApiBuilder` generates into `<script folder>\.API` for the engine version of the project (`TenApiStubs`). Refused, with the reason, for a project whose scripts read no stubs. |
| `api.read` | Query | A page of a module (400 lines, up to 2000) with `nextLine`. |
| `api.search` | Query | The declarations (blocks without a blank line: doc comment, annotations, signature) that hold a text, 20 by default, up to 100. |

How a write behaves (`TombIDE.ScriptingStudio/Agent/AgentDocumentWriter.cs`): every path is resolved below the script folder
with `ScriptFolderPaths` (a path outside, or through a link out of it, is refused before anything changes); library files
are read-only, and no write reaches an entry whose name starts with a dot or anything below one (the state folder `.tide`,
`.luarc.json`, which decides the read-only library folders, and `.API`), the same entries that `files.list` leaves out. The written documents are opened in tabs without the focus, so the user sees what the agent wrote and the
language server analyzes the new text; the edit goes through `DocumentSession.ApplyEditAsync` with the minimal hunks of the
line diff the review already uses (`AgentDocumentChange`) and `saveOpenCleanDocuments: true`: the file is saved in the same
step, except a document that had unsaved text of the user, where the change joins it unsaved (an automation never writes the
user's text). The text and its store version are read together after the editors publish their typing; before the
apply the version is read again, and a document the user typed into meanwhile refuses the whole write ("read the file
again and retry"). Each `TextDocumentEdit` also states that version, so the applier (`CheckDocumentVersions`) refuses a
document that changes after this check too. Create and rename are `CreateFile`/`RenameFile` workspace edits, so they are recorded in the same undo history.

Other changes:

- `IStudioLanguageModule.GetLibraryFolders` (default none); `LuaModule` answers the `workspace.library` folders of the
  `.luarc.json` it already tracks. The API commands serve only library folders inside the script folder.
- Pure logic in `TombLib.Scripting` (no UI, tested on Linux): `Editing/TextReplacements` (the find-once rule of
  `editor.proposeChange`, line terminators included, and the terminators of a whole new text), `Editing/TextFingerprint`,
  `Reference/ApiReference` (modules, pages, block search).
- The instructions of the bridge name the new commands. Undo step names in `TombIDE.json` (`Agent.Steps`).
- Docs: the Agent bullet of `docs/scripting-studio.md`, the TombIDE row of the table in `docs/agents.md`,
  `TombLib.Scripting/README.md`.

## Library candidates (IDEKit)

1. **MCP resources in `Nickelony.Toolkit.Commands.Mcp`.** The server answers tools only (`ServerCapabilities.Tools`); there
   is no `resources/list`, `resources/templates/list` or `resources/read`. Wanted: `CommandMcpServerOptions.Resources`
   (fixed resources) and `ResourceTemplates`, each a descriptor with a URI or URI template, name, title, description, MIME
   type and an async read callback (`Func<Uri, CancellationToken, Task<CommandMcpResourceContents>>`), plus a list callback
   for a template, the `Resources` capability with `listChanged`, and an exposure predicate like the command rule (a resource
   only reads, so no approval). `TombLib.Workbench`'s `AgentBridgeOptions` would pass them through. General purpose: any app
   that serves reference text, logs or documents to an agent (help pages, an API reference, a level-building guide for
   AG-24). The suite would switch in `AgentApiCommands`: register the modules as resources
   (`tombide://api/{module}`) and drop `api.list`/`api.read`; `api.search` stays a query, since resources have no search.
2. **An editor command that applies a change at once, in `Nickelony.CodeKit.Editor.Commands`.** The library has
   `editor.proposeChange` (review) only, and its text builder (`ProposedTextBuilder`) is internal, so the suite repeats the
   find-once rule in `TombLib.Scripting.Editing.TextReplacements`. Wanted: a hook `EditorCommandHooks.ApplyChangeAsync`
   that adds `editor.applyChange` with the same arguments as `editor.proposeChange` and an answer per document (version,
   changed ranges); the library builds the texts and the host applies them as one undo step. General purpose: every editor
   host that lets an agent work without a review wants it next to the reviewed form. This reshapes the hook set (a second
   change hook beside `ReviewChangeAsync`) and may make the text builder public. The suite would switch in
   `AgentFileCommands.ApplyChangeAsync` (give the hook `AgentDocumentWriter.WriteAsync`) and delete `TextReplacements.Apply`.
3. **Waiting for current diagnostics.** `editor.getDiagnostics` answers the version the problems were computed for, but
   an agent cannot ask it to wait until they describe the current text. Wanted: an optional wait (a time limit) on
   `editor.getDiagnostics` and `editor.getWorkspaceDiagnostics` that the library runs over `IDiagnosticsSource` versions.
   General purpose for any editor with language servers. `script.check` would then be a thin filter over it.

## Tests

Run on Linux:

- `Tests/TombLib.Scripting.Tests` (net10.0, run with `dotnet test` on the built dll): new `Editing/TextReplacementsTests`
  and `Reference/ApiReferenceTests` pass, and the `Architecture/*` tests pass (140 with the filter
  `Architecture|ApiReferenceTests|TextReplacementsTests`). The whole project has 170 failures on Linux, all in classes this
  change does not touch (Windows paths in Writers, Profiles, State, Building and others); the baseline file does not list
  this project.
- `TombIDE.Tests`: `Hosting/ProjectAgentBridgeTests` (the two bridges serve different ids) pass.
- `TombIDE.ScriptingStudio.Tests`: `Localization/LiteralKeysTests` pass (the new `~TombIDE.Agent.Steps.*` keys exist).
- `TombLib.Tests`: `Repository/RepositoryHygieneTests` pass. `TombIDE.Core.Tests`: `Shell/LocalizationKeyTests` pass.

Need Windows (WPF):

- `Tests/TombIDE.ScriptingStudio.Tests/Agent/AgentFileCommandsTests` (new, not run): a change is written and saved as one
  undo step; a change that cannot be placed writes no file; the user's unsaved text is never written; typing between the
  read and the apply refuses the write and keeps the typing; dot entries are not written; create with folders,
  and undo deletes the file; a required file keeps its name and another is moved; a path outside the script folder is
  refused; the API reference is the `.API` library of a TEN project; a TR4 project has none.
- `Agent/AgentBridgeTests` (the recommended list is every command but `build.start`, which still holds) and the rest of
  the project, because the composition gained three startup steps and a service.

## Not verified (Linux session)

- Nothing ran in TombIDE: the commands over the real pipe, the approval prompt in "Ask before every edit", auto mode,
  Undo and Redo of each step from the Edit menu, the tabs that open without the focus.
- Whether the Lua language server states the version of its diagnostics. If it states none, `script.check` falls back to
  the quiet period alone, which can answer before a slow analysis reports. Check with a script error written by
  `editor.applyChange` and a `script.check` right after it.
- Undo of `files.create` while the new file is open in a tab (the step deletes the file; the tab should close or show
  the file as deleted), and Redo of it.
- `files.rename` goes through the workspace edit, not the Explorer's file operations: bookmarks of the file do not follow
  it (the Explorer's rename moves them). Check whether that matters; the Explorer service could take the rename instead,
  at the cost of a second undo history (Explorer Undo).
- A new game script file (`.txt` of TR4/TRNG) is created by the workspace edit applier, whose new-file format is UTF-8
  (CRLF); the studio's own New File gives such a file Windows-1252. Only text with non-ASCII characters differs.

## To check by hand on Windows

1. Turn the TombIDE bridge on (AI agents page, Auto), connect an agent with `TombIDE.exe --mcp-relay`, open a TEN project.
2. `api.list`, `api.search` for `GetPosition`, `api.read` of `Objects` page by page.
3. `files.create` `Levels/Test.lua` with a script, `script.check` (expect the Lua problems), `editor.applyChange` to fix
   them, `script.check` again. Ctrl+Z in the studio takes each step back, one at a time; the Undo menu shows the step
   names.
4. Type in a file without saving, then `files.write` it: the file on disk stays as it was and the tab shows the change.
5. `files.rename` of `Gameflow.lua` (refused) and of a level file (the tab follows).
6. In "Ask before every edit", every write asks; queries do not.
7. A TR4 project: `api.list` is refused with the reason; `script.check` lists the IrisScript problems and says
   `hasCompiler`.

## Left out

- Deleting files: the item names writing, creating and renaming; a delete is destructive and goes to the recycle bin
  through the Explorer's prompt today.
- Creating, renaming or deleting folders on their own (missing folders are created for a new file or a move).
- The compiler as a check without output: the builders have no such mode; `build.start` stays the compiler run.

## Review fixes

- (should) `files.write` and `editor.applyChange` could place their edits into text that the user typed after it was
  read, because the edits stated no version. Fixed in `AgentDocumentWriter.WriteAsync` as above: the version is read
  with the text, checked again before the apply, and stated on each edit. Test:
  `TypingBetweenTheReadAndTheApply_RefusesTheWrite_AndKeepsTheTyping` (WPF, not run here).
- (nit) The doc comment of `StudioAgentDefinition.OffByDefault` now says why only the build starts off.
- (nit) `WrittenFile.Version` no longer claims that `script.check` reports the diagnostics version; it says that
  `script.check` answers `Analysis` Current once the problems describe that version, as `CheckedFile` does.
- (nit) Writes refuse dot entries (`AgentDocumentWriter.RefuseIfHidden`); the path argument descriptions say so. Test:
  `EntriesWhoseNameStartsWithADot_AreNotWritten` (WPF, not run here). The rule is by name rather than
  `ProjectStateFolder.IsInStateFolder`, because `.luarc.json` and `.API` are not in the state folder but must not be
  written either.
- (nit) The Auto bullet of "Turning it on" in `docs/agents.md` now says that file writes of one undo step run in Auto,
  and that saving the user's work, building and deleting still ask.
- After the fixes: full solution build 0 errors; `TombLib.Tests` `RepositoryHygieneTests` pass on Linux.
