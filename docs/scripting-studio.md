# Scripting Studio

The Scripting Studio is the script editor of TombIDE. It edits the script files of a project (IrisScript for TR4 and TRNG, IrisScript and Lua for
TRNG Community Edition, GameFlow for TR2 and TR3, the TRX game flow and Lua for the TRX engines, Lua for Tomb Engine), builds them, registers levels in them, and offers
the editor features of an IDE: find, outline, problems, references, a command palette and an agent bridge. This file describes the
provider model, the project layering, the workbench and the way TombIDE hosts the studio. `docs/tombide.md` describes the host.

## Layers

The code is split so that the language knowledge has no UI and the studio has no language knowledge.

| Layer | Projects | Holds |
| --- | --- | --- |
| A. Languages and engines | `TombLib.Scripting`, `TombLib.Scripting.IrisScript`, `.GameFlowScript`, `.TRX`, `.Lua`, `TombLib.Scripting.Engines` | contracts, language libraries, engine profiles and script integrations; UI-free |
| B. Editor host | `TombLib.Scripting.Wpf` | the generic script editor control over AvalonEdit and the CodeKit packages; knows no language and no studio |
| C. Workbench | `TombLib.Workbench`, `TombLib.Workbench.Wpf.Hosting`, `TombLib.Workbench.Wpf` | commands, key bindings, palette, settings shell, agent bridge, key routing, the control package theme bridge; no scripting references |
| D. Application | `TombIDE.ScriptingStudio`, `TombIDE.ScriptingStudio.Hosting` | the studio: documents, language modules, panes, settings; and the contract by which a host mounts it |

Allowed references: the core `TombLib.Scripting` depends only on neutral packages (CodeKit text and language features, Toolkit
helpers, the language server provider contract); each language library depends on the core only; `TombLib.Scripting.Engines` depends on
the core and on every language library, which is why it is the one place where an engine can combine languages. Languages never
reference each other or the engines project. Layer A never references `PresentationFramework`, `WindowsBase`, AvalonEdit, Windows
Forms, `TombLib.WPF` or `TombLib`; it logs through `ILogger`, not NLog. User-visible text in layer A is an id plus arguments or
invariant English for compiler messages; layers B and D localize through `ILocalizationService`.

`Tests/TombLib.Scripting.Tests/Architecture` enforces this. The rules read project files, restore results, compiled references and
sources, so a reference cannot slip in through one of them, and every scripting project must be classified so that none escapes the rules.
`StudioArchitectureTests` additionally keep the project model out of the studio except at its hosting boundary, and keep the Lua module free
of engine constants. `SharedOutputPackageTests` keep one version of each shared package, because every application copies its dependencies
into one output folder and a mismatch would be a race on the file.

## The provider model

Two separate concepts:

- A **language** (`IScriptLanguage`) is the tooling for one file format. It knows nothing about engines or TombIDE. It exposes feature
  slots (`ILanguageFeatureSet`: completion, hover, diagnostics, folding, symbols, formatting and so on), assets (grammar, catalogs,
  descriptions) and options it validates. A plain-text language is the fallback.
- An **engine profile** (`ScriptEngineProfile`) says which languages an engine uses, where (a root folder and include globs for each binding),
  how it builds (builders with trigger globs), which files it requires, which catalogs feed the Script Catalog, and which script
  integration edits its scripts. Profiles are JSON files embedded in `TombLib.Scripting.Engines` (`tr4`, `trng`, `trngce`, `tr2`, `tr3`, `trx`, `ten`),
  described by `Schemas/engine-profile.schema.json` and read by `ScriptEngineProfileReader`, which reports every problem as an issue instead of
  throwing. A profile knows nothing about `TRVersion`: the host says which profile serves its engine.

| Profile | Languages | Builder | Integration |
| --- | --- | --- | --- |
| trng | IrisScript (dialect `trng`) | NG_Scripter.NET in process (`ngScripter`); NG Center is an opt-in builder (`ngCenter`) | IrisScript |
| trngce | IrisScript (dialect `trng`) and Lua, side by side in the script folder | as trng | IrisScript |
| tr4 | IrisScript (dialect `tr4`) | the original TR4 script compiler (`tr4Script`) | IrisScript |
| tr2, tr3 | GameFlow | GameFlow compilers (`gameFlow2`, `gameFlow3`); the TR3 builder uses the version 2 compiler when the engine executable's product version is 2.0 or later | GameFlow |
| trx | TRX game flow (JSON5) and Lua | none | TRX |
| ten | Lua | none | Tomb Engine |

An **engine script integration** (`IEngineScriptIntegration`) turns a level request into edits of the script files: the status of a level,
registering a level, renaming it, removing its entry (only what surely belongs to it), and engine-specific extras (TRNG plugin entries and strings, behind an optional interface). It never opens
a window; it works whether the target file is open or closed.

A **builder** (`IScriptBuilder`) takes a build request and reports output lines and `ScriptProblem`s; the registry creates the one a profile
names. Builds never open a dialog on failure: problems go to the Problems list, the output and the status bar.

Rules that keep the model honest: no game-version switches in studio code; no engine constants in a language module; the studio asks the
workspace's profile which languages are bound; an engine without a profile gets the plain profile and every file opens as text; a
project may override bindings in `.tide\settings.json`.

## The editor host

`TombLib.Scripting.Wpf` is one generic editor control. A language reaches it only through `IScriptLanguage`; the host never names the studio,
a language or an engine (architecture tests scan the sources for it). Highlighting is TextMate-based for every language. The host applies the
editor colors of the current theme through `EditorColorsContributor` (see `docs/darkui-wpf.md`), so one theme colors the chrome and the code.

## The workbench

`TombLib.Workbench` is the UI-free part: the command catalog and ids, the runner and availability rules, the key binding service with user
overrides and conflict checks, palette providers, the agent bridge with an explicit allow-list, and the DI helpers. The WPF halves add key
dispatch, surface emitters (menus, toolbars, context menus built from the catalog), the palette presenter, the shared options shell with
search, size persistence and a shortcuts page, and the theme bridge that maps control package colors onto the DarkUI palette. Tomb Editor,
WadTool and SoundTool use the same catalog, router and palette; they do not use the scripting libraries.

## The studio

`TombIDE.ScriptingStudio` is composed per opened project (a scoped container; several studios run in one process). Its folders are the slices:

- `Composition`: service registrations per slice, the `ScriptWorkspaceFactory` (the only studio code that names the engine, together with the
  profile catalog) and the profile catalog.
- `Languages`: `IStudioLanguageModule`, one per language, never per engine. The studio activates a module for each binding of the profile whose
  language it answers; a language with no module opens as plain text. Modules exist for IrisScript, GameFlow, TRX and Lua, and add custom editors
  (the string table editor is a second view of an IrisScript document), commands, a settings page, status segments, build hooks and automation.
- `Documents`: the document store and tab layout (`DocumentSession`), drafts and autosave, encodings and line endings, reload on external change,
  close confirmation, and the undo stack shared across open and closed files (an edit over several files is one undo step).
- `Editing`, `Navigation`, `Features`: editor commands and key bindings, indentation, the find widget, back and forward over places, and the panes: Explorer,
  Find in Files, Outline, Output, Problems, References, Results, Command palette and the Script Catalog (the reference browser of commands, plugins and
  mnemonics, with descriptions).
- `Features/ChangeReview`: the window that shows a proposed change of script files line by line, where the user chooses the places to change. Whoever proposes the change hands in its name, a description and the new texts
  (`IChangeReviewer`, `ChangeProposal`); `ChooseAsync` gives back the choice, and `ReviewAsync` also makes it, unsaved and as one undo step. A text that is another one than the user saw refuses the whole change.
  One window is open at a time in the whole program, and never over another one: whoever has the `ChangeReviewTurn` keeps it from the comparison of the texts until the change is made.
- `Building`: the build service and build on save. Only an explicit save by the user builds; an autosave or an automation save never does, bursts
  coalesce into one build, a running build is canceled by the next one, and a builder that cannot build on save (NG Center, external compilers) builds nothing.
- `Automation`: `ScriptRequestRouter` answers the requests of the host (register a level, rename a level, remove a level, add a plugin entry or string, plugins
  changed) through the integration of the project's profile; an engine without the integration makes a request a logged no-op.
- `State`: `ProjectStateService` is the one owner of the `.tide` folder of a project. Machine-local state goes under `.tide\state`, which is hidden
  and ignored by a `.gitignore` written once; shareable settings are `.tide\settings.json`. State writes are queued and coalesced off the UI
  thread, and a state file that cannot be read is ignored and replaced on the next write. The `.tide` folder never ships in a release archive.
- `Settings`, `Shortcuts`, `StatusBar`, `Commands`, `Workbench`: the options pages (editor, keyboard, startup, theme with a preview of each language's
  code), the shortcut table, status segments (encoding, line ending, indentation, language, string table, problem counts), command ids and menus, and the
  dock, pane focus, layouts and the session surface.
- `Agent`: the agent bridge. It starts only when the user turns it on in the options (off by default and not settable by a project), serves a pipe of
  its own for each open project, applies the mode of TombIDE (Auto, Ask before every edit or Full control) to the next call as it changes, and routes edits through a
  reviewed change model; `Copy Agent Setup` puts the configuration for an agent on the clipboard, and `--mcp-relay` of the executable relays a
  standard-input agent to the pipe of the project it picks from the running instances (by itself when one project is open). An agent may also write without a review (`editor.applyChange`, `files.write`, `files.create`, `files.rename`):
  each write is one undo step of the studio named after the command, the written files open in tabs without the focus and are saved, except a
  document with unsaved text of the user, which the change joins unsaved. `files.delete` sends a file to the recycle bin through the file operations of the
  Explorer, refuses what the Explorer asks about, and is no undo step. `script.check` waits until the language analysis has caught up with the
  open files and answers the problems. `api.list`, `api.read` and `api.search` serve the library folders that the languages read (for TombEngine,
  the Lua API stubs in `.API`) as the API reference. `StudioAgentReference` describes the commands without a studio for `docs/agents/tombide-commands.md`.

Startup and stop work is a list of steps run stage by stage (`StudioStage`), so the stage, not the order of registration, says whether a step needs
the window, the language modules or the restored tabs. The same holds for the menu order.

Rules for every slice: async end to end; never block the UI thread on a coordinator, store or view task and never pump a nested dispatcher frame;
view models use `IUiDispatcher`, the neutral editor layout and the command catalog, never WPF types; user-visible text comes from `TombIDE.json`.

## Hosting

`TombIDE.ScriptingStudio.Hosting` is the contract between a host and the studio, and it references only the scripting core.
`IScriptingStudioHostFactory` makes one `IScriptingStudioHost` per opened project. The host:

- **starts and stops** it (`Start`, `StopAsync`) and **mounts** it into a `Decorator` of its window; the studio can be unmounted and mounted again,
  into the same or another container, without losing a document, cursor or undo step. A studio runs from start to stop and is shown only while mounted;
- **answers** `RequestCloseAsync` before closing (the studio asks about unsaved work with its own prompts, never with a nested message pump);
- **sends requests** through `IScriptingStudioRequests`; a request waits for the studio to start and starts it when nobody did;
- **builds the script** with `BuildScriptAsync`, which runs the studio's Build command (saves, compiles, fills the Problems list) and returns a
  `ScriptBuildReport`, for a host that builds without the user (the agent bridge of the shell);
- **shares** its quick pick and navigation history with `AttachShell`, so the studio adds its modes (files, commands, symbols, go to line, open editors,
  Script Catalog, tab size) to the host's palette and shows no palette of its own, and its back and forward use the host's history;
- **refuses builds** through the same link (`RefuseBuild`) while it works in the folders of the project itself: the Build command, a build on save and
  the agent's `build.start` then write nothing, and the host tells the user why;
- **works with the scripts** through `Scripts` (`IStudioScripts`: the files, their texts, the one in front, edits of several files as one undo step, a trial of them and a look at them by the user, the delete of a file) and with the Problems list through `Problems` (`IStudioProblems`, which also checks files that are named);
  `StartAndWaitAsync` starts the studio for it when nobody did;
- listens to `ExitRequested`, `ExternalContentChanged`, `Started`, `ScriptBuilt` and `EditorMenuOpening`, whose menu takes entries of the host.

The studio reads the project model only at one boundary (the host's `IScriptingStudioProjectSource` adapter and the workspace factory).
TombIDE's adapter (`ProjectSessionScriptingSource`, `ScriptingSessionStudio`) is described in `docs/tombide.md`.

## Domain rules that must survive

- TRNG builds: NG_Scripter.NET resolves `#INCLUDE` natively; the include option of the NG Center path applies to NG Center only. TR4 and TRNG are chosen by
  the project's engine, fixed per project.
- GameFlow builds write to `<engine>\data`; the TR3 compiler path is gated on the engine executable's product version.
- Lua: the Tomb Engine API stubs are generated into `<script folder>\.API` and a `.luarc.json` is copied to the script root by the host's engine
  quirk (`TenApiStubs` in `TombIDE.Core`) when a project is created, updated or opened; missing files are made and files of the author are never overwritten. One language server runs per Lua binding, restarts on failure, and the studio shows a plain message when the server
  is missing. Language server positions are 0-based while the editor is 1-based. The Lua files of TRNG Community Edition open without an API library;
  a quirk of that engine that writes stubs and a `.luarc.json` the same way would give them the completion of its API.
- A level registration appends the level's script entry, a plugin entry joins the plugin list of the script, and a rename updates the level's
  entries in the script and string files. Each works for open and closed files.
- Required script files (`Script.txt`, `English.txt` for the classic engines) ask for confirmation before they are renamed or deleted.
- Configuration of an earlier studio is not migrated; only unsaved text is carried over as drafts.
