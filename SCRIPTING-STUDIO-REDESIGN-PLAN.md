# Scripting Studio and TombLib.Scripting redesign plan

Handoff document for the agent that implements this work. It holds the findings, the target architecture,
the decisions already taken, the open decisions, and a phase-by-phase checklist. Tick a box in the same
commit that completes the item. Add a line to the decision log for every decision you take or change.

Resume point (2026-11-23, phase 8 done, phase 9 next): phases 0 to 8 are closed, the phase 6 and phase 7 reviews are fixed except what their decision log rows list as not fixed, and the phase 8 exit is recorded in the decision log (row "Phase 8 exit"). Nothing is pushed. tomb-gate4 is on `Nickelony/Toolkit-preview.50`, packages are `1.0.0-preview.66`, NG_Scripter.NET `develop` is at `6cbffc5`. Phase 8 delivered the shared options window (`TombLib.Workbench.Wpf/Options`, generated from the settings registry), the TombIDE Options window on it (editor settings with a live preview, the colour theme page, the keyboard shortcuts page with the preset of the classic keys, the compiler switch), the keys of VS Code and Visual Studio as the defaults (key audit row), and the hover-card link "Open in Script Catalog". Open: the nits of the phase 7 review that its row lists, the owner questions of the phase 8 rows, and the owner's own items (the DPI checklist of phase 5, the docking pass, the acceptance of the TRNG corpus of phase 6). Next: phase 9 (IDE automation and agent bridge), then phases 10 and 11.
Working files (smoke scripts, the T13 benchmark, the stage A tools, every review report) are in `../tomb-gate4-work` (see its README.txt).
Phase 5 progress (2026-11-23): every item is done except the DPI checklist, which the owner runs (code done; unticked until then). The old WPF studio, its tests and `TombLib.Scripting.UI` are deleted, the switch is gone, the studio is `TombIDE/TombIDE.ScriptingStudio` (the `.Next` rename is done), and TombIDE always hosts it; packages are `1.0.0-preview.63`. Next: phase 6 (language modules). Decisions: the log rows dated 2026-11-23 from "DPI awareness" on.
Phase 6 progress (2026-11-23, second step): every module is done and tested: ClassicScript (with the string table editor as a second view of the document, the editor context menu and the TR4 mnemonics), GameFlow, TRX (the positional level registration of the template entry, the comma closers, the engine version of the project, the level symbols) and Lua (one language server per binding, restart, state, read-only library files); every engine has its script integration with golden files (TR4, TRNG, TRX, TR2, TR3, TEN, and the test-only ClassicScript + Lua one); the mixed-workspace suites run on the three profile shapes; packages are `1.0.0-preview.64`; `fix/phase5-review` is merged. Open in phase 6: the TRNG milestone item (owner acceptance of the synthetic corpus), the "Tests per module" item (the required-file confirmation waits for the Explorer rename and delete of phase 7), and the phase 6 exit is recorded in the decision log (real TombIDE with TRNG, TEN and TR2X projects). Next: the rest of phase 7 (Script Catalog view, Reference group, Outline, Find in Files, the Problems filters, the Explorer operations), then phase 8. Decisions: the log rows of 2026-11-23 from "Owner rule: WinForms parity is the default" on.

Scope:

- `TombLib/TombLib.Scripting.ClassicScript`, `.GameFlowScript`, `.Lua`, `.TRX` (`.UI` was deleted in phase 5, T23).
- `TombIDE/TombIDE.ScriptingStudio`, and the parts of `TombIDE/TombIDE`, `TombIDE.Shared` and
  `TombIDE.ProjectMaster` that host or call it.
- Tests in `Tests/TombIDE.ScriptingStudio.Tests` (the studio and its hosting contract),
  `Tests/TombLib.Scripting.Tests` (the non-STA language tests, the contract tests and the architecture tests),
  `Tests/TombLib.Scripting.Wpf.Tests` and `Tests/TombLib.Workbench.Tests`. The scripting folders of `Tests/TombLib.Tests`
  and `Tests/TombEditor.Tests/ScriptingStudio` belonged to the old studio and went with it (phase 5, T23).
- Adoption of the sister libraries `Nickelony.Toolkit.*`, `Nickelony.CodeKit.*` and `Nickelony.Lsp.*`
  (source: `../LanguageServer`, local feed: `../LanguageServer/artifacts/packages`, all at
  `1.0.0-preview.63` since 2026-11-23). They are in active development and TombIDE is their proving ground (T44).
- A shared command, palette and agent-bridge layer that Tomb Editor can adopt later.

Companion documents:

- Visual proposal, revision 5 (interactive "Default" layout, "Classic" layout, options window v2 and v1, an
  annotated view of today): <https://claude.ai/artifact/2t6rCCh68d1Ac8CjL2K7JK>. It is private to the owner;
  ask the owner to share it if you cannot open it. It is a rough sketch of direction, not a specification
  (T22): the plan text is authoritative where they differ, and good code and a good user workflow win over
  matching the drawing. Its data (sound file names, damage ranges, problems) is placeholder. The mockup is
  still revision 5; the revision 6 changes recorded in T18 and 2.6 (category ComboBox, one DataGrid, no
  description panel in the pane) override it.
- `SCRIPTING-STUDIO-PARITY-INVENTORY.md` (repo root): every user-visible behaviour of the old WinForms studio
  on `origin/develop` (menus, toolbar, shortcuts, panes, settings, automation, string table), the baseline
  for phase 10.
- The old WinForms studio itself: `origin/develop`, read with `git show origin/develop:<path>`; never check
  it out over the working tree. It is the user-experience reference (T19), not code to port.

## 0. Read this first

- Follow `AGENTS.md`. In particular: tabs in `TombLib.Scripting*` and every `TombIDE*` project, spaces
  elsewhere; CRLF; ASCII; file-scoped namespaces; `is null`; no `!`; MVVM for WPF; `ILocalizationService`
  and `LocalizeExtension` from `TombLib.WPF` for user-visible text; CommunityToolkit where it fits; NLog for
  user-action warnings.
- `TombIDE`, `TombIDE.Shared` and `TombIDE.ScriptingStudio` do not enable nullable in their csproj (files
  carry `#nullable enable`). Every touched C# file in those projects gets exactly one `#nullable enable` at
  the top if it lacks it. Every new project in this plan sets `<Nullable>enable</Nullable>` in its csproj
  instead (no per-file directives there).
- Indentation: `TombLib/.editorconfig` gives tabs to `TombLib.Scripting*`; `TombIDE/` has no `.editorconfig`, so
  `TombIDE*` tabs come from the `AGENTS.md` rule only (add a `TombIDE/.editorconfig` in phase 5). New
  DarkUI.WPF files (the `DataGrid` column priority behaviour) use spaces; DarkUI.WPF is mixed today, follow the
  file you touch. `TombLib.Workbench` and `TombLib.Workbench.Wpf` use spaces (root `TombLib/.editorconfig`).
  When `TombLib.Scripting` and `TombLib.Scripting.Engines` are added, update the `TombLib/.editorconfig`
  comment that lists the tab-indented `TombLib.Scripting*` projects.
- Settled in phase 0: on 2026-11-20 the old studio deadlocked on project open after the `1.0.0-preview.51` bump.
  `EditorDocumentController.TryAttachWorkspaceView` called `OpenWithViewAsync(...).GetAwaiter().GetResult()` on
  the UI thread, while the CodeKit coordinator reaches views through `InvokeAsync` on the view's dispatcher
  (the UI thread). The old studio's synchronous call chains used a nested-dispatcher-frame stopgap, committed in
  `253b30a4f` as a T23 mechanical fix and deleted with the old studio in phase 5. The standing rule: never use
  a nested pump in new code. The new studio must be async end to end (section 2.5 rules); never block the UI
  thread on a coordinator, store or view task.
- Settled in phase 0: the changes that were uncommitted when this plan was written (`Tests/TombEditor.Tests/
  ScriptingStudio/*`, `TombIDE.ScriptingStudio/Composition/*`, `FileExplorer/*`, `Workbench/*`, several test
  csproj files and the staged delete of `TombLib/TombLib.WPF/VisualTreeExtensions.cs`, a duplicate of
  `FindAncestor<T>`) were committed as they were on the owner's instruction (2026-11-22): `253b30a4f` (the
  stopgap and the delete), `05104affd` (the work in progress) and `7e4ac4fe9` (this plan, the inventory, the
  seed and the staged themes). Do not revert them. `TombEngine.wad2` was left uncommitted by the owner.
- History: the WPF ScriptingStudio that was on the working branch until phase 5 (the old `TombIDE/TombIDE.ScriptingStudio`
  and its tests in `Tests/TombEditor.Tests/ScriptingStudio`; that path now holds the new studio) was broken and
  was never a reference for behaviour or code (owner, 2026-11-20). It was not ported, and its patterns and tests
  were not a spec. The only functional baseline is the WinForms studio on `origin/develop` plus
  `SCRIPTING-STUDIO-PARITY-INVENTORY.md` (T19). Facts about "the current WPF studio" in this plan are history: they say what was
  deleted, which old files were left alone (T30), and what to avoid. What happens to it during the rewrite is decided (T23, was D12): it is kept
  compiling with mechanical fixes only during phases 1-4 and deleted at the end of phase 5, on a long-lived
  branch.
- The user experience must stay recognisable (same regions, same features, same file formats, same IDE
  automation as WinForms), with visual polish and the layout improvements in section 4. When in doubt about
  how something should behave, check the WinForms version on `origin/develop` and the parity inventory, then
  the decision log; ask the owner only when those disagree or are silent.
- Nickelony packages are pre-release. Breaking changes between previews are expected. Pin versions through
  the properties in `Directory.Build.props` and bump them deliberately.
- The Nickelony libraries ship no `IServiceCollection` helpers. This repository uses
  `Microsoft.Extensions.DependencyInjection`; write our own registration extensions around their
  constructors.
- The best reference for wiring the Nickelony stack into a WPF IDE is the sample host:
  `../LanguageServer/shared/Samples/Workbench/SampleWorkbench.cs` (composition root),
  `SampleCommands.cs`, `SampleTabs*.cs`, `SampleDocuments.cs`, `SampleExplorer.cs`,
  `SampleFindAndReplace.cs`, `SampleAgentBridge.cs`, and `../LanguageServer/samples/Nickelony.Samples.Wpf/SampleWindow.cs`
  (shell, docking, panels), `SampleKeyBindingsWindow.cs` (shortcut editor). Package guides live in
  `../LanguageServer/docs/` (start with `ConsumerIntegrationImportMap.md`, `DockingGuide.md`,
  `DocumentStoreGuide.md`, `DocumentViewsGuide.md`, `CommandsGuide.md`, `CommandsSurfacesGuide.md`,
  `CommandsAgentBridgeGuide.md`, `QuickPickPaletteGuide.md`, `TreeListGuide.md`, `FileOperationsGuide.md`,
  `EditorLanguageFeaturesGuide.md`, `FileWatchingGuide.md`). `SampleDocuments.cs` and
  `MarkdownPreviewView.cs` are in `../LanguageServer/shared/Samples/Documents/`, not `Workbench/`.
- The local WPF view reference that `AGENTS.md` names for new views:
  `TombLib/TombLib.WPF/Views/GeometryIOSettingsWindow.xaml` and its view model
  (`TombLib/TombLib.WPF/ViewModels/GeometryIOSettingsWindowViewModel.cs`). `AGENTS.md` names a
  `TombLib.Forms` path that does not exist.

### 0.1 Build, test and run

- Branch: the long-lived branch of T23 is the current branch `Nickelony/Toolkit-preview.50` (confirmed by the
  owner in phase 0, 2026-11-22; nothing is pushed). This plan, `SCRIPTING-STUDIO-PARITY-INVENTORY.md`,
  `TOMBIDE-PROJECT-REDESIGN-SEED.md`, the staged themes folder `TombLib/TombLib.Scripting.Wpf/Themes/` and the
  `ExternalResources.md` theme pins were committed in `7e4ac4fe9`.
- WinForms baseline side by side: from the end of phase 5 until phase 6 (TRNG usable end to end, T45) the
  branch has no usable studio, and until phase 9 for the other languages (T23).
  Keep a separate worktree of `origin/develop` (for example `git worktree add ../tomb-gate4-develop
  origin/develop`, outside this repository) built once, so the WinForms studio can be run next to the new one
  for comparison. Never check `origin/develop` out over this working tree. Set up on 2026-11-22:
  `C:\Users\Nicke\source\repos\tomb-gate4-develop` (detached HEAD at `origin/develop` `87657e25d`, 2026-11-12),
  built Debug x64 with 0 errors; it targets `net6.0-windows`, so run
  `C:\Users\Nicke\source\repos\tomb-gate4-develop\Build (x64)\net6.0-windows\TombIDE.exe`. To refresh it:
  `git fetch origin`, then in that folder `git checkout --detach origin/develop` and rebuild.
- Solution: `Tomb Editor.sln` at the repo root. Target framework default: `net8.0-windows`
  (`Directory.Build.props`).
- Restore and build (as `.github/workflows/job_build.yml` does):
  `dotnet restore "Tomb Editor.sln" -p:Platform=x64`, then
  `dotnet build "Tomb Editor.sln" -c Debug -p:Platform=x64` (or `-c Release`).
- A full rebuild that is known to work (2026-11-20, about 20 s, 0 errors):
  `"C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" "Tomb Editor.sln" -t:Rebuild -p:Configuration=Debug -p:Platform=x64 -restore -m`.
  Use it when the IDE build leaves files missing.
- Output: shared output path `Build (x64)\net8.0-windows\` (Debug) and `BuildRelease (x64)\net8.0-windows\`
  (Release). Run `Build (x64)\net8.0-windows\TombIDE.exe`. Content folders `Configs`, `Resources` and `TIDE`
  must be present next to it. Projects that move to `net8.0` build to `Build (x64)\net8.0\`; verify their
  content files still land next to `TombIDE.exe` (see 7.1).
- Feeds and sibling repos: `NuGet.config` (that spelling) adds `LanguageServerLocal` =
  `../LanguageServer/artifacts/packages`. NG_Scripter.NET is consumed as a `ProjectReference` to
  `../NG_Scripter.NET/TRNGScriptCompiler/TRNGScriptCompiler.csproj` (T13, D7 decided), so building needs a
  sibling `../NG_Scripter.NET` checkout next to `../LanguageServer`. Both exist only on the owner's machine,
  so the branch builds locally only; CI cannot build it (CI test paths are also stale).
- Tests: MSTest 2.2.10. `dotnet test Tests/TombLib.Tests/TombLib.Tests.csproj -p:Platform=x64`, then
  `Tests/TombLib.Scripting.Tests`, `Tests/TombEditor.Tests`, `WadTool.Tests`, `SoundTool.Tests`. STA helpers:
  `Tests/TombLib.Tests/StaTest.cs`, `Tests/TombEditor.Tests/ScriptingStudio/StaTestHelper.cs`.
  `Tests/TombLib.Scripting.Tests` is in the solution since phase 1 (non-STA, tab-indented; it reads the editor host and the workbench projects as
  metadata, so build the solution before running it).
- "All tests pass" in the phase gate. The old-studio tests (`Tests/TombEditor.Tests/ScriptingStudio`, and the tests of
  `TombLib.Scripting.UI` in `Tests/TombLib.Tests`) were kept compiling with mechanical fixes during phases 1-4 (T23) and were
  deleted with the old WPF studio at the end of phase 5. They were never a spec (T19). The studio's tests are in
  `Tests/TombIDE.ScriptingStudio.Tests`.
- Diagnosing a hang: `dotnet-stack report -p PID` (installed in `~/.dotnet/tools`) prints managed stacks.
  TombIDE writes `TombIDELog.txt` next to its exe (phase 5, T42), as Tomb Editor writes `TombEditorLog.txt`.
- Sample projects: the agent needs one TR4, one TRNG, one TR2 or TR3, one TRX (TR1X/TR2X/TR3X) and one TEN
  project. Create them with the TombIDE new-project wizard (Start window), or ask the owner for real ones
  (needed for the NG_Scripter.NET parity spike and the performance pass).
- Files: settings under `<ProgramDir>\Configs` (`DefaultPaths.ConfigsDirectory`), editor configs in
  `Configs\TextEditors`, localization in `TombLib/TombLib.WPF/Resources/Localization/EN/*.json`. Per-project
  state lives in `<project root>\.tide` (T46): `settings.json` (shareable) and `state\` (machine-local, git
  ignored). Drafts of unsaved text live in user data, not in the project: `%LocalAppData%\TombIDE\drafts`
  (phase 5 confirms the exact folder).
- NG_Scripter.NET (`../NG_Scripter.NET`) is referenced as a project (T13). It has its own `global.json`
  (.NET SDK 10.0.100), `Directory.Build.props`/`.targets` (multi-target `net8.0;net10.0`, `LangVersion` 12,
  analyzers, `GenerateDocumentationFile`, warnings as errors for XML docs); phase 0 checks that these do not
  break the tomb-gate4 build. Record the NG_Scripter.NET commit the branch was verified against (pin by
  commit). It had uncommitted changes on 2026-11-20 (`LanguageParserTests.cs`,
  `docs/differences/language-files.md`); build and verify against a committed state. Verified against `6cbffc5` (`develop`, 2026-11-22: the
  `TRNGScriptCompiler.Core` split and the pre-release design-audit tests on top of `d43d28c`, reviewed and fixed;
  the owner's two staged files were committed there as `65f5139` and the checkout is clean, so the note on them
  below is history; tomb-gate4 Debug x64 rebuild with 0 errors, tests 526 / 1162 (+9 skipped) / 424 / 7 / 13).
  Before that, verified against
  `d43d28c` (`develop`, 2026-11-22, "Record the spot check of the codes fix wave", T48 compiler-emitted codes and folding kinds, merged from the
  `NG_Scripter.NET-codes` branch; on top of `0936f4e`, "Pin the counts of the Customize and Parameters subcommands", the consistency tests move, and
  `e7443fc`, which is T48 stage A: `TRNGScriptCompiler.LanguageService`, reviewed, fixed and spot-checked; `87587f8`, `412c795` and `96dac79`
  before it; the `NG_Scripter.NET-adapters` worktree is removed); tomb-gate4 builds with 0 errors against it (Debug and Release
  x64 with the plain commands below, `dotnet build` of the solution, all tests pass). The two staged files named
  above were still staged in the checkout on 2026-11-22; they do not touch the library sources, but the staged
  `TRNGScriptCompiler.Tests/Language/LanguageParserTests.cs` failed the Stanza gate (ZA0013, line 20) of
  NG_Scripter.NET's own builds, so `TRNGScriptCompiler.Tests` may not build there, and `dotnet test`, the parity
  tests and the documentation gates that phase 2 (T48) relies on cannot run there, until the owner fixes or
  unstages it. The sibling checkout `../NG_Scripter.NET` is required next to `../LanguageServer`. Stanza now
  gates only NG_Scripter.NET's own builds: TombIDE builds never run NG_Scripter.NET's Stanza analyzers unless
  `StanzaRepoRoot` is set explicitly, so do not set the `StanzaRepoRoot` environment variable in a shell that
  builds TombIDE (and never switch analyzers off here to hide drift; drift is fixed in NG_Scripter.NET).
- From T48 on NG_Scripter.NET is also the home of a second project, `TRNGScriptCompiler.LanguageService` (and its
  tests), in the same checkout. It is referenced and built under the same sibling-checkout rules as the compiler
  (own `global.json` and analyzers; verify `dotnet build` and the MSBuild command above after every
  pin bump), so the sibling build surface doubles. During the plan the pin is a commit; a release pins a tag
  (phase 10, T44).
- Primary sources when a ClassicScript question is not settled by NG_Scripter.NET, its parity decisions or the
  WinForms studio (owner, 2026-11-22): the original TRNG source code (http://www.trlevelmanager.eu/trng_source.htm)
  and the original TR4 engine sources (https://github.com/Trxyebeep/tomb4-legacy). NG_Scripter.NET's
  `scripter_constants.txt` is the most up-to-date constants file; the copy in `TIDE/NGC` is older and is never
  used as a data source.
  Agents may download and extract these sources for research and parity checks (owner, 2026-11-22). Keep them
  in one folder only, `C:\Users\Nicke\source\repos\tomb-gate4-sources\<name>` (a sibling of the worktrees, never
  inside a repository and never at a drive root), treat them as read-only reference data (do not build or run
  anything inside that folder), and note each download with its URL and date in a `SOURCES.txt` there. Delete
  the whole folder once the plan no longer needs it (phase 10 clean-up).

## 1. Findings

### 1.1 TombLib.Scripting.*

- No project is UI-free. All five set `UseWPF=true`; the four language projects reference AvalonEdit and
  `TombLib.Scripting.UI`. Domain code (catalogs, parsers, compilers) imports `TombLib.Scripting.UI.Extensions`
  and `.IO` for plain helpers (`StringExtensions`, `ScriptDirectoryCopier`).
- `TombIDE.ProjectMaster` references the whole ClassicScript WPF stack for one mnemonic lookup in
  `Services/Plugins/Deployment/TRNGPluginDeploymentService.cs`.
- `TombLib.Scripting.UI` (8.8k lines) is the editor framework plus unrelated pieces. `TextEditorBase` is about
  2.4k lines in 7 partial files. It holds Lua-specific TextMate code (`LuaTextMateSyntaxHighlighting`,
  `LuaBuiltInTextMateThemeDefaults`, `LuaFallbackHighlightingLoader`). Its references to `DarkUI`,
  `DarkUI.WPF`, `TombLib` and `UseWindowsForms` appear unused.
- It duplicates CodeKit: `CompletionData`, `TextCompletionWindowStyle`, `PopupShell`, `EditorToolTipPresenter`,
  `TextSignatureHelpPopupPresenter`, `TextWorkspaceEditApplier` (550), `ContentChangedWorker` (385),
  `ContentPersistenceCoordinator` (260), `ErrorDetectionWorker` (332), `TextDiagnosticsCoordinator`.
- There is no language abstraction. Each language subclasses `TextEditorBase` and implements CodeKit
  `I*Provider` contracts directly (the contract shape the target keeps; their behaviour is verified against
  WinForms, not trusted as is). Lua goes through `Nickelony.Lsp.Lua`. The only registry is
  host-side.
- Feature coverage gaps: no folding provider anywhere; GameFlow has no diagnostics and no signature help.
- Duplication: three `ColorScheme`, three `SyntaxHighlighting`, three `ScriptReplacer`, two
  `LanguageStringWriter`, two `ErrorDetector`, four `ConfigurationDefaults`; four themes copied per language;
  GameFlow and TRX document services and editor configurations are near clones; three compilers with similar
  `Subprocess` scaffolding and no common interface.
- Writers (`ScriptReplacer`, `LanguageStringWriter`, `TombEngineLanguageScriptService`) mutate a live
  `TextEditorBase` or AvalonEdit `TextDocument` instead of producing `TextEdit`s from an `ITextSnapshot`.
- Reference data is loaded from `AppContext.BaseDirectory` through static paths (`ScriptingPaths.Default`,
  `ClassicScriptCompilerPaths.Default`, static `GameFlowDefinitionCatalog`).
- Tests: `Tests/TombLib.Scripting.Tests` is an empty csproj not in the solution.
  `Tests/TombLib.LanguageServer.*.Tests` are leftover `bin`/`obj` folders only. The real tests (about 14k lines)
  are in `Tests/TombLib.Tests` (folders `ClassicScript`, `TRX`, `Lua`, `GameFlow`, `Editors`, `Completion`,
  `Navigation`, `Diagnostics`, `Text`, `ViewModels`, `Architecture`) and need WPF/STA even for pure logic.
  Architecture tests freeze the current UI-coupled layering (`LanguageProviders_ReferenceTheFrameworkAdapter`).
- Tomb Editor does not embed a script editor. It has its own regex Lua scanner
  (`TombLib/TombLib/Utils/ScriptingUtils.cs`, used by
  `TombEditor/Features/Dialogs/EventSetEditor/LevelScriptViewModel.cs`) that shares nothing with
  `LuaLineParser`.

### 1.2 TombIDE.ScriptingStudio (22k lines, current WPF version: not a reference)

Recorded only to explain why it is replaced and what to delete or migrate. None of it is a model for the new
studio.

Hosting: `TombIDE/TombIDE/Forms/FormMain.cs` calls `IScriptingStudioShellFactory.Create(ide)` and
`Mount(tabPage, form)`. The studio is a WPF `RootShellView` in an `ElementHost` on one WinForms tab. A WinEvent
hook forwards foreground changes. `IDE.Instance` is still used directly in 8 places.

Structural problems:

- One language per workspace. `ScriptingWorkspaceProfileSelector.cs:40-46` picks a single workspace kind from
  the game version. TR4/TRNG and TRX can add Lua only through a global "Enable Lua documents" toggle per kind
  (effective after reopening), which mostly widens the file filter (`"*.txt|*.lua"`). Menus, toolbar,
  settings pages, the automation provider, the build, the new-file comment prefix and the TEN API stubs all
  stay tied to the single kind. A real ClassicScript + Lua engine is not supported.
- No language plug-in model. Per-language behaviour is spread over about five parallel switch tables
  (`ScriptingWorkspaceProfileSelector` 395 lines, `ScriptingWorkspaceCommandSurfaceFactory`,
  `TypedDocumentCommandSurfaceProvider`, `ScriptingSettingsWindowViewModel` 737 lines,
  `ScriptingMessageService` 471 lines) plus `is LuaEditor` / `is ClassicScriptEditor` checks in the workbench
  coordinators, document controller and diagnostics.
- Overlapping coordination layers: `WorkbenchService` -> `WorkbenchComponents` -> 9 coordinators, a
  25-argument `WorkbenchComposition` bag, `ShellWorkbenchSettings` delegate bag, four hops to read the dock
  layout XML, three dock-layout save paths, pane toggling in four places.
- Forwarding layers: `*ToolWindow : StudioDockPane` re-raises its VM's events; `AvalonDockHostAdapter`,
  `MenuService` -> `StudioMenuStrip` -> `StudioMenuStripView` (and the same for toolbar and status bar).
- A parallel document model: `EditorDocumentController` (4 partial files, 1k lines) keeps `_openEditors`
  beside the CodeKit `IDocumentStore` / `IDocumentViewCoordinator`.
- Commands are a 52-value `UICommand` enum routed by `WorkbenchCommandRouter.cs` (371 lines, three switches). Menu shortcut text is typed by hand and
  can disagree with the real bindings.
- Naming and placement: `Controls/` holds the document controller; `ClassicScript/` holds the reference
  browser; `Navigation/` holds pane wrappers; `Lua*` names on generic LSP plumbing; `LuaDiagnostics` pane
  shows every language's diagnostics; "ToolStrip" names on WPF controls; namespaces that do not match
  folders.
- WinForms leftovers in WPF code: `DarkTreeNode` as an outline intermediate, `DarkMessageBox`, `DialogResult`,
  `Form.ActiveForm` as dialog owner, `CustomTabControl.dll` reference (unused).
- Dead code (verified by grep): `FileTreeViewHelper`, `ToolStripExtensions`, `UIElementArgs`,
  `StudioWindowFocusService`, `IStudioWorkspaceAutomationProvider.HandleIDEEvent`, most of `NativeMethods.cs`,
  `IdeScriptingMessageBridge` and `IdeScriptingLifecycleService` in `TombIDE.Shared`.
- The string-table editor (`Editors/ClassicScript/StringEditor`) is a `UserControl` that is also the editor
  model, with its own parser (`ContentReader`/`ContentBuilder`) that duplicates
  `TombLib.Scripting.ClassicScript.StringTables`, and its own undo stack.

UI and interaction problems:

- Shortcuts are dispatched from `TextEditorBase.KeyDown` only. They do nothing while a tool pane has focus.
- Default bindings collide with editor behaviour (Ctrl+Left/Right, Delete, Ctrl+Delete, F1).
- Blocking work on the UI thread: full recursive explorer rescan on every watcher event, about 10
  `.GetAwaiter().GetResult()` calls in file operations and close paths, synchronous compile and log read.
- Find and Replace is a floating window (current document or all tabs). No find in files. Results are keyed
  by display name, so untitled documents cannot be navigated.
- Outline navigates on selection change (arrow keys move the caret) and matches nodes by text.
- Reference browser is a `DataTable` with a magic filter column, raw XML headers and fixed column indices;
  details open a second always-on-top window.
- Compiler log rebuilds a `FlowDocument` with hard-coded colours on every update; no click-to-line.
- No icons in the file tree, modal prompts for new/rename, no drag and drop, no virtualization on trees.
- Settings dialog is modal, fixed size, hard-coded English, "Apply" closes it, no shortcut editor.
- Hard-coded sizes, colours and English strings across views; two localization systems in use.

Tests: `Tests/TombEditor.Tests/ScriptingStudio` (53 files, about 13k lines) construct internals directly and
use reflection on private fields in 8 files. They protect the broken architecture and are not a spec; they
are deleted with the current WPF studio (T23). New tests are written from the WinForms behaviour and the
parity inventory.

### 1.3 Domain knowledge that must survive the rewrite

- ClassicScript build: `TombLib.Scripting.ClassicScript.Compilers` (`NGCompiler`, `TR4Compiler`,
  `ClassicScriptCompilerPaths`, `CompilerFileCopy`). NG today: register libraries, run NGC with
  `"<VGE>\Script.txt" -Log -NoMsgBox -NoWait -Concise`, read `<VGE>\LastCompilerLog.txt`. The
  `UseNewInclude` flag applies to this NG_Center (NGC.exe) path only; NG_Scripter.NET resolves `#INCLUDE`
  natively (its PD-16, PD-17, PD-37) and `TRNGCompilerOptions` has no such option (T13). TR4 vs TRNG is
  chosen by the project's game version (fixed per project; the user never switches engines). For TRNG the
  first release ships both compilers (T13): NG_Scripter.NET (section 1.5) is the default, and the NG_Center
  path is kept exactly as it works today, behind a temporary build-only option.
- GameFlow build: `ScriptCompiler.ClassicCompile` and `CompileTR3Version2Plus`, the TR3 path gated on the
  engine EXE `ProductVersion >= 2.0.0.0`, output to `<engine>\data`.
- Reference data: `ClassicScriptReferenceTableService`, `ClassicScriptMnemonicCatalogService`,
  `ClassicScriptCommandCatalogService.OldCommands/NewCommands`, `ClassicScriptReferenceInfoService`, the
  plain-text descriptions (`Descriptions/*.md`, see T18; reference tables are JSON), the TRNG manual PDF
  location (`DefaultPaths.ResourcesDirectory\ClassicScript`),
  `GameFlowDocumentationPaths.MainManualPath`. Display rule: command names get a trailing `=` except
  `#directives` and `Unknown` (verify against the WinForms reference browser on `origin/develop`).
- IDE automation (silent actions) driven by `IDE` events and messenger requests: append level script, add
  level string, add plugin entry, add NG string, script presence check, string presence check, rename level
  (parity inventory section 10). As in WinForms, each must work whether the target file is open or closed.
- Path conventions via `PathHelper.GetScriptFilePath/GetLanguageFilePath` (`script.txt`, `english.txt`,
  NG language file, `Scripts\Engine` ignored for Lua). WinForms refuses to rename or delete `script.txt` and
  `english.txt` (ClassicScript only); the new studio asks for confirmation for every required file instead (T33).
- TRX: `TRXGameFlowSchemaService` (schema-driven completion and hover), `gameflow.schema.json`.
- Lua: `TENApiService.InjectTENApi(project, engineVersion)` generates the TEN API stubs into
  `<script folder>/.API` and copies `TIDE/TEN/.luarc.json` (`workspace.library: [".API"]`, `duplicate-set-field`
  disabled) into the script root; engine install and update call it, and the current WPF studio also calls it
  before LuaLS starts and repeats the suppression in code (both redundant, T32); bundled
  `TIDE\LuaLS\bin\lua-language-server.exe`; friendly message when
  the server is missing; LSP positions are 0-based while the editor is 1-based; reference search staleness
  checks (request generation plus document version).
- Persisted data (T30): configuration is not migrated. `<ConfigsDirectory>\TombIDEScriptingStudioAddonSettings.xml`
  (shell settings, dock layout, shortcut overrides keyed by `UICommandIds`), the per-language `ConfigurationBase`
  XML editor configs and user colour scheme files are left in place and never read. Only user content is
  carried over: session backups of unsaved text (the restore prompt in phase 5).

### 1.4 What the sister libraries give us

| Need | Package | Notes |
| --- | --- | --- |
| One command catalog for menus, toolbar, context menus, shortcuts, palette, agent | `Toolkit.Commands`, `Commands.Surface(.Wpf)`, `KeyBindings(.Wpf)`, `QuickPick(.Wpf/.Commands)` | Commands bound to menus, keys or palette run with no arguments (use `Preset`). A command must not open a dialog; collect input first. `WithFormerIds` migrates old ids. |
| Shortcut overrides, palette recents, settings files | `Toolkit.Settings(.KeyBindings/.QuickPick)` | Storage only (`JsonDocumentStore<T>` with upgrades, conflict policy). No settings UI. |
| Command palette, quick open, go to symbol, go to line | `QuickPick.Wpf`, `QuickPick.Files`, CodeKit `DocumentSymbolQuickPickProvider`, `GoToLineQuickPickProvider` | Prefix modes. |
| Document store, tabs, dirty state, external changes, autosave, drafts | `CodeKit.Documents`, `Documents.Views`, `Documents.Views.Wpf` | Already partly used. `EditorLayout`, `EditorTabCloser`, `DocumentAutosaver`, `FileReloadCoordinator`, `DocumentDraftStore`. |
| Docking host with document tabs and tool panels | `CodeKit.Documents.Views.Docking(.AvalonDock.Wpf)` | `EditorAvalonDockPresenter`, `DockedPanel`, `DockingLayoutStore`. Requires AvalonDock `[5.0.2, 6.0.0)`; this repo uses 5.0.2 (D1). |
| Editor behaviours | `CodeKit.Editor(.Wpf)` | `FindBar`, `LineEditing`, comments, auto-closing, indentation, bookmarks, navigation history, `OutputLinkScanner`, `ProblemTracker`. |
| Language feature UI | `CodeKit.LanguageFeatures(.Controllers/.Wpf)` | In-process providers get completion, hover, signature help, squiggles, folding, breadcrumbs, sticky scroll, code actions for free. Outline and Problems views are host-built over `IDocumentSymbolProvider` and `ProblemTracker`. |
| Highlighting and themes | `CodeKit.TextMate(.Wpf)`, `CodeKit.Themes`, `CodeKit.Editor` `RegexHighlightingRuleSet` | TextMate grammar files per language; VS Code theme JSON; Light/Dark dictionaries per package. |
| Lua | `Lsp.Lua`, `Lsp.Provider`, `Lsp.Client` | Restart policy, document sync, workspace watching. Host still owns exe path, provider lifetime, event marshalling, restart command, startup failure UI. |
| File explorer | `Toolkit.TreeList(.Wpf/.Files)`, `Toolkit.FileOperations`, `CodeKit.Documents.Views.FileOperations` | Virtualized tree, inline rename, fuzzy filter, drag and drop, cut/copy/paste, undoable file operations that keep open tabs in step. Rows draw glyph text: real icons need a custom row. Participant steps run on a pool thread. |
| Find in files | `Toolkit.FileSearch`, `Toolkit.TextSearch` | Streaming, globs, reads unsaved buffers, plans replacements. Results view is host-built. |
| Build output to problems | `Toolkit.Tasks`, `CodeKit.Editor.Tasks` | Problem matchers; feed `ProblemTracker`. |
| Undo for non-text operations | `Toolkit.Undo(.Commands)` | One command run is one undo step. |
| Message boxes, prompts | `Toolkit.MessageBox.Wpf` | Async, themed, overlay mode. |
| Per-project UI state | `Toolkit.WorkspaceState`, CodeKit `BookmarkWorkspaceStore` | `<project root>\.tide\state` (the `WorkspaceStateStore` constructor takes the state folder path and a `WorkspaceStateStoreOptions`), bookmarks through `BookmarkWorkspaceStore`; drafts through `CreateInUserData` (T46). |
| Progress | `Toolkit.Operations`, `Windowing.Operations` | Status bar and taskbar progress. |
| AI agent bridge | `Toolkit.Commands.Mcp` (+ `.Mcp.Lua`), `CodeKit.Editor.Commands` | MCP over a current-user named pipe; explicit allow rule; optional per-run approval; `--mcp-relay` launch mode. |

### 1.5 NG_Scripter.NET as the ClassicScript (TRNG) language backend

`../NG_Scripter.NET` is a byte-faithful C# port of the VB6 TRNG script compiler (library
`TRNGScriptCompiler`, console host `TRNGScriptCompiler.Cli` = `NG_Scripter.exe`, tests, parity scripts; targets
`net8.0;net10.0`; MIT; docs in `docs/ARCHITECTURE.md`, `docs/PARITY-DECISIONS.md`,
`docs/DIFFERENCES-FROM-VB6.md`). It is not packaged as a NuGet and is consumed as a project reference (T13).

Public surface that matters to us:

- `TRNGScriptCompiler.Hosting.CompilationHost : IDiagnosticsProvider, IDisposable` -
  `GetDiagnosticsAsync(TRNGCompilerOptions options, IReadOnlyDictionary<string, string>? dirtyFiles, CancellationToken)`.
  Runs a full project analysis (script, `#INCLUDE` files, language files, plugin scripts, constants) on the
  thread pool. Unsaved buffers are passed as `dirtyFiles` (full path -> text) through a `VirtualFileSystem`
  overlay. A newer request cancels the older one; results carry a `Generation` so stale ones are dropped.
- `DiagnosticsResult { Generation, Success, IsCanceled, Diagnostics, Log }`.
- `CompilerDiagnostic { LineNumber (1-based, null = not tied to a line), Column (0-based UTF-16), Length,
  Severity (Hint/Warning/Error), Message, SourceFile, Exception }`. `Column = 0` and `Length = 0` means the
  whole line; `Length = 0` alone means "to end of line"; a line continued with `>` counts in its first
  physical line; the line ends where its comment starts.
- Instance methods `TRNGCompiler.Analyze(options, overlay, ct) -> AnalysisResult` and
  `TRNGCompiler.Compile(options, ct) -> CompileResult { Success, Diagnostics, Log, PublishedFiles }`. Compile
  writes `Script.dat`, the main language `.dat` and `IF_CRYPTIC` images into the engine folder; a failed
  compile leaves the previous outputs in place.
- `TRNGCompilerOptions` holds `EngineDirectory`, `ScriptDirectory`, `PluginDirectory`, `ConstantsFilePath`
  (the shipped `scripter_constants.txt`), main language selection and `DeterministicSeed` (security-block
  padding is random unless it is set; needed for byte comparisons). No `#INCLUDE` method flag.
- Name clashes: NG_Scripter.NET's `IDiagnosticsProvider` and `DiagnosticSeverity` collide with CodeKit types
  of the same names; use `using` aliases in the adapter files.
- The parsed script model (`ParsedScript`, `NgScriptModel`, `NgCommandCatalog`, ...) is internal, the parser
  stops at the first error (VB6 behaviour, which must not change) and the lexer yields no token stream, so
  editor features cannot be built on the compiler's parser as it stands. T48 settles this: NG_Scripter.NET is
  the source of truth for the ClassicScript language, and its language features live in a separate project
  beside the compiler, delivered in two stages (below).
- Timing finding (2026-11-22, corrected by the phase 0 T13 spike): the 80-105 ms of the first probe was path
  casing resolution (`PathResolver.ResolveFullPath` lists every ancestor folder, and the probe ran under
  `%TEMP%` with about 257,000 entries), not the constants file. From an ordinary path a warm `CompilationHost`
  run takes 5 ms (preset project) to 29 ms (8,358 lines), and the constants, `Objects.h` and plugin reads cost
  only 4-8 ms of that. Debounced project
  diagnostics are fine as planned; typing features (completion, signature help, semantic tokens) need a
  per-document tolerant parse, not a full analysis (a cached project environment is an optimisation that saves
  only those 4-8 ms).

Consequences for the plan:

- ClassicScript on TRNG projects gets an in-process "fake LSP": an `IDiagnosticsSource` over
  `CompilationHost` that analyses the whole project on a short debounce after each edit, with open buffers
  from the document store as the overlay, and publishes per-file diagnostics to the squiggles and the
  Problems list. It replaces the regex `ClassicScriptDiagnosticsProvider` (was `ErrorDetector`) for TRNG projects (one answerer per language). TR4
  projects keep the TombLib provider.
  The diagnostics always come from NG_Scripter.NET, whichever compiler the build uses.
- The default TRNG build becomes an in-process `IScriptBuilder` over `TRNGCompiler.Compile`: no external
  process, no log file to parse, structured diagnostics, cancellation. It is fast enough to offer **build on
  save**. Its flow is designed from scratch; it does not mirror NG_Center's copy-to-VGE and
  `LastCompilerLog.txt` flow, which behaves entirely differently.
- NG_Center (NGC.exe) stays for the first release as the old compiler, unchanged, selected only by a
  temporary build-only option; build on save is unavailable while it is selected (T13).
- Consumption: a `ProjectReference` to `../NG_Scripter.NET/TRNGScriptCompiler/TRNGScriptCompiler.csproj`
  (D7 decided, option b), pinned by commit; no NuGet pack step. T48 adds `TRNGScriptCompiler.LanguageService`
  the same way.
- Language features (T48): stage A (phase 2) gives ClassicScript a UI-free language service in NG_Scripter.NET
  with the reference data, the TextMate grammar, a tolerant syntax model, outline symbols, folding, `#INCLUDE`
  links, semantic tokens and the `tr4` / `trng` dialect flag. Stage B (after release 1) moves completion, hover,
  signature help, definition, next free index and rename onto it, then adds an LSP server and a VS Code
  extension. Until then release 1 keeps TombIDE's existing completion, hover and signature providers.

## 2. Target architecture

### 2.1 Layers

```text
Layer A  domain + language features (net8.0, no WPF, no AvalonEdit, no TombLib)
         TombLib.Scripting                      core abstractions, shared text helpers
         TombLib.Scripting.ClassicScript        catalogs, parsers, string tables, writers, build, providers
         TombLib.Scripting.GameFlowScript
         TombLib.Scripting.TRX
         TombLib.Scripting.Lua                  parser, TEN helpers, LSP profile, LSP-backed provider adapters
         TombLib.Scripting.Engines              engine profile data (JSON) and reader, builder and integration
                                                registries, engine script integrations (T34); references every
                                                language library
Layer B  editor UI (net8.0-windows, WPF + AvalonEdit + CodeKit WPF)
         TombLib.Scripting.Wpf                  new project (phase 3): generic script editor host driven by a
                                                language descriptor; no reference to TombLib.Scripting.UI
Legacy   TombLib.Scripting.UI                   kept unchanged in name, used only by the current WPF studio and its
                                                tests; deleted with them at the end of phase 5 (T23)
Layer C  shared workbench infrastructure (no scripting references; T38)
         TombLib.Workbench                      net8.0: command catalog and ids, runner, key binding service and
                                                override store, palette providers, agent bridge, DI helpers
         TombLib.Workbench.Wpf                  net8.0-windows: key dispatch, surface emitters, palette
                                                presenter, MessageBox service, Nickelony-to-DarkUI theme bridge,
                                                shared options shell (T16)
Layer D  application
         TombIDE.ScriptingStudio                shell, documents, language modules, feature panes
```

Allowed references:

- A -> CodeKit.Text, CodeKit.LanguageFeatures, CodeKit.LanguageFeatures.Controllers (neutral providers such as
  `StructuralFoldingRangeProvider` and `RegexDocumentSymbolProvider`), CodeKit.Editor (the whole package is
  net8.0; its WPF half is CodeKit.Editor.Wpf, which A never references), Toolkit.AsyncCoordination,
  Toolkit.FileEnumeration (`PathGlobFilter` for binding globs), Toolkit.LocalPaths (`LocalPath` and `LocalPathComparisonPolicy`,
  net8.0 and dependency-free, for the profile matcher and `ProjectStateFolder`), Toolkit.ColorSpaces (`RgbColor`, in the colour commands of
  `IScriptEditorCommands`, phase 3 review), Lsp.Provider.Abstractions, Lsp.Lua (Lua only;
  it brings Lsp.Provider and Lsp.Client), `TRNGScriptCompiler`, `TRNGScriptCompiler.Core` and `TRNGScriptCompiler.LanguageService`
  (ClassicScript only; the language service has its own neutral types and no package references, T48),
  Toolkit.Subprocess, Toolkit.TextFiles, Microsoft.Extensions.Logging.Abstractions (the `ILogger` of
  `LanguageBindingContext` and the Nickelony components), any other UI-free (net8.0) `Nickelony.*` package that
  benefits the code (owner, 2026-11-22: every Nickelony library may be used where it helps; add it to this list
  and the architecture tests when it is first referenced), and NCalc for ClassicScript only until T48 stage B
  (below). Never `PresentationFramework`, `WindowsBase`,
  `ICSharpCode.AvalonEdit`, `System.Windows.Forms`, `TombLib.WPF`, `TombLib` (it is net8.0-windows and pulls
  SharpDX, NAudio and AssimpNet; so no `TRVersion` in Layer A).
- Dependency outcomes from phase 1 (owner, 2026-11-22): NLog leaves the language libraries; they log through
  `ILogger` (T42 bridge in the studio). NCalc stays in ClassicScript only for `#DEFINE` arithmetic in
  `ClassicScriptIndexService` (next free index) and is removed in T48 stage B, when that feature uses
  NG_Scripter.NET's own VB6-faithful evaluation (NCalc may differ on integer division, precedence or hex).
  `Nickelony.Toolkit.ColorSpaces` leaves the language libraries with the regex highlighting classes (D2,
  phase 2 split); it is allowed in Layer B and wherever it still helps.
- Inside A: `TombLib.Scripting` <- each language library <- `TombLib.Scripting.Engines`. Languages never
  reference each other or the engines project.
- B -> A, CodeKit WPF packages, TombLib.WPF (localization, brushes), DarkUI.WPF. Never `TombLib.Scripting.UI`.
- Legacy (`TombLib.Scripting.UI`) -> A, its current packages. During phase 2 the reference flips: the language
  libraries stop referencing UI, and UI references the language libraries; it only has to keep compiling
  (mechanical fixes) until it is deleted at the end of phase 5 (T23).
- C -> `TombLib.Workbench`: neutral (net8.0) Toolkit packages only (Commands, Commands.Surface, KeyBindings,
  Settings, Settings.KeyBindings, QuickPick, QuickPick.Commands, Commands.Mcp). `TombLib.Workbench.Wpf`:
  `TombLib.Workbench`, Toolkit and CodeKit WPF packages (the theme bridge styles FindBar, the completion
  popup and the AvalonDock presenter), TombLib.WPF, DarkUI.WPF. Never TombLib.Scripting*.
- D -> everything above, TombIDE.Shared.
- Target frameworks: Layer A projects are `net8.0` (set `<TargetFramework>net8.0</TargetFramework>`
  explicitly; the `Directory.Build.props` default is `net8.0-windows`). The Nickelony neutral packages and
  NG_Scripter.NET (`net8.0;net10.0`) support `net8.0`. Each language project switches to `net8.0` in phase 2
  once it is UI-free. `TombLib.Workbench` is `net8.0` too; Layers B, D, `TombLib.Workbench.Wpf` and Legacy
  stay `net8.0-windows`.
- Localization: Layer A cannot use `ILocalizationService` (it lives in TombLib.WPF). Layer A returns message
  ids plus arguments for user-visible text (category names, column headers, missing-description messages,
  build messages), or invariant English for compiler diagnostics that come from NG_Scripter.NET or the
  language server; Layers B and D localize through `ILocalizationService`. New strings go to
  `TombLib/TombLib.WPF/Resources/Localization/EN/TombIDE.json`. How TombLib.WPF strings reach the Nickelony
  controls (FindBar, QuickPick, MessageBox, key-binding controls) was settled by the phase 0 localization
  spike: the studio-side `ControlStrings` adapter fills the libraries' options and labels records from
  `ILocalizationService` (T3 forbids Toolkit.Localization).
- `TombIDE.ProjectMaster` -> `TombLib.Scripting.ClassicScript` only (no WPF dependency follows).
- Tomb Editor -> C (commands, palette, agent bridge) and optionally A/B for Lua.
- Other hosts (Avalonia later): Layer A and `TombLib.Workbench` are UI-free; studio view models use
  `IUiDispatcher`, the neutral `EditorLayout` and the command catalog, never WPF types, so a second host
  replaces only Layer B, `TombLib.Workbench.Wpf` and the views (Nickelony ships Avalonia twins of most WPF
  packages).

Architecture tests (`Tests/TombLib.Scripting.Tests/Architecture`, which replaced the `Scripting*` tests of
`Tests/TombLib.Tests/Architecture` in phase 1) enforce these rules; they also read the project files and the restore
results, not only the compiled references. `TombLib.Scripting.UI` and the current WPF `TombIDE.ScriptingStudio` are exempt
until they are deleted (T23). The `TombLib.Scripting.Lua` helpers for TEN (the `Gameflow.lua` and `Strings.lua` writers) are
language helpers; the engine-agnostic rule of T32 is enforced on the studio's Lua module only.

### 2.2 Language abstraction (Layer A)

Two separate concepts (T33): a **language** is tooling for one file format and knows nothing about engines or
TombIDE; an **engine profile** says which languages an engine uses, where, how it builds, which reference data
it has, which files it needs, and how TombIDE edits its scripts (level registration). TombIDE mixed the two
(everything keyed on `TRVersion.Game`, builders, catalogs, protected files and level automation inside the
per-language studios, presence checks returned through `IDE.Instance.ScriptDefined`); the model below does
not carry that over.

```csharp
// A language: editor tooling for one file format. No engine, no TombIDE, no game version.
public interface IScriptLanguage
{
    ScriptLanguageId Id { get; }                         // "classicScript", "gameFlow", "trx", "lua"
    string DisplayName { get; }
    ScriptLanguageAssets Assets { get; }                 // language-configuration.json (comments, brackets,
                                                         // indentation, word pattern) and a TextMate grammar (D2)
    // Typed options object or validation issues; the defaults when options is null.
    ScriptLanguageOptionsResult ParseOptions(JsonElement? options);
    // Cheap and never blocks: servers and analysis hosts start lazily on first use.
    ILanguageFeatureSet CreateFeatures(LanguageBindingContext binding);
    IReadOnlyList<CustomEditorContribution> CustomEditors { get; } // e.g. the ClassicScript string table for
                                                         // language files, offered through "Open With"
}

// Owned by its binding; disposed when the workspace closes or the binding is removed (T35). The providers are
// in a record, so a language builds them with an object initializer and composes sets with `with`.
public interface ILanguageFeatureSet : IAsyncDisposable
{
    LanguageFeatures Features { get; }
}

// Nullable, init-only provider properties (not positional, so a new slot breaks nobody), modelled on
// ../LanguageServer/shared/Samples/Language/SampleLanguageFeatures.cs; `LanguageFeatures.None` has no slot filled.
public sealed record LanguageFeatures
{
    public ICompletionProvider? Completion { get; init; }
    public IHoverProvider? Hover { get; init; }
    // ... one property per slot
}
```

- `LanguageFeatures` exposes optional CodeKit providers (`ICompletionProvider`, `IHoverProvider`,
  `ISignatureHelpProvider`, `IDiagnosticsProvider`/`IDiagnosticsSource`, `IDocumentSymbolProvider`,
  `IFoldingRangeProvider`, `IDefinitionProvider`, `IReferenceProvider`, `IRenameProvider`,
  `IFormattingProvider`, `ISemanticTokensSource`, `ICodeActionProvider`) and an
  `IDocumentSynchronizationTarget` when the language needs open/change/close (Lua). A feature exists exactly
  when its provider is present: there is no separate capabilities flag set to keep in sync. Slots are init-only
  record properties, not default interface members: an object initializer rejects a misspelled or mistyped slot
  at compile time, where an interface default would silently stay `null` (decision log, phase 1 review).
  `LanguageFeatureSet` (sealed) is the standard `ILanguageFeatureSet`: it holds a `LanguageFeatures` and the
  backends the language created, and disposes them in reverse order.
- The record has one slot for every CodeKit provider that `SampleLanguageFeatures` wires, not only the twelve
  above (T47b; 29 slots in `../LanguageServer/shared/Samples/Language/SampleLanguageFeatures.cs:84-112`):
  also document highlights, selection ranges, type definition, declaration and implementation, range and
  on-type formatting, document links, inlay hints, code lenses, workspace symbols and diagnostic tags. The Lua
  feature set hands every slot to its `LanguageServerFeatureProvider` (as `SampleLanguageFeatures.FromServer`
  does, `:208-244`), so those LuaLS features come for free; a language fills only the slots it can answer.
- Server contracts are slots too, so the host reaches them without a type test: `ILanguageServerFeatureProvider` also
  implements `IFileOperationTarget` (will and did rename, delete and create; LuaLS updates `require` paths when a file
  moves), `IWorkspaceFolderTarget`, `IWillSaveTarget`, `IFeatureRefreshSource` (the server asks for a new request of
  semantic tokens, inlay hints or code lenses) and `IColorPresentationProvider` (the colour picker that goes with
  `DocumentColors`), so `LanguageFeatures` has `FileOperations`, `WorkspaceFolders`, `WillSave`, `FeatureRefresh` and
  `ColorPresentations` (37 slots in all; `IFileOperationTarget` and `IWorkspaceFolderTarget` are in
  `Nickelony.Lsp.Provider.Abstractions`, the other three in `CodeKit.LanguageFeatures`; names verified in preview.54). Not slots: resolvers (type-tested on the provider that offered the
  item) and the siblings only the owner of the provider needs (`ILanguageServerCapabilitiesSource`,
  `IWorkspaceSymbolReadiness`, `ISemanticTokenRangeTarget`), which the Lua module reads from its own reference.
  The core therefore references `Nickelony.Lsp.Provider.Abstractions` (allowed in 2.1; it brings only
  `CodeKit.LanguageFeatures` and `Toolkit.LocalPaths`).
- Comment syntax, brackets and indentation come from `language-configuration.json` only (no separate
  `CommentSyntax` type).
- `LanguageBindingContext` is what one binding sees (T35): the workspace folders (project root, script folder,
  engine folder, binding root), its own `LanguageBinding`, its typed options (from `ParseOptions`), a document
  snapshot source (open buffers from the store, closed files from disk), the resource locator and a logger
  (the `ILogger`-to-NLog bridge of T42). It does not expose the engine profile or its id, so a language cannot
  branch on the engine (T33). Features are created per binding, never per workspace.
- Lifetime (T35): the language creates its own backends. `LuaLanguage` creates one
  `LanguageServerFeatureProvider` per binding (it starts the server lazily; it is created with
  `ReportWorkspaceDiagnostics`, so Problems has a source for unopened Lua files, T47c);
  `ClassicScriptLanguage` creates one `CompilationHost` per TRNG binding. The feature set owns them and
  disposes them in `DisposeAsync`. The
  studio's Lua module (Layer D) only supplies the server executable path through the resource locator,
  observes server state, marshals events and offers the restart command (dispose and recreate the feature
  set). Pattern: `../LanguageServer/shared/Samples/Workbench/SampleServerSet.cs`.
- ClassicScript features (T48): `ClassicScriptLanguage` fills its document symbol, folding range, document link
  and semantic token slots from thin adapters over `TRNGScriptCompiler.LanguageService` (stage A; one adapter
  file per CodeKit provider, neutral types in, CodeKit types out) and passes the dialect (`tr4` / `trng`) from its
  options to it. The feature set owns the language service and its cached project environment next to the
  `CompilationHost`. Completion, hover, signature help and definition stay on the moved TombIDE providers until
  stage B replaces them behind the same slots. Diagnostics stay with `CompilationHost` (TR4: the TombLib
  provider).
- Every file opens in the text editor unless the user or a default picks a custom editor; a
  `CustomEditorContribution` names a file pattern, an optional content check, an editor factory and whether it
  is the default. As in WinForms, the ClassicScript string table is the default for a `.txt` that contains
  `[Strings]`, `[PSXStrings]`, `[PCStrings]` or `[ExtraNG]`, and "View Code" is "Open With" > text editor.
  Unmatched files open as plain text, which is a language like the others: `PlainTextLanguage` (core) has no grammar, no language
  configuration and no features, and `ScriptLanguageAssets` makes both files optional, so such a view logs nothing and probes no file
  (phase 3 review). There is no "document kind" enum.

#### Multi-language workspaces (T17)

A workspace is a composition of languages, never "a ClassicScript workspace" or "a Lua workspace". An engine
that supports ClassicScript and Lua together (and any later combination) must work with no code change in
the studio beyond registering the engine.

Shapes the design must support from day one (T17):

| Profile | Bindings |
| --- | --- |
| TR4 | ClassicScript (TR4 dialect) |
| TRNG | ClassicScript (TRNG dialect, NG_Scripter.NET) |
| TR2 / TR3 | GameFlow |
| TEN | Lua (TEN API in `.API`, T32) |
| TR1X / TR2X / TR3X | TRX (JSON5) + Lua, always on, all versions (T26) |
| Upcoming engine (D9) | ClassicScript + Lua (its own API) |
| Future | any number of bindings, including the same language more than once (e.g. two Lua bindings with different roots) |

```csharp
// An engine: which languages where, how it builds, its data, its required files, its script integration.
public sealed record ScriptEngineProfile(
    ScriptEngineProfileId Id,                    // "tr4", "trng", "tr2", "tr3", "trx", "ten", "<new engine>"
    IReadOnlyList<LanguageBinding> Languages,    // one or more; order = default precedence for file matching
    IReadOnlyList<BuilderBinding> Builders,      // zero or more, in build order (below)
    IReadOnlyList<string> RequiredFiles,         // files the engine needs: script.txt, english.txt, Gameflow.lua, ...
    IReadOnlyList<CatalogSource> Catalogs,       // Script Catalog data for this engine (T18)
    ScriptIntegrationId? IntegrationId);         // engine script integration (level registration), null = none

public sealed record LanguageBinding(
    ScriptLanguageId Language,
    string RootFolder,                           // relative to the script folder, e.g. "." or "Scripts"
    IReadOnlyList<string> Include,               // globs: "*.txt", "Includes/**/*.txt", "**/*.lua"
    IReadOnlyList<string> Exclude,               // "Engine/**" for TEN's bundled Lua
    JsonElement? Options);                       // language-owned, typed and validated by the language
                                                 // (ClassicScript: dialect tr4/trng, NG constants file)

public sealed record BuilderBinding(
    ScriptBuilderId BuilderId,                   // "ngScripter", "ngCenter", "tr4Script", "gameFlow2", "gameFlow3"
    IReadOnlyList<string> Triggers);             // globs whose save runs this builder on build on save

public sealed record CatalogSource(
    CatalogSourceId SourceId,                    // the source reader: "ngReference", "jsonTable", ...
    ScriptLanguageId? Language,                  // groups the catalog in the catalog list, null = none
    JsonElement? Options);                       // reader-owned and validated by the reader; a file-based
                                                 // reader names its folder here ("dataFolder", below Resources)
```

Rules:

- Identifiers are small sealed record classes, never bare strings: `ScriptLanguageId`, `ScriptEngineProfileId`,
  `ScriptBuilderId`, `ScriptIntegrationId` and `CatalogSourceId` (a validated, get-only `Value`, ordinal equality, no
  usable default, so a builder id cannot be passed where a language id is expected). The profile reader of phase 2
  converts the JSON strings (one shared converter).
- Engine-specific things live in the engine profile, not in a language: builders (ClassicScript alone has three
  compilers: the TR4 one, NG_Scripter.NET and NG_Center), the Script Catalog data (mnemonics, OCBs, slot and
  sound indices are engine data; plugin mnemonics are TRNG data), the required files and the level automation.
  The same language can therefore serve several engines with different builders and data.
- The profile records live in `TombLib.Scripting` and know nothing about `TRVersion` (Layer A rule, 2.1).
  The profiles themselves are JSON data files in `TombLib.Scripting.Engines` (one per engine, read by a
  small reader with schema validation, T34), so the later engine package manifest
  (`TOMBIDE-PROJECT-REDESIGN-SEED.md` goal 3) is a file move, not a redesign. `ScriptEngineProfileCatalog`
  lives in Layer D (the studio, phase 6) and only maps `TRVersion.Game` (later the manifest in the engine
  folder) to a profile id; it is the only place that reads `TRVersion.Game`. Adding an engine is one profile
  file (later one manifest), its builder or integration if it needs new code, and, if needed, a
  `TRVersion.Game` value. A project-level override file (`<project root>\.tide\settings.json`, T46) may add or
  remove bindings for experimentation; the old global "Enable Lua documents" toggle is not migrated (T30).
- No module assumes which other languages are present. TRX + Lua and ClassicScript + Lua use the same code
  paths; only the profile data differs.
- The Lua module is engine-agnostic (T32). Lua configuration lives in the project, not in profile data: API
  stubs inside the script folder (TEN: `.API`) and a `.luarc.json` in the script root that the language
  server reads itself (library folders, runtime version, globals, diagnostic suppressions such as TEN's
  `duplicate-set-field`). The studio passes no library folders or diagnostic settings and never generates
  stubs; engine install and update write them. No TEN (or TRX) constant appears in the Lua module; an
  architecture test checks it.
- A binding's identity is its language plus root folder: `BindingKey` (a record struct of the `ScriptLanguageId` and the
  normalized relative root, compared ignoring case; `LanguageBinding.Key`). Record equality of `LanguageBinding` is not
  identity (its glob lists compare by reference), so feature sets, servers and settings key on `BindingKey`. The root
  is relative to the script folder and stays below it (no rooted path, no `..`; `BindingRoot` is the one helper that
  `ScriptWorkspace` and `ScriptEngineProfileMatcher` use, and the phase 2 profile reader reports a violation as an
  issue instead of throwing). Two bindings of the same language get separate
  feature sets; for Lua, the default is one language server per binding (one server with several workspace
  folders is allowed if a spike shows it is equivalent).
- File to language (T37): the first binding in profile order whose `Include` matches and whose `Exclude`
  does not owns the file (`PathGlobFilter`, paths relative to the binding root). There is no specificity
  ranking: every shape in the table above has disjoint globs, and a profile that needs precedence orders its
  bindings. Unmatched files open as plain text. No `.lua` or `.txt` special cases in host code.
- The Lua language server starts lazily on the first Lua document or the first workspace-wide Lua request
  (find references, go to symbol), with the binding's root as workspace folder; the server picks up
  `.luarc.json` from there. Files under a `.luarc.json` library folder (TEN's `.API`) open read-only and are
  hidden from the File Explorer unless Show All Files is on (T29); go to definition into them still works.
- Build: the Build command runs every builder of the profile in order and merges results into one
  Problems/Output run; build on save runs the builders whose `Triggers` match the saved file, in profile
  order (so a builder that needs another's output simply comes after it).
- Required files: rename and delete of a `RequiredFiles` entry ask for confirmation and say that the engine
  needs the file (T33; WinForms silently refused, and only for ClassicScript's `script.txt` and
  `english.txt`); file operations are undoable anyway.
- Level integration (T33): `IEngineScriptIntegration` (one per profile, by `IntegrationId`) answers
  TombIDE's level requests directly, instead of the IDE event plus `IDE.Instance.ScriptDefined` round trip:

  ```csharp
  public interface IEngineScriptIntegration
  {
      Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken ct); // script entry, string
      Task<WorkspaceEdit> RegisterLevelAsync(LevelRegistration level, CancellationToken ct);
      Task<WorkspaceEdit> RenameLevelAsync(string oldName, string newName, CancellationToken ct);
  }
  // Engine-specific requests are separate, optional interfaces of the integration, for example
  // ITrngScriptIntegration { AddPluginEntryAsync, AddNgStringAsync }; ProjectMaster asks for them by type.
  ```

  It reads and edits documents through the workspace's document snapshots (open or closed files alike) and
  returns `WorkspaceEdit`s; the host applies them in one undo step. It uses the languages' helpers (for
  example the ClassicScript `[Level]` writer and string table writer, or the TEN `Gameflow.lua` and
  `Strings.lua` writers), so an engine with ClassicScript + Lua edits both in one request without any route
  table. ProjectMaster reaches it through the host contract (T27).
- Level script generation is part of the integration: `LevelRegistration` carries what ProjectMaster's
  "Generate script section" option needs (level name, data file name, ambient sound id, horizon) plus
  engine-specific extras, and `RegisterLevelAsync` produces every change for that engine, including new files
  (TEN's `Scripts/Levels/<name>.lua`, TRX's level files), so `WorkspaceEdit` must carry create and rename
  file operations as well as text edits. This absorbs `TombIDE.Shared/SharedClasses/ScriptGenerator` and its
  `TRVersion.Game` switch; `RenameLevelAsync` likewise renames level-specific files where the engine has them.
- The integrations are UI-free and live in `TombLib.Scripting.Engines` (T34), next to the profile data,
  because an engine with ClassicScript + Lua needs the writers of both language libraries and no language
  library may reference another. The document snapshot source is injected (the studio supplies open
  documents, closed files are read from disk), so they are tested without WPF and do not depend on which
  documents are open. The builder registry (by `BuilderId`) and the integration registry (by
  `IntegrationId`) live there too.
- Settings: language settings are per language, with optional per-profile overrides (for example different
  Lua options for TEN and TRX).
- Cross-language links are an extension point, not a parity requirement: a binding may expose an
  `ICrossLanguageLinkProvider` (for example a TRX `gameflow.json5` value or a ClassicScript line that names a
  `.lua` file), which feeds Ctrl+click / go to definition and warns when a linked file is renamed or deleted.
- Everything per language stays per binding: settings pages (shown for the languages active in the
  workspace), document-mode menu items (by active document's language), status bar segments (by active
  document plus a server state segment per running server).
- Cross-language features work over all bindings: find in files, go to file, go to symbol in workspace,
  Problems, navigation history, explorer.
- `ScriptWorkspace` is a plain record: project root, script folder, engine folder, the engine profile and a
  resource locator. It carries no game version and replaces `IDE.Instance` and the `ScriptingWorkspaceProfile`
  flags.
- `ScriptBuildRequest` is `(BuilderBinding Builder, ScriptBuildTrigger Trigger, string? SavedFilePath)`: it does not repeat
  the workspace (a builder is created for one workspace), and `SavedFilePath` is the file the user saved when the
  trigger is `Save` (build on save, D8).
- `IScriptBuilder.BuildAsync(ScriptBuildRequest, IProgress<ScriptBuildOutputLine>, CancellationToken)` returns
  `ScriptBuildResult { Succeeded, Problems, Duration }`. Problems carry file, range, severity, message.
  Builders are registered by id in `TombLib.Scripting.Engines` and created for a `ScriptWorkspace`.
- The Script Catalog reads its categories, columns and rows from the profile's `CatalogSource`s (one generic,
  data-driven catalog component, T18); no language implements a catalog interface. A source names a reader and
  carries the reader's own options, so it needs no data folder: the TRNG source reads the public reference catalog of
  `TRNGScriptCompiler.LanguageService` (T48) and has no options, while a reader of JSON tables names its folder in
  `Options` (below the Resources area).
- `IScriptResourceLocator` replaces `AppContext.BaseDirectory` statics; the default implementation keeps the
  current folder layout so content files do not move.

### 2.3 Editor host (Layer B)

`TombLib.Scripting.Wpf` (a new project created in phase 3, with no reference to the legacy
`TombLib.Scripting.UI`; T1):

- `ScriptEditorView` = AvalonEdit `TextEditor` + CodeKit `EditorDocumentView` (store sync, undo bridge) +
  controller factories for every provider the feature set exposes + `FindBar` + line editing, comments,
  auto-closing and indentation from `language-configuration.json` + `NavigationHistory`. No subclassing per
  language. The view implements `IScriptEditorCommands` (core, neutral types only), which the command handlers and view models of
  the studio hold instead of the control (2.1), and it binds itself to its document and to the coordinator in one call
  (`OpenAsync`; a rename in the store moves it by itself; `Dispose` leaves the coordinator first). The editor settings of the old
  studio that the host owns are in `ScriptEditorSettings` and apply live.
- Highlighting (D2): a TextMate grammar for every language (ClassicScript: NG_Scripter.NET's generic grammar;
  GameFlow and TRX: their own; Lua: its existing one); `RegexHighlightingRuleSet` is not used. The editor stays
  hidden, or shows the previous frame, until the first viewport is tokenized. Semantic tokens paint over it
  (ClassicScript: exact command, mnemonic and plugin colouring from the language service, T48).
- Themes (T31): one set of VS Code colour theme files for every language, read by `CodeKit.Themes`
  (`ColorThemeReader`) and applied with `EditorThemeColorApplier`. Already staged in
  `TombLib/TombLib.Scripting.Wpf/Themes/` (README there): the old TombIDE schemes converted (VS15, Monokai,
  Obsidian, NG Center, SharpLua Classic, Tomorrow, Tomorrow Night) plus licence-checked VS Code and community
  themes, listed in `themes.json`. Every highlighter tags text with standard TextMate scopes plus a language
  suffix (README scope table), so any VS Code theme colours our languages. Replaces the three
  `ColorScheme`/`SyntaxHighlighting` triplets and the separate Lua theme system.
- The diagnostics and references presentation views move to the studio (they are panes, not editor parts).

### 2.4 Shared workbench infrastructure (Layer C)

Two new projects (T38), so the command model can serve a second UI host and Tomb Editor without WPF
coupling:

- `TombLib.Workbench` (net8.0): `CommandHost` (the catalog, the runner with UI dispatcher, the undo group
  factory and the operation tracker of the Toolkit, plus `ICommandContributor` and `ICommandStateNotifier`),
  `WorkbenchKeyBindings` (one `KeyBindingCatalog` and `KeyBindingService` with `JsonKeyBindingOverrideStore`,
  the two dispatcher tiers; `WorkbenchKeyBindingsFactory` for the async start), `WorkbenchSurface` (the
  `CommandSurface` model with `GetShortcutText` from the key bindings), `PaletteHost` and `PaletteModes` (the
  `QuickPickController` over the command mode and the pluggable modes), `FocusDispatchedCommand`,
  `AgentBridgeHost` (`CommandMcpServer` start/stop, `AgentAllowRule`, approval through `IAgentApprovalPrompt`,
  agent config snippets) and the settings services of phase 5.
- `TombLib.Workbench.Wpf` (net8.0-windows): `WorkbenchKeyRouter` (the window-level `PreviewKeyDown` chain
  over the editor tier and the global tier, and the one mechanism for floating dock windows),
  `WorkbenchSurfaceEmitter` (menus, toolbars and context menus styled by DarkUI.WPF) with
  `WorkbenchIconFactory` over `TombLib.Icons`, `WorkbenchPalettePresenter` (over `QuickPickPresenter`),
  `AgentApprovalPrompt`, `WorkbenchMessageBoxService` over `Toolkit.MessageBox.Wpf` (async, DarkUI themed), the
  shared options shell (T16, D6) and the theme bridge below.
- Theme bridge: resource dictionaries that map the Light/Dark keys of QuickPick, TreeList, FindBar,
  completion popup, MessageBox, the AvalonDock presenter and the change review panel (phase 9) onto DarkUI
  `Brush_*` resources, so every Nickelony control follows the DarkUI theme (Dark, Black, Light, Classic).
- `IServiceCollection` extensions (`AddWorkbenchCommands`, `AddWorkbenchKeyBindings`, `AddWorkbenchPalette`,
  `AddAgentBridge` in the neutral project; `AddWorkbenchWpf` for the WPF half, which also registers the WPF
  `IUiDispatcher` with `TryAdd`, so there is one registration whichever root comes first).

Tomb Editor can adopt this later without touching scripting code (phase 11).

### 2.5 Application (Layer D): TombIDE.ScriptingStudio folder layout

Vertical slices. Each slice owns its views, view models, services and command definitions.

```text
TombIDE.ScriptingStudio/
  Hosting/          ScriptingStudioHost (Mount/Stop), ElementHost, focus and owner bridge to the WinForms form
  Composition/      AddScriptingStudio(...) and one Add<Slice>() per slice
  Workbench/        WorkbenchView(+VM), menu and toolbar rows, docking presenter wiring, layout persistence,
                    status bar
  Commands/         command ids, default key bindings, menu and toolbar placement
  Documents/        DocumentSession (store, coordinator, layout, closer, autosave, drafts, reload, save prompts),
                    editor factory registry (text editor plus custom editors, "Open With")
  Languages/
    ClassicScript/  module: registrations, commands (add level, include), string-table editor, settings page
    GameFlow/
    Trx/
    Lua/            module: LSP provider lifetime, document sync, restart command, server status segment
  Features/
    Explorer/
    Outline/
    Search/         in-file find wiring, find in files, replace in files with preview
    Problems/
    Output/
    References/     find all references results, rename preview
    ScriptCatalog/
    Palette/        quick open modes: files, > commands, @symbol, :line, #workspace symbol, edt open
                    editors, % Script Catalog
    Settings/
    AgentBridge/
  Automation/       host-contract level requests -> IEngineScriptIntegration (T33)
  Resources/
```

Rules:

- One `IStudioLanguageModule` per language (`Register(StudioModuleContext)`): custom editors, commands,
  optional panes, settings page, build, automation, status segments. No `is LuaEditor` anywhere.
- Modules are activated per `LanguageBinding` of the project's engine profile (T17). Any number of modules can
  be active at once; nothing in the host assumes a single "workspace kind". Command availability comes from
  the active document's language or from the workspace having a binding, never from a global kind enum.
- One navigation service (`INavigationService.GoToAsync(NavigationTarget)`) used by outline, search results,
  problems, references, output links and the Script Catalog.
- Panes are `DockedPanel`s created from a view and its view model. No wrapper classes that re-raise events.
- Async all the way. No `.GetAwaiter().GetResult()`, no synchronous IO on the UI thread.
- WinForms boundaries (T40) are where sync-over-async creeps back in. TombIDE's `FormClosing` (and
  `IDE.CanClose()`) cancels the close, awaits the studio's async save prompt, then closes again if the user
  agreed. ProjectMaster callers of level requests (`FormRenameLevel`, `SectionLevelList`, `PluginManager`)
  become `async` event handlers that await the host-contract request API; none blocks on it.
- Use `IUiDispatcher` (Nickelony) as the single dispatcher abstraction inside the studio.
- File encodings (T47a): script and language files are often Windows-1252 text with no byte-order mark. The
  document store is configured with `NoBomEncodings = [Utf8, Windows1252]` (strict UTF-8 first, then 1252),
  every file keeps the format it was detected in when it is saved, and the status bar shows an encoding item
  with "Reopen with encoding" and "Save with encoding" (pattern: `SampleEncodings.cs` in
  `../LanguageServer/shared/Samples/Documents/`). Phase 5 builds it; phase 0 decides the format of new files.
- Project state (T46): one project state service owns `<project root>\.tide` (creation, Hidden attribute,
  `.gitignore`, `settings.json`, `state\`) and the check that restored paths lie under the project root. Slices
  never build `.tide` paths themselves, and every scan (explorer, search, quick open, file watcher, builders'
  script folder copy) uses the one shared exclusion.
- No `IDE.Instance`. The host passes an `IScriptingStudioProjectSource` into the scope (T40). It is defined
  in the hosting contract project (phase 5), not in `TombIDE.Shared`; TombIDE implements it over `IDE` and
  `IGameProject`. Only `ScriptWorkspaceFactory` reads it. The old `IScriptingProjectContext`
  (`TombIDE.Shared/Messaging/Scripting`) is not used by the new studio.

### 2.6 Responsive panes and the reference group

Responsive panes (revision 6): no pane switches between layouts. The Script Catalog keeps one layout and
only hides low-priority `DataGrid` columns when they do not fit (T18). That is a small generic `DataGrid`
behaviour in DarkUI.WPF (phase 7), reusable in Tomb Editor:

- Measure on `SizeChanged` of the grid (unsubscribe on `Unloaded`, resubscribe on `Loaded`, because AvalonDock
  re-parents content on float and dock); ignore zero sizes; debounce about 100 ms; hysteresis of about 40 DIP
  so columns do not flicker near a threshold; write `Visibility` only on change.
- Switch on size, not on dock side: a side pane can be dragged wide, a bottom pane narrow, and auto-hide
  flyouts and floating windows need no special case.
- An earlier `AdaptiveLayout` (Wide / Tall attached behaviour) is dropped with revision 6; do not build it
  unless a future pane really needs two arrangements.

Reference group (T18), on the neutral CodeKit `EditorLayout` model:

- First lookup: `var tab = layout.OpenBeside(referenceUri, codeGroup, EditorSplitKind.Right, tag: view,
  activate: false, isPreview: true);` (since preview.63; it makes the group and shows the preview tab in it, so
  no group loses its own preview tab and the active group stays the code group; `EditorLayout.Split` returns a
  non-preview `EditorTab`, so a split-created tab would never be reused). Store `tab.Group.Id` as the
  reference group. Before preview.63 the recipe was `Open(..., group: codeGroup, isPreview: true)` plus
  `MoveToNewGroup`, which replaced the preview tab of the code group unless it was kept first (T44, C8).
- Later lookups: `layout.Open(referenceUri, tag: view, group: referenceGroup, activate: false,
  isPreview: true)` then `layout.Select(tab)`; the open preview tab is replaced. Double-click on the
  reference tab calls `KeepOpen`.
- Percent-encode the catalog and key in `reference:` URIs (`DocumentUri` keeps non-file schemes as opaque
  text; spaces, backslashes and control characters are rejected).
- Keep a `CodeGroup` (the active group unless it is the reference group, else the last non-reference active
  group, tracked on `Changed`); every "open file" path targets it. Normalise drag-and-drop so code tabs never
  land in the reference group and the other way round.
- Remember the reference group id and its side (derived from `referenceGroup.Parent` orientation and index) in
  workspace state. A group that loses its last tab leaves the layout on its own.
- Reference tabs have no store entry; `EditorTabCloser` closes them without prompts. With the AvalonDock
  adapter (D1), `EditorAvalonDockPresenterHooks.ContentOf` returns the description view and `TitleOf` the key.
- Reference: `../LanguageServer/shared/Samples/Workbench/SampleTabs.cs` (`OpenPreviewCoreAsync`,
  `FindSideGroup`), `shared/Samples/Documents/MarkdownPreviewView.cs`.

Named layouts (T15): `DockingLayoutStore` (neutral, no AvalonDock dependency; `Panels` is opaque text, so
AvalonDock's own layout XML is stored as is). Seed "Default" and "Classic" at startup with `Save(name, editors,
panels)` (since preview.63 the text is what a presenter writes for `DockedPanel` placements with `AnchorId` and `Relation`; nothing is written by hand), then `TrySwitch(activeName)`; guard built-ins against delete and overwrite in the host; apply a
switch with `EditorLayout.Arrange(EditorLayoutState)` (library API since preview.54, replaces the sample
arranger `SampleLayoutArranger`; moves open tabs into the saved groups without recreating them) followed by
`RestorePanels` (the presenter's panel restore, D1).
Reference: `samples/Nickelony.Samples.Wpf/SampleDockState.cs`. The Tomb Editor `NamedLayout` menu in
`TombEditor/MainWindow.xaml.cs` is the UI model for View > Layout.

Storage (T46): built-in and user named layouts are global (TombIDE configs folder, next to the settings
JSON); the active layout name and the per-project arrangement (open tabs with caret and first visible line,
pinned tabs, sizes, reference group id and side) are per project, in `<project root>\.tide\state\`
(`layout.json`, `tabs.json`) through `Toolkit.WorkspaceState`. `CreateInWorkspace` takes a single folder name,
so the nested `.tide\state` path goes through the `WorkspaceStateStore` constructor with a
`WorkspaceStateStoreOptions` record (hidden `.tide`, ignore file). The files are versioned
records, as in `SampleTabsState.cs`. Restored paths are checked to lie under the project root (or the script
folder when it is outside the root) before they open. Phase 5 builds it.

### 2.7 Project model boundary (T25)

The TombIDE game and level project model (`TombIDE.Shared/NewStructure`: one class per engine such as
`TR4GameProject` and `TENGameProject`, the XML `.trproj` 1.0 / `.trlvl` 1.0 files (the 2.0 `TrprojFile` never shipped), and the 317 MB of preset
ZIPs under `TIDE/Templates` that bundle engine runtimes with project skeletons) will be redesigned later as a
separate TombIDE sweep (`TOMBIDE-PROJECT-REDESIGN-SEED.md`). The studio must not make that swap harder:

- Exactly one adapter reads the current model: `ScriptWorkspaceFactory` in `Composition/` (Layer D). It turns
  the current project (the host's `IScriptingStudioProjectSource`, which TombIDE implements over
  `IGameProject`, T40) into a `ScriptWorkspace` and picks the engine profile id through
  `ScriptEngineProfileCatalog`. Nothing else in the studio, and nothing in Layers
  A-C, references `IGameProject`, `ILevelProject`, `TRVersion`, `.trproj` or `.trlvl`. An architecture test
  enforces it (allow-list: the factory, the catalog, the hosting boundary).
- What the studio needs from any project model (the contract for the later redesign). Keep this list current
  when a phase adds a need:

  | Need | Today's source | Used by |
  | --- | --- | --- |
  | Project root and display name | `IGameProject` | workspace state (`.tide`, T46), window title |
  | Script root folder(s) | `IGameProject.MainScriptFilePath` / path helpers | bindings, explorer, find in files |
  | Engine folder and engine executable | `GetEngineRootDirectoryPath`, `GetEngineExecutableFilePath` | builders (NG_Scripter.NET options, TR4, GameFlow), version gates |
  | Engine profile id | `GameVersion` mapped by the catalog | language bindings |
  | Optional per-project binding override | none (old global "Enable Lua documents") | T17 override file (`.tide\settings.json`, T46) |
  | Main script file (opened when no tab is restored) | `IGameProject.MainScriptFilePath` | session restore (T46) |
  | Game language names and default language file | `GameLanguageNames`, `GetDefaultGameLanguageFilePath` | ClassicScript strings, TEN `Strings.lua` |
  | Plugins folder | `PluginsDirectoryPath` | NG_Scripter.NET options (`ScriptWorkspace.PluginsFolder`, which the build, the diagnostics and the editor environment all read), plugin entries |
  | Level list (name, data file, script entry) | `KnownLevelProjectFilePaths` / `.trlvl` | engine script integration (register, rename, level status) |
  | Project change notifications (renamed level, new level, plugins changed) | `IDE` events, messenger | automation, explorer refresh, plugin mnemonics |

  Phase 5 (2026-11-23): the table is `IScriptingStudioProjectSource` in `TombIDE.ScriptingStudio.Hosting`, one member per row. The level list row  gives name and folder (`ScriptingLevelInfo`; the data file name is chosen at registration and travels in `LevelRegistration`), and the  notification row has no event on the source: a new, renamed or removed level and a changed plugin arrive as requests of the host  contract (phase 5, script requests).

- The project root also holds the studio's `.tide` folder (T46). A custom script folder (TR2, TR3, TR4 and
  TRNG) can lie outside the root, or be the root itself, so workspace state keys for files outside the root are
  full paths, restored paths are validated against the root and the script folder, and the shared `.tide`
  exclusion applies even when the script folder is the root. The later project model must keep the root as the
  parent of `.tide` and must not scan or ship it.
- Engine profiles are JSON data in `TombLib.Scripting.Engines` (T34), shaped so they can later be read from an
  engine package manifest instead, without changing `LanguageBinding` or any module.
- The new-project wizard, presets and engine installers (`TombIDE/Forms/FormProjectSetup.cs`,
  `TombIDE.ProjectMaster/Services/EngineUpdate`) are out of scope for this plan, except D9 (the upcoming
  engine needs a project type and a `TRVersion` value), which is added to the current model as a small,
  isolated change that the later sweep redesigns.

## 3. Decisions

### Taken (by this plan; the owner may overturn)

- T1. Build the new studio as a new project (`TombIDE.ScriptingStudio.Next`, renamed to
  `TombIDE.ScriptingStudio` once the old one is gone). The new editor host `TombLib.Scripting.Wpf` is a new
  project created in phase 3, with no reference to `TombLib.Scripting.UI`. What happens to the current WPF
  studio, its tests and `TombLib.Scripting.UI` while this is built is decided by T23 (long-lived branch;
  kept compiling with mechanical fixes during phases 1-4; deleted at the end of phase 5).
- T2. Keep Microsoft DI. Write registration extensions for the Nickelony types.
- T3. Keep `TombLib.WPF` localization (`ILocalizationService`, `LocalizeExtension`) as required by
  `AGENTS.md`. Do not adopt `Toolkit.Localization` in this work.
- T4. Command ids are strings in the form `area.action` (`file.save`, `edit.toggleComment`,
  `build.run`, `view.problems`, `classicScript.addLevel`). Old `UICommandIds` strings are not kept: saved shortcut
  overrides are not migrated (T30).
- T5. Settings move to `JsonDocumentStore<T>` files. Old XML files are not read (T30) and are left untouched.
- T6. Per-project UI state (open tabs, dock arrangement, active named layout, explorer expansion, reference
  group, Problems filters) goes through `Toolkit.WorkspaceState`. Amended by T46: it lives in the project's
  `.tide` folder at the project root; this entry first put it in user data, "not into the project folder".
  Named layouts themselves (built-in and user) are global, stored next to the settings JSON (2.6).
- T7. The agent bridge is off by default and exposes an explicit allow-list of commands.
- T8. (Owner) The toolbar stays as its own row under the menu, on by default. The palette is an addition, not
  a replacement.
- T9. (Owner) Docking keeps the look already established in Tomb Editor's WPF build: `DarkUIDockTheme`
  (class `DarkUI/DarkUI.WPF/AvalonDock/DarkUIDockTheme.cs`, resources `DarkUI/DarkUI.WPF/Styles/AvalonDock/Theme.xaml`;
  both depend on the VS2013 theme resources) - active tool caption `Color_WindowBorder`, inactive
  `Color_Background_Alternative`, tool tabs at the bottom with the selected tab in `Color_Highlight` text,
  selected document tab in `Color_Selection`. Whatever presenter is used (D1), it must render with this theme.
  No VS Code-style activity rail or extra sidebar: TombIDE already has a sidebar. Explorer, outline, find in
  files and every other pane are ordinary AvalonDock tool windows.
- T10. (Owner) The status bar keeps the argument hint box (WinForms `Controls/SyntaxPreview.cs` on
  `origin/develop`). Behaviour users rely on, from WinForms:
  - The box sits in the centre of the status bar; the text inside is left-aligned, never centred, and does not
    wrap. Consolas bold, coloured with the editor theme.
  - The current argument is underlined (the whole box is bold).
  - When the signature is wider than the box, the text scrolls horizontally so the current argument and the
    next one stay visible; it scrolls back to the start when the caret is on the first argument.
  - Nothing is highlighted when the caret is not inside an argument (on the command name, before `=`, past the
    last argument).
  New implementation, not a port (T19): the argument index comes from the language's signature-help provider
  (string and comment aware, `>` continuation lines handled exactly), widths come from real text measurement
  (`FormattedText` or the `TextBlock` layout), not a hard-coded 7 px per character, and the box is fed by any
  language that implements signature help (ClassicScript today, Lua through LSP, GameFlow later).
- T11. (Owner) Stay close to the DarkUI.WPF design that Tomb Editor's WPF build uses: DarkUI controls and
  styles, `Brush_*` tokens, DarkUI `StatusBar`, `ToolBar`, `Menu`. Nickelony controls are themed to DarkUI, not
  the other way around.
- T12. (Owner) No engine or build-target picker. The engine is fixed by the project's game version, and its
  engine profile (T17) decides which builders run.
- T13. (Owner) ClassicScript on TRNG: NG_Scripter.NET is the default compiler and always the diagnostics
  source; NG_Center stays for the first release behind a temporary build-only switch.
  - Consumption: a `ProjectReference` to `../NG_Scripter.NET/TRNGScriptCompiler/TRNGScriptCompiler.csproj`
    (not a NuGet package; D7 = option b), pinned by commit.
  - Diagnostics as you type (the in-process "fake LSP" over `CompilationHost`) always use NG_Scripter.NET,
    whichever compiler builds.
  - Build: NG_Scripter.NET by default. Its build flow is designed from scratch; it does not mirror NG_Center's
    copy-to-VGE and `LastCompilerLog.txt` flow. Results go to the problem and output models; Compiler Output
    is shown on errors without stealing focus.
  - The old NG_Center (NGC.exe) compiler is kept exactly as it works today, including the "Use New #INCLUDE
    Method" flag (`UseNewInclude`) and its log handling. "Use New #INCLUDE Method" applies to NG_Center only
    and is hidden or disabled while NG_Scripter.NET is the build compiler.
  - A temporary option on the ClassicScript options page switches the build (and only the build) to
    NG_Center. While it is selected, build on save is unavailable (disabled, with a short explanation). The
    option is removed after the NG_Scripter.NET parity sign-off (phase 10), when the owner also decides
    whether NG_Center stays at all.
  - Build on save is offered for NG_Scripter.NET builds (setting, default on for TRNG once parity is
    confirmed).
- T14. (Owner) Back / forward code navigation like VS Code, built on CodeKit `NavigationHistory`, with
  toolbar buttons, menu items, Alt+Left / Alt+Right and mouse back/forward buttons. The two buttons are the
  first items of the toolbar, browser-style, with round arrow icons (filled circle, white chevron; the
  disabled one greyed).
- T15. (Owner) Layouts (supersedes the earlier left-column layout):
  - "Default": no left column, so the editor gets the width. Right column split in half: top = File Explorer
    and Outline as tabs; bottom = Script Catalog (narrow: low-priority columns hidden). Bottom group = Problems, Compiler
    Output, Find in Files (search inputs and results in one pane), References. A reference group opens beside
    the code on demand (T18).
  - "Classic": the WinForms arrangement users know (`TombIDE.Shared/DefaultLayouts.cs` on `origin/develop`):
    Outline left, File Explorer right, bottom group = Script Catalog (wide: every column), Compiler Output,
    Find in Files, Problems, References.
  - Both ship as built-in named layouts (`DockingLayoutStore`), switchable from View > Layout; built-ins are
    re-seeded at startup and cannot be deleted or overwritten; Reset Layout restores the selected one.
- T16. (Owner) One shared, streamlined options shell for TombIDE and Tomb Editor, based on Tomb Editor's
  current Options window (`TombEditor/Features/Dialogs/Options/OptionsWindow.xaml`), not copied 1:1:
  - Keep: DarkUI `CustomWindowStyle` without min/max, `SidebarTabControlStyle` page list (grey selection),
    GroupBox groups, DarkUI CheckBox / NumericUpDown / ComboBox / ColorPickerButton (no toggle switches),
    "Reset page to defaults", Apply / OK / Cancel.
  - Streamline: visible search box (the view model already filters), optional section headers in the page
    list, short inline hints only where needed, resizable window that remembers its size, custom pages next
    to generated ones (Keyboard shortcuts, language preview, Agent bridge), live preview inside the dialog.
  - Model (amended by T43): pages are generated from declared settings, not from Tomb Editor's reflection-based
    `OptionTab` / `OptionGroup` / `OptionItem` / `OptionKind` model; Tomb Editor's look is the styling.
  - Home: `TombLib.Workbench.Wpf` (T38, D6; confirmed 2026-11-22): the shell, its generated pages and the
    shortcuts page.
  - Mockup: "Options v2" artboard; "Options v1" is kept on the canvas for comparison only.
- T17. (Owner) ClassicScript and Lua must be usable in the same workspace; an upcoming engine supports both,
  and TRX will use Lua next to its JSON5 gameflow. The design must stay flexible for any combination:
  workspaces are compositions of `LanguageBinding`s from a `ScriptEngineProfile` (section 2.2, "Multi-language
  workspaces", with its shape table and flexibility rules). Adding an engine is data plus API stubs, not
  studio code.
- T18. (Owner) Script Catalog (was Reference Browser, T28) and descriptions.
  - Status: this is the component most likely to diverge from the sketch; treat everything below as a
    hypothesis to validate, not a commitment. Hard-to-predict traps are expected (very large catalogs such as
    the ~1,000 mnemonic constants, real column widths and text lengths, DataGrid virtualization and wrapping
    performance, keyboard and copy behaviour, how column hiding feels when docked, floated or
    auto-hidden). When one appears, do not bend usability or code quality to keep the design: change the
    design, keep the intent (fast category switching, readable and copyable values, descriptions that never
    cover the code), and log the change (T22). Phase 7 starts with a prototype on real data to surface the
    traps before the full build.
  - One simple component in every dock shape (revision 6, 2026-11-21; replaces the category list and details
    panel of revision 5): a top row with the category ComboBox and the search box, one DataGrid below, a
    footer. No shape switching: the only thing that reacts to width is which grid
    columns are shown.
  - Categories: a DarkUI `ComboBox` (the owner's choice; one extra click is accepted for a simpler pane). The
    ten categories and their order follow WinForms: Mnemonic Constants, Enemy Damage Values, Keyboard
    Scancodes, OCB List, Old Commands List, New Commands List, Sound (SFX) Indices, Moveable Slot Indices,
    Static Object Indices, Variable Placeholders, each with its item count in the drop-down; names are never
    abbreviated. Plugin mnemonics are merged into Mnemonic Constants. Other languages can add catalogs; the
    drop-down groups them by language. Fast switching without the mouse: Ctrl+PageUp / Ctrl+PageDown while the
    pane has focus, the mouse wheel over the closed ComboBox, and type-ahead on the focused ComboBox.
  - Grid: a virtualized, read-only DarkUI `DataGrid` with the WinForms headers ("Macro", "Decimal Value",
    "Hexadecimal Value", ...), sortable by header click, alternating rows, `SelectionUnit="Cell"` with full-row
    highlight, so the current cell (focus rectangle) is what Ctrl+C copies.
  - Only short values live in the grid (owner, 2026-11-21): identities, numbers, short text such as the sound
    file list or a placeholder description. Long text never goes in a grid column: Enemy Damage Values
    argument ranges and every prose description are shown in the reference split beside the code (see
    below). Command syntax is not shown at all; the description and the editor's argument hint cover it.
  - Narrow panes: each column has a priority. When the columns do not fit (measured, with hysteresis so
    columns do not flicker while resizing), the lowest-priority columns are hidden first (for example
    Hexadecimal Value, then Sounds); the identity column is never hidden. The selected row lists the hidden
    short values directly beneath itself (`RowDetailsVisibilityMode="VisibleWhenSelected"`), as label and
    value, each value a cell that can become the current cell. A wide pane shows every column and therefore
    no row details.
  - Long identities wrap inside their cell instead of clipping; unbroken macros get a zero-width break
    opportunity after each underscore in the display text only (copy uses the raw value).
  - Copy, without per-value icons (they looked detached from their values): click a cell, then Ctrl+C copies
    that value; the footer names the column that Ctrl+C will copy. Ctrl+Shift+C copies the row tab-separated.
    Row context menu: one `Copy <column header>` item per column (including the long fields shown only in the
    split), "Copy row", "Open description". Copies always use raw values. No Insert at caret (there is no
    snippet feature).
  - Search: one box filtering the current category ("Search <category>"), case-insensitive, split on spaces
    and underscores, over all columns including the long fields. An empty result says so and lists the other
    categories that have matches as links; searching never switches the category by itself. Up/Down in the box
    move the selection, Esc clears, Enter opens the description.
  - Two small icon buttons after the search box: "Description" (toggle; opens the split beside the code and
    makes it follow the selection while open; disabled for categories with neither descriptions nor long
    fields) and "Open as table" (the whole category as a read-only, full-width, sortable grid tab in the
    reference split, `reference:<language>/<catalog>`, for reading big tables comfortably; same copy
    behaviour). Footer: item count (or matches) on the left, the Ctrl+C and Enter hints on the right.
  - Data-driven column metadata: each catalog declares its columns (header, kind: identity / number / short
    text / long text, priority), which column Ctrl+C copies by default when a row is selected from the
    keyboard, and whether it has descriptions; the view is generic. Measured on the real data (rows; longest
    value): Mnemonic Constants 1030 (34 chars, descriptions up to 13.8 KB), Enemy Damage Values 61 (argument
    ranges up to 56 chars: long), Keyboard Scancodes 85, OCB List 70 (descriptions up to 10 KB), Old Commands
    41 and New Commands 58 (descriptions up to 15 KB), Sound (SFX) Indices 370 (sound lists up to 27 chars),
    Moveable Slot Indices 521, Static Object Indices 160, Variable Placeholders 164 (descriptions up to 19
    chars: short).
  - Never truncate a value without a way to see it in full (wrap, row details, the split or the table tab).
  - Descriptions open beside the code, never over it: a dedicated reference editor group created on first
    use with the `MoveToNewGroup` recipe in 2.6, reused (preview tab) for later lookups, its position
    remembered, closed automatically with its last tab. "Open file" always targets the code group, never the
    reference group. Triggers: selecting an item while the Description toggle is on (the split follows the
    selection), Enter or double-click, the "Open description" context item, F12 / hover-card link in the editor (WinForms behaviour, including the hex/decimal value -> flag name
    mapping through the current argument's flag prefix).
  - The split shows the long fields first, as labelled lines (for example "Argument 1 Range: -128 to +127
    (Default: 80)"), then the prose description when the catalog has one, so catalogs without prose (Enemy
    Damage Values) still have somewhere to show their long text.
  - Format: descriptions are plain text today (`Descriptions/*.md` are concatenated `## <key>` plain-text
    entries converted from the old `.rdda` ZIP archives, not Markdown). Render them as wrapped plain text that
    keeps line breaks and indentation, through an `IReferenceDescriptionRenderer`; a Markdown renderer
    (CodeKit Markdown WPF) can replace it later per catalog.
  - A missing description shows the WinForms message text inline in the description area ("No description
    found for the X flag.", and the hex / decimal variants), never a modal box and never an empty tab.
  - Reference tabs use a `reference:<language>/<catalog>/<key>` document URI and never enter the document store.
- T19. (Owner) The old WinForms studio on `origin/develop` is the only functional baseline: the
  user-experience reference, not code to port. Keep what users are used to (placement, interaction, wording,
  defaults) so nobody feels lost, but implement it cleanly on the new architecture and fix its bugs.
  `SCRIPTING-STUDIO-PARITY-INVENTORY.md` lists every old behaviour; deliberate changes are recorded in this
  decision log. The current WPF studio on the working branch is broken and is not a reference for behaviour
  or code; do not port it or use its tests as a spec.
- T20. (Owner) Problems filtering like the Visual Studio Error List: Errors / Warnings / Messages toggle buttons
  with counts, a scope selector (Current document, Open documents, Entire project), a source selector (All,
  NG_Scripter.NET, Lua language server, Build, ...), text search, sort by column, group by file; choices
  persisted per project (`.tide\state\problems.json`, T46); the Entire project scope gets real sources for
  unopened files (T47c); clicking the status bar error or warning count opens Problems filtered to it.
- T21. (Owner) Outline (was Content Explorer, T28) is secondary: a tab beside File Explorer in "Default", left column in
  "Classic". Content baseline is WinForms (ClassicScript: root groups Sections, Levels, Includes, Defines,
  auto-expanded, empty groups hidden, filter by name); navigation on click or Enter, not on arrow-key
  selection; selection follows the caret.
- T22. (Owner) The mockup and the UI details in this plan are a rough sketch of direction, not a hard target.
  Keep the intent (familiar layout, DarkUI look, the behaviours in T8-T21), but never write worse code or
  give the user a worse workflow to match a drawing. When the real sources, DarkUI or AvalonDock controls or
  the Nickelony libraries make a sketched detail awkward, costly or fragile, choose the cleaner solution
  that keeps the intent, and add a decision log row with a one-line reason. Ask the owner first only when
  the change alters something an owner decision explicitly asked for.
- D5 (settled, moved here from the open list). Settings presentation: a dialog in the shared options shell,
  like Tomb Editor (T16).
- D7 (settled by the owner, moved here). NG_Scripter.NET is consumed as a project reference by relative path
  (option b), not as a package; NG_Center stays as the old compiler behind a temporary switch (T13).
- D10 (settled by the owner, moved here). "Build and Play" is not added: Build only, as WinForms (T24).
- D11 (settled by the owner, moved here). "Use New #INCLUDE Method" applies to NG_Center only; the
  NG_Scripter.NET build flow, including how and when its output is shown, is designed from scratch (T13).
- D2 (decided 2026-11-22, agent with owner direction, moved here from the open list). TextMate for every
  language. ClassicScript uses the generic TextMate grammar from NG_Scripter.NET (a mnemonic is any UPPER_SNAKE
  identifier; the same grammar serves a VS Code extension, T48) with exact command, mnemonic and plugin colouring
  from the language service's semantic tokens on top (stage A). GameFlow and TRX JSON5 use TextMate (correct
  escapes, multi-line block comments, colouring while typing); Lua already does. `RegexHighlightingRuleSet` is
  not used. The editor stays hidden (or shows the previous frame) until the first viewport is tokenized, which
  hides the 20-50 ms first-paint flash. Spike numbers: phase 0. Theming is the same either way (T31).
- D12 (settled by the owner, moved here as T23).
- T23. (Owner) The current WPF studio during the rewrite (was D12; option B, B-keep): work on a long-lived
  branch; master is not touched until parity. During phases 1-4 the current WPF studio, its tests
  (`Tests/TombEditor.Tests/ScriptingStudio`) and `TombLib.Scripting.UI` are kept compiling with minimal
  mechanical fixes only (namespace moves, renamed types, adapter calls), with no behaviour work; a test may
  be marked `[Ignore("T23: deleted in phase 5")]` where a fix would be more than mechanical. At the end of
  phase 5, once TombIDE hosts the new studio skeleton, all three are deleted and TombIDE hosts only the new
  studio. Until the branch merges, the WinForms studio on `origin/develop` stays the product. If keeping the
  old studio compiling in some phase turns out to need more than mechanical fixes, ask the owner before
  excluding it from the solution early.
- T24. (Owner) No "Build and Play". The toolbar and Build menu have Build only, as WinForms.
- T25. (Owner) The game and level project model is redesigned later, as its own TombIDE sweep, not before
  the studio work. The studio reaches the current model through one adapter (`ScriptWorkspaceFactory`) and a
  written contract (section 2.7), so the later swap changes the adapter only. Seed document:
  `TOMBIDE-PROJECT-REDESIGN-SEED.md`.
- T26. (Owner, was D13) TRX + Lua is supported from day 1, for every TRX version (TR1X, TR2X, TR3X), with no
  version gate: Lua editor features on an engine build that cannot run Lua are harmless. The TRX profile always
  has both bindings; there is no "Enable Lua documents" toggle for TRX. Day-1 defaults:
  - Lua binding: `**/*.lua` under the script folder (the same root as the TRX binding; the old studio only
    widened its filter to `*.json5|*.lua`); the profile has no Lua builder.
  - API stubs: the bundled TRX presets ship no `.lua` files, no Lua API stubs and no `.luarc.json`, so the
    language server starts with general Lua support only. TRX's Lua stub layout is not defined yet and will
    have its own structure (only TEN has `.API` and `.luarc.json`). When it exists, the studio needs no change
    if the layout is configuration the Lua language server reads from the project; otherwise the TRX profile or
    integration is updated then.
  - Runtime version: the language server default until a `.luarc.json` sets one.
  - Cross-language links from `gameflow.json5` to `.lua` files and Lua-specific IDE automation are not needed
    for day 1; they use the T17 extension points when TRX defines them.
- T27. (Owner) `TombIDE.Shared` is broken up later, together with the project redesign (T25), not before the
  studio work. Today it mixes the project model, app-wide shell state (`IDE` singleton and its event bus,
  `IDEConfiguration`), WinForms UI (`FormLoading`, `ImageHandling`), scripting concerns (`DefaultLayouts`,
  `Docking/LegacyDockLayoutTypes`, `Messaging/Scripting`, `ScriptGenerator`, `TENApiService`, the
  `LuaApiBuilder` reference and the LuaLS extraction target) and engine knowledge in helpers
  (`PathHelper.GetScriptFilePath`, `GetLanguageFilePath`, `GameVersionHelper`). Groundwork during the studio
  work, so the later breakup does not touch the studio:
  - add nothing new to `TombIDE.Shared`; the host contract gets its own small project (phase 5);
  - the new studio uses no `TombIDE.Shared` type outside the adapter files (phase 5 architecture test);
  - studio-owned pieces leave `TombIDE.Shared` when their slice is built: layouts (phase 5), the LuaLS
    extraction target and `LuaApiBuilder` reference (phase 6, Lua module), `Messaging/Scripting` (phase 9);
  - script edits requested by ProjectMaster go through one host-contract request API (phase 5).
  The breakup itself is described in `TOMBIDE-PROJECT-REDESIGN-SEED.md`.
- T28. (Owner) Pane names. "Content Explorer" MUST be called "Outline", as in VS Code (View menu "Outline",
  command `view.outline`, feature folder `Features/Outline`). "Reference Browser" is renamed "Script
  Catalog" (tab title "Catalog", View menu and tooltips "Script Catalog", command `view.scriptCatalog`,
  folder `Features/ScriptCatalog`), because it collided with the IDE term "References" (find all
  references), which keeps its name. Hover cards link "Open in Script Catalog". Old names do not survive anywhere:
  old layouts and settings are not imported (T30). Use the new names in all new
  code, resources, localization keys, tests and docs.
- T29. (Owner) File Explorer toolbar: a compact icon row above the filter box with New File, New Folder,
  Refresh, Collapse All, Reveal Active File, Show All Files (toggle) and Open Containing Folder, so the pane
  has a real toolbar instead of a single filter. Show All Files off shows only files a workspace binding
  owns; on shows everything under the script root with unowned files dimmed (phase 7). `.tide` is never shown,
  even with Show All Files on (T46); the toggle persists in `.tide\state\explorer.json`.
- T30. (Owner) No backward compatibility for configuration. The Scripting Studio's settings, key binding
  overrides, dock layouts, colour schemes, toggles ("Enable Lua documents", "Use New #INCLUDE Method") and
  other configuration start over with defaults; old configuration files are left in place and never read,
  and no import or former-id code is written. The settings model and Options UI follow current best practice
  (searchable, grouped, described, resettable, JSON as the source of truth; section 4 and phase 8) instead of
  copying the old settings structure, within the DarkUI look and shared options shell of T16. Not
  configuration, so still carried over: the user's own content, i.e. session backups of unsaved text.
  Tomb Editor's settings are outside this decision; phase 11 decides their compatibility separately.
- T31. (Owner) Editor themes are VS Code colour theme files. The old TombIDE schemes are converted (one file
  per scheme for every language, same colours) and real VS Code and community themes are bundled where their
  licence allows redistribution outside VS Code: VS Code's default themes (Dark Modern, Dark+, Light Modern,
  Light+, High Contrast Dark and Light), One Dark Pro, Tokyo Night (dark and light) and Ayu Light, all MIT,
  pinned to commits in `ExternalResources.md`, kept byte-identical with their licence files. The VS Code
  themes that come from Colorsublime (Monokai, Monokai Dimmed, Abyss, Kimbie Dark, Quiet Light, Red) are not
  bundled: their upstream licences could not be verified. Material Theme is not open source. Labels avoid
  other companies' product names ("VS15", not "Visual Studio 2015"). Defaults: VS15 on dark DarkUI themes
  (the old ClassicScript default), Light Modern on DarkUI Light. Users can add any VS Code theme. Staged
  files: `TombLib/TombLib.Scripting.Wpf/Themes/`.
- T32. (Owner) No `LuaLibraryFolders` in the language binding. Lua configuration is the project's own: API
  stubs inside the script folder (TEN: `.API`, generated by `TENApiService` on engine install and update) and
  a `.luarc.json` in the script root, which the Lua language server reads itself. The studio passes no library
  folders, runtime version or diagnostic settings, and never generates stubs. The same setup works when the
  project is opened in VS Code. The upcoming ClassicScript + Lua engine (D9) will say where its stubs come
  from; TRX's Lua stub layout is not defined yet (T26).
- T33. (Owner) Do not carry TombIDE's language and engine mix-up into the new model. A language is editor
  tooling for one file format (assets, features, custom editors); an engine profile owns everything
  engine-specific: language bindings, builders with their triggers, Script Catalog data, required files and the
  engine script integration for level requests. Removed from the language: capabilities flags (a feature
  exists when its provider does), `CommentSyntax` (from `language-configuration.json`), document kinds
  (custom editors instead), `CreateBuilder`, `IReferenceCatalog`, `ProtectedFiles` and
  `IScriptProjectAutomation`. Removed from the binding: `AnchorFiles`, `BuilderId` and the untyped options
  dictionary (now language-typed JSON). `ScriptAutomationRoute` is replaced by one `IEngineScriptIntegration`
  per engine with typed queries and optional engine-specific interfaces, replacing the IDE event plus
  `IDE.Instance.ScriptDefined` / `StringDefined` round trip. Required files are confirmed before rename or
  delete instead of being silently locked (WinForms locked only `script.txt` and `english.txt`).
- T34. (Plan review) A Layer A project `TombLib.Scripting.Engines` (net8.0) references every language library
  and holds the engine profile data as JSON files with a reader, the builder registry, the integration
  registry and every `IEngineScriptIntegration`. Reason: a ClassicScript + Lua engine needs both languages'
  writers, which neither core nor a language library may reference; JSON profiles make the later engine
  manifest a file move. The Layer D `ScriptEngineProfileCatalog` only maps `TRVersion.Game` to a profile id.
- T35. (Plan review) Language contract details: `IScriptLanguage.ParseOptions` turns the binding's JSON
  options into a typed object or validation issues; `CreateFeatures` never blocks; `ILanguageFeatureSet` is
  `IAsyncDisposable` and owns its backends (one `LanguageServerFeatureProvider` per Lua binding, one
  `CompilationHost` per TRNG binding); `LanguageBindingContext` exposes folders, binding, options, snapshot
  source, locator and logger, never the engine profile. The Lua module only supplies the server path,
  observes state and restarts by recreating the feature set.
- T36. (Plan review) Saving to disk without the user asking (`DocumentAutosaver`) is off by default, as in
  WinForms (which only wrote `.backup` sidecars); drafts for crash recovery stay on. When autosave is turned
  on, its saves never trigger build on save: build on save runs only after an explicit user save (Save,
  Save All, save from a prompt), never after an autosave or an automation save.
- T37. (Plan review) File-to-binding resolution is first match in profile order (include matches, exclude
  does not), with `PathGlobFilter`; no glob specificity ranking.
- T38. (Plan review) `TombLib.Workbench` is split into `TombLib.Workbench` (net8.0: catalog, runner, key
  binding service, palette controller and providers, agent bridge) and `TombLib.Workbench.Wpf` (key
  dispatch, emitters, presenters, dialogs, options shell, theme bridge). Reason: Tomb Editor reuse and a later non-WPF host
  without WPF coupling; the split costs nothing when the projects are created.
- T39. (Plan review) One MSBuild property `NickelonyVersion` in `Directory.Build.props` versions every
  Nickelony package, replacing the per-package properties. Reason: every preview nuspec pins its siblings to
  the exact same version (`[1.0.0-preview.51]`), so mixed versions cannot restore anyway.
- T40. (Plan review) Host boundary: the hosting contract project defines `IScriptingStudioProjectSource`
  (what 2.7 needs, implemented by TombIDE over `IDE` and `IGameProject`); WinForms entry points that need an
  async answer (close prompt, ProjectMaster level requests) cancel or defer and await, never block (2.5).
- T41. (Plan review) TRX level registration: the old `ScriptGenerator` returns nothing for TRX, so for parity
  `RegisterLevelAsync` on the TRX integration returns an empty edit and `RenameLevelAsync` renames the
  `"title":` line only (parity inventory section 10). Real TRX generation is a later feature.
- T42. (Plan review) TombIDE writes an NLog file next to `TombIDE.exe` through the shared
  `TombLib.Utils.Logging` helper, as Tomb Editor does (`TombEditorLog.txt`), from phase 5, so user-action
  warnings required by `AGENTS.md` and async failures are diagnosable. A small `ILogger`-to-NLog bridge is
  passed to every Nickelony component that takes an `ILogger` (document store, file watcher, language server
  providers, settings and key binding stores), so library warnings reach the same file (T47f).

- T43. (Owner, delegated) Settings are declared once and everything else is generated from the declaration,
  as in VS Code, instead of extracting Tomb Editor's reflection-based option model:
  ```csharp
  public sealed record SettingDescriptor<T>(
      string Id,                      // "editor.fontSize", "classicScript.autocomplete", flat JSON key
      string Category,                // page path in the Options window, e.g. "Editor/Font"
      T Default,
      LocalizedText Title,
      LocalizedText Description,      // shown under the control and searched
      SettingScopes Scopes,           // User, Project (project values override user values)
      SettingEditorHint? Editor = null, // range, enum values, font, colour, file or folder path
      Func<T, string?>? Validate = null);
  ```
  Modules and languages contribute descriptors to an `ISettingsRegistry` (language pages appear for the
  languages bound in the workspace); code reads typed values through `ISettings`; values live in
  `JsonDocumentStore` files behind an `ISettingsStore`: user values under `<ProgramDir>\Configs`, project-scope
  values in `<project root>\.tide\settings.json` (T46; hand-editable, shareable). The Options window (pages,
  controls, search,
  modified markers, resets, Apply / OK / Cancel) is generated from the registry, with custom pages for
  shortcuts, themes and the agent bridge. Tomb Editor joins in phase 11 through an `ISettingsStore` adapter
  over its existing `Configuration`, so its settings file does not change. The schema lives in the neutral
  `TombLib.Workbench` (T38) and is a candidate to move into `Nickelony.Toolkit.Settings` once proven (T44).
  Built inside this plan (phases 5 and 8), not as a follow-up, because the Options shell is built once.
- T44. (Owner) The Nickelony libraries (Toolkit, CodeKit, Lsp) are in active development and TombIDE is their
  proving ground before they become a locked public API. During this plan they come from the local preview
  feed; for a release, compiled DLLs are committed under `Libs/` so the repository builds without the
  sibling checkout; NuGet releases come later, once user feedback settles the API. Gaps found here are fixed
  upstream, not worked around (section 7). The gaps the sample review found are listed in T47 (g).

- T45. (Owner, delegated) Two schedule and parity safeguards: (1) phase 6 makes TRNG usable end to end
  (edit, diagnostics, build, Problems, Script Catalog) before the other languages and the rest of phase 7,
  and the branch merges `origin/develop` at every phase exit, which shortens the time without a usable
  studio that T23 creates; (2) ProjectMaster generates TEN's `.API` and `.luarc.json` on project open
  when they are missing (phase 9), so older TEN projects do not lose API completion under T32.

- T46. (Owner, delegated) Per-project state lives in a `.tide` folder at the project root, next to the
  `.trproj`, not in user data. This reverses the location chosen in T6. The owner proposed the folder; the
  layout and rules below came from the sample adoption review.
  - Name: lowercase `.tide`, not `.TIDE`. It matches `.vs`, `.vscode`, `.idea` and `.git`; git ignore patterns
    are case-sensitive, so one fixed spelling avoids mismatches; `.TIDE` would differ from the shipped `TIDE`
    program folder only by the dot, which invites confusion in support instructions. TEN's `.API` is the
    engine's choice (the shipped `.luarc.json` names it), not a convention to follow.
  - `.tide\settings.json` is shareable: the T43 project-scope overrides and the T17 binding override file. It
    is hand-editable and travels with a zipped or versioned project.
  - `.tide\state\` is machine-local, through `Toolkit.WorkspaceState` (`CreateInWorkspace`; the nested path goes
    through the store's public constructor and its `WorkspaceStateStoreOptions`): open tabs with caret and
    first visible line, pinned tabs, dock arrangement, active layout name, explorer expansion, Problems
    filters, bookmarks (CodeKit `BookmarkWorkspaceStore`) and, later, fold state.
  - `.tide\.gitignore` contains `/state/`, so git users get the right split without editing their own ignore
    file. The folder gets the Windows Hidden attribute at creation (a leading dot hides nothing on Windows).
  - Stays elsewhere: drafts of unsaved text stay in user data (private content that must not travel in a shared
    or zipped project); named layouts and key bindings stay global (2.6, T5).
  - Safety: a `.tide` can arrive in someone else's ZIP, so every restored path is checked to lie under the
    project root (or the script folder when it is outside the root) before it opens, and a full-path key is
    never followed to a UNC path.
  - One shared `.tide` exclusion (`ProjectStateFolder`: any `.tide` segment below the project root, nested ones
    included, compared `OrdinalIgnoreCase` on every platform because the folder travels in archives; the folders
    above the root never count, so a project stored under a folder named `.tide` keeps its files) is
    used by the File Explorer (hidden even with Show All Files on, T29), find in files, quick open, the file
    watcher, the builders' script folder copy, the script file lookups that replace `PathHelper`, and the
    archive service (a custom script folder can equal the project root).
  - Session restore opens the saved tabs. When no tab is restored (first open, no tab file, an empty saved
    list because the user closed every tab, or every saved path missing or rejected by the check above), the
    studio opens the project's main script file, as WinForms does at start-up: `Script.txt` for TR4, TRNG, TR2
    and TR3, `Gameflow.lua` for TEN, `gameflow.json5` for TRX. The path comes from
    `IGameProject.MainScriptFilePath` through the host contract (2.7), not from the profile's required files.
    If that file does not exist, nothing opens and a warning is logged.
  - Old WinForms `.bkmrk` sidecar files are not imported (T30 spirit); they stay visible as ordinary files.
  - Why the root, not the script folder or user data: a project rename moves the root (`GameProjectBase.cs`),
    so the state goes with it, while user data is keyed by a hash of the root path and would lose it; the
    release archive takes only engine subfolders (`GameArchiveServiceBase.cs`), while the script folder ships
    inside engine releases and is copied into the compiler staging folders on every build.

- T47. (Owner, delegated) Release-1 adoptions from the review of the Nickelony samples
  (`../LanguageServer/samples/Nickelony.Samples.Wpf` and `../LanguageServer/shared/Samples`). Each is built in
  the phase the checklist names. The review's later and skipped findings are not release-1 work; the later
  ones are listed after phase 10.
  - (a) File encodings. Language files are often code-page text with no byte-order mark, and the compilers
    here read and write Windows-1252. The document store uses `NoBomEncodings = [Utf8, Windows1252]` (strict
    UTF-8 first, then 1252), each file keeps its detected format on save, and the status bar gets an encoding
    item with "Reopen with encoding" and "Save with encoding" (as `SampleEncodings.cs`). Phase 0 checks which
    encoding NG_Scripter.NET reads and what the WinForms studio saved, to pick the format of new ClassicScript
    and GameFlow files. Test: a 1252 file with accented letters round-trips byte-identical.
  - (b) `ILanguageFeatureSet` covers every CodeKit provider slot the sample wires (2.2), so LuaLS features come
    for free: document highlights, selection ranges, type definition and implementation, range and on-type
    formatting, diagnostic tags, workspace symbols; inlay hints and code lenses behind settings, off by default.
  - (c) The "Entire project" Problems scope (T20) gets real sources for unopened files: Lua through workspace
    diagnostics (`ReportWorkspaceDiagnostics`), TRNG through `NgScripterDiagnosticsSource` built on CodeKit
    `ProjectDiagnosticsSource`.
  - (d) Palette: `#` stays workspace symbols (CodeKit fixes the prefix); the Script Catalog moves to `%`
    (CodeKit uses `>`, `@`, `@:`, `:`, `#` and `edt `, and the library reserves `?` for its list of modes);
    an open-editors mode is added.
  - (e) ClassicScript `#INCLUDE` opens through an `IDocumentLinkProvider` (Ctrl+click, F5 "Open link"), as
    WinForms did; WinForms "Reindent Code" and "Trim Ending Whitespace" map to a formatter over `CodeCleaner`
    and the line-edit trim.
  - (f) Library extras: sticky scroll, tab close rules and pinned tabs, Ctrl+Tab in recently used order, go to
    last edit location, and an `ILogger`-to-NLog bridge for every Nickelony component (extends T42).
  - (g) Upstream prerequisites (fix upstream, T44; phase 0 settles each, paths relative to
    `../LanguageServer/`):
    Outcome of the phase 0 check (owner, 2026-11-22; the owner owns these libraries, so gaps are fixed there):
    - Workspace-edit preview, EDITOR-209 (`BACKLOG.md:975`; upstream schedules it after 1.0,
      `RELEASE_1_0_PLAN.md:374`): large. Trimmed from release 1: rename and replace in files show the file
      and edit counts and ask for confirmation, with one undo step.
    - Grouped locations results control, EDITOR-220 (`BACKLOG.md:469`, after 1.0): large. Release 1 builds its
      own grouped results pane on `TreeList` (shared by Find in Files, References and Problems grouping) and
      may switch to the library control later.
    - Fold state, EDITOR-225 (`BACKLOG.md:995`): trimmed; folds are not kept across sessions in release 1.
    - `WorkspaceStateStore` hidden folder and ignore file (not recorded upstream before; `IDEAS.md:359-378`
      covers only delete, list, a synchronous path and `TryRenameFolder`): fixed upstream in phase 0 with a
      store options record; TombIDE uses it for `.tide`. Delete and list are not needed in release 1.
    - `BookmarkWorkspaceStore` blocks on async I/O (`BookmarkWorkspaceStore.cs:83-85,143-163`): accepted for
      release 1 (small files; the library documents why it cannot deadlock). TombIDE always calls the async
      `IBookmarkStore` members. `TryRenameFolder` stays an upstream idea.
    - `ProjectDiagnosticsSource` does not implement `IWorkspaceDiagnosticsSource`
      (`ProjectDiagnosticsSource.cs:62`): fixed upstream in phase 0, so the Entire project scope of Problems
      sees TRNG diagnostics in unopened files.
    - Quick-pick prefixes are not overridable (`WorkspaceSymbolQuickPickProvider.cs:67`,
      `OpenEditorsQuickPickProvider.cs:61`): not needed; the plan keeps CodeKit's prefixes and the catalog
      uses `%`.
    - Theme keys for `ChangeReviewPanel`: they exist (12 `DocumentViewsResourceKeys.ChangeReviewPanel*` keys);
      the phase 4 bridge maps them. The shared hover and pressed brush and the fixed disabled opacity
      (`BACKLOG.md:1227`, THEMING-2) are cosmetic and reported upstream only if they look wrong.

- T48. (Owner) NG_Scripter.NET (sibling repository `../NG_Scripter.NET`, owned by the owner) is the source of
  truth for the ClassicScript language: grammar, reference data and language features. Basis: the 2026-11-22
  design study (read-only apart from one timing probe). Details:
  - Project: a new UI-free project `TRNGScriptCompiler.LanguageService` (and tests) beside the compiler, with
    its own neutral types (0-based UTF-16 positions; results shaped like the CodeKit and LSP requests they
    answer, so the adapters stay mechanical) and no package references (the Nickelony previews are not locked,
    T44, and NG_Scripter.NET's CI cannot reach the local feed). It reads the compiler's read-only tables through
    `InternalsVisibleTo` under an architecture test that lists the internals it may touch. The compiler path,
    its public surface, its parity tests and the `CompilationHost` diagnostics do not change (members may be
    added; the content, order and count of the diagnostics stay as they are); any
    compiler-internal change needs parity runs (`Run-Parity.ps1`), and a small duplicated tolerant tokenizer is
    preferred over changing the compiler's lexer. The compiler stays the only diagnostics source (T13); TR4
    keeps the existing regex `ClassicScriptDiagnosticsProvider` (D14). TombIDE adapts the neutral types to CodeKit providers
    (Layer A, ClassicScript only).
  - Dialect: a flag `tr4` / `trng` in the language service, never in the compiler (a TR4 mode there would be a
    compile behaviour with no VB6 reference). TR4 filters commands and sections to the classic ones and marks NG
    commands.
  - Stage A, inside this plan (phase 2): the reference data moves to NG_Scripter.NET as JSON with a schema per
    dataset (wording unchanged, structure cleaned). `scripter_constants.txt` stays the only source for what it
    already holds (no JSON copy), and the derived TombIDE files are deleted. The drift found is fixed: 15
    constants missing from `MnemonicConstants.json`, the two `"."` decimal values (`GTD_IGNORE_HEIGHT`,
    `MPS_DISABLE`), `CryptPersonalKey` missing from `Commands.json`, `FMV` classified differently, NG_Center's
    outdated copy of the constants file (noted only), and plugin scripts parsed by two readers. The consistency
    tests move there. The ClassicScript TextMate grammar lives there too (D2). On top: an error-tolerant syntax
    model with a token stream, outline symbols, folding, `#INCLUDE` links, semantic tokens and the dialect flag.
    Script Catalog sources (T18) read the language service's public reference catalog.
  - Stage B, after release 1: completion, hover, signature help (the argument hint), go to definition, next free
    index and rename on the language service (no TR4 syntax checks, D14); then a stdio
    LSP server and a VS Code extension (no Nickelony LSP server package exists; `IDEAS.md` in ../LanguageServer
    proposes `Nickelony.Lsp.Server`). Until stage B, release 1 keeps TombIDE's existing ClassicScript
    completion, hover and signature providers, moved to `ITextSnapshot` with no new investment, reading the
    stage A reference data. If the stage A syntax model is solid at the end of phase 2, pulling stage B items
    forward is allowed with an owner decision.
  - Stage B is deferred, not cancelled (owner, 2026-11-22): ClassicScript is in maintenance mode (vanilla TR4
    will likely go, TRNG moves to TRNG-CE, which keeps `Script.txt` for a while), so stage B is scheduled only
    by an owner decision, prioritised by TRNG-CE's ClassicScript support. Maintenance mode limits scope, not
    code quality. Its recorded design (see "Later, after release 1" in phase 10 and the decision log) covers the
    public Core API, the design-audit items left for it, the server package and the parser agreement test.
  - Timing (T13 spike): warm `CompilationHost` runs take 5-29 ms from an ordinary path; the 80-105 ms first
    seen was ancestor-folder listing in path resolution, fixed upstream, and a cached environment saves only
    4-8 ms of a run. Typing features therefore need a per-document tolerant parse (the cached environment is an
    optimisation). The compiler's parser stops at the first error and hides every other diagnostic (VB6
    behaviour, measured by the spike; it must not change), which is why the language service has its own
    tolerant parse.
  - Release coupling: NG_Scripter.NET is pinned by tag for a release; its compiled DLLs go under `Libs/` like the
    Nickelony libraries (phase 10, T44). It is a second sibling project to keep building (0.1; the Stanza drift
    broke the build once, and since NG_Scripter.NET `87587f8` Stanza no longer runs for consumer builds).

### Decided in phase 0 (D-ids; the decision log has the dates)

- D1 (2026-11-22: option a, AvalonDock 5.0.2; result in the phase 0 "Execute D1" item and the log).
- D2 (2026-11-22: TextMate for every language).
- D3. Build execution (confirmed 2026-11-22). TRNG: in-process `IScriptBuilder` over NG_Scripter.NET by default,
  NG_Center kept as the old compiler (T13). TR4 and GameFlow: own `IScriptBuilder` over `Toolkit.Subprocess`,
  results pushed into `ProblemTracker`; `Toolkit.Tasks` problem matchers only if their console output suits
  them.
- D4. Explorer row rendering (confirmed 2026-11-22): a custom `TreeListView` row template with real file and
  folder icons (`TombLib.Icons` or shell icons), not glyphs.
- D6. Project layout of the workbench (confirmed 2026-11-22): `TombLib.Workbench` and `TombLib.Workbench.Wpf`
  (T38) are their own projects, so tools that do not want the Toolkit packages do not get them. The T16
  options shell lives in `TombLib.Workbench.Wpf` (the shell, its generated pages and the shortcuts page).
- D8. Build on save scope (confirmed 2026-11-22): TRNG with NG_Scripter.NET only (in-process, milliseconds),
  never with NG_Center (T13); TR4 and GameFlow builds do not run on save.
- D13 (settled by the owner, moved to Taken as T26). TRX + Lua from day 1 for all TRX versions, no gate.
- D14 (answered by the owner 2026-11-22, see the log): the DOS `script.exe` accepts only the old commands
  (`Commands.json` "old" set). TR4 support stays minimal: the `tr4` dialect offers only the old commands, the
  DOSBox build and the regex `ClassicScriptDiagnosticsProvider` stay as they are, and no TR4 syntax checks are built. Vanilla TR4
  will most likely be removed later, and TRNG will be replaced by TRNG-CE, which also supports Lua.

### Open

- D9. The upcoming ClassicScript + Lua engine (owner to supply; on 2026-11-22 the owner said TRNG will be
  replaced by TRNG-CE, which also supports Lua, so this is expected to be TRNG-CE, the successor of the TRNG
  profile): its `TRVersion.Game` value, folder layout (where `script.txt` and the Lua scripts live), how its
  level registration and strings work (its `IEngineScriptIntegration`), whether its Lua build step depends on
  the ClassicScript output, and where its Lua API stubs come from. Deferred by the owner on 2026-11-22; until
  then, the test-only profile from phase 6 stands in for it.

### Decision log

| Date | Id | Decision | By |
| --- | --- | --- | --- |
| 2026-11-20 | T1-T7 | Proposed in this plan | plan author |
| 2026-11-20 | T8-T13 | Owner review of mockup revision 1: keep toolbar, keep Tomb Editor docking look, no extra sidebar, keep argument hint box, stay on DarkUI design, no engine picker, use NG_Scripter.NET with build on save | owner |
| 2026-11-20 | T14-T15 | Owner review of mockup revision 2: add back/forward navigation (CodeKit `NavigationHistory`); argument hint box in the status bar centre; File Explorer over Reference Browser on the right, Content Explorer and Find in Files tabbed on the left (layout part superseded by the revision 3 row) | owner |
| 2026-11-20 | T16 | Owner: options window follows Tomb Editor's Options look, streamlined, as one shared shell for both tools | owner |
| 2026-11-20 | T17 | Owner: ClassicScript and Lua must work in the same workspace (upcoming engine supports both); workspaces become compositions of language bindings from an engine profile | owner |
| 2026-11-20 | T18 | Owner asked for a mockup of the split between browsing and reading references: adaptive Reference Browser (tall or wide) plus full descriptions in a document preview tab; "Classic" named layout with the browser at the bottom (description tab part superseded by the revision 3 row) | owner |
| 2026-11-20 | T10, T14, T15, T18-T21 | Owner review of mockup revision 3: category list not dropdown; no Insert/Copy buttons; responsive pane; descriptions always split beside the code; plain-text descriptions (Markdown later); no left column by default, Content Explorer as a tab; argument hint text left-aligned and scrolling; Back/Forward first on the toolbar with better icons; WinForms is the UX baseline but not code to port; VS-style Problems filtering | owner |
| 2026-11-20 | T18 | Owner review of revision 4: every column value copyable; tall shape uses list + details; category tabs with full names (never abbreviated) in an even, left-aligned grid | owner |
| 2026-11-20 | T22 | Owner: the mockup is a rough sketch; code quality and user workflow win over the drawing; deviations are logged | owner |
| 2026-11-20 | T18 | Owner: the Reference Browser design is a hypothesis; on traps, usability and code quality win over the sketch; prototype on real data before the full build | owner |
| 2026-11-20 | T1, T19, D12 | Owner: current WPF studio is broken and not a reference; WinForms is the only functional baseline (T19); D12 opened | owner |
| 2026-11-20 | T1, T6, T9, T18, 2.1-2.6, phases 0-10 | Applied handoff review: legacy-layer library strategy (recorded as D12 option A per the owner row above, not decided), Layer A free of `TRVersion`, explicit TFMs, D1 execution step, phase reordering, Lua highlighter injection, host contract in `TombIDE.Shared` (later changed by T27), reference-group recipe fixed (`MoveToNewGroup`), and smaller fixes; D5 moved to Taken; D10 and D11 opened for the owner | plan author (review) |
| 2026-11-20 | T23 (was D12) | Owner: D12 = B-keep. Long-lived branch; the current WPF studio, its tests and `TombLib.Scripting.UI` are kept compiling with mechanical fixes only during phases 1-4 and deleted at the end of phase 5; master untouched until parity | owner |
| 2026-11-20 | T24 (was D10) | Owner: Build and Play removed; Build only, as WinForms | owner |
| 2026-11-20 | T13, D7, D11 | Owner: NG_Scripter.NET is the default compiler via ProjectReference (D7 = b); NG_Center kept as-is behind a temporary build-only switch; Use New #INCLUDE applies to NG_Center only; the NG_Scripter.NET flow is designed from scratch; build on save is unavailable with the old compiler; diagnostics always come from NG_Scripter.NET | owner |
| 2026-11-20 | T17, D13 | Owner: TRX will also use Lua next to JSON5; the mixed-workspace design must be flexible for any combination (shape table, engine-agnostic Lua module, same language bound more than once, cross-language link extension point); D13 opened for TRX Lua details | owner |
| 2026-11-20 | T25 | Owner: redesign the project model later as a TombIDE sweep; add the project model boundary (one adapter, written contract) now; seed document created | owner |
| 2026-11-20 | T26 (was D13) | Owner: TRX + Lua exists today and is supported from day 1 for all TRX versions, no version gate; Lua always on for TRX; API stubs optional data | owner |
| 2026-11-21 | T27, phase 5 | Owner: `TombIDE.Shared` is broken up with the project redesign, after the studio; groundwork now: nothing new in Shared, host contract in its own project (no longer in `TombIDE.Shared`), architecture test, request API for ProjectMaster script edits | owner |
| 2026-11-21 | T28, T21, T18 | Owner: "Content Explorer" MUST be "Outline" (VS Code); "Reference Browser" renamed "Script Catalog" (tab "Catalog") so it no longer collides with References; old ids mapped only on import (import later dropped by T30) | owner |
| 2026-11-21 | T29, phase 7 | Owner: File Explorer gets an icon toolbar with Show All Files and other quick actions above the filter | owner |
| 2026-11-21 | T18, phase 7 | Owner review of revision 4 plus a data study of the real catalogs (revision 5): tall categories become a narrow vertical list with wrapped full names and conditional edge fades (tab grid and `GridTabStripStyle` dropped); icon-only copy button per value; Ctrl+C copies the per-catalog primary value; search with per-category match counts; data-driven column metadata; commands show their syntax; tall pane default 340 DIP | owner |
| 2026-11-21 | T18, 2.6, phases 4 and 7 | Owner review of revision 5 (revision 6): category ComboBox instead of a list; one component and one DataGrid in every dock shape with column priority hiding and row details; no per-value copy icons (Ctrl+C on the current cell, context menu); no description panel or excerpt in the pane; only short values in the grid, long text in the split, command syntax not shown; `AdaptiveLayout` and the edge-fade behaviour dropped | owner |
| 2026-11-21 | T30, T4, T5, T28, phase 8 | Owner: no backward compatibility for configuration; settings designed to best practice from scratch; old files ignored, no import code; session backups of unsaved text still restored | owner |
| 2026-11-21 | T31, 2.3, D2, phase 3 | Owner: VS Code theme format for every language; old schemes converted and staged; licence-checked VS Code, One Dark Pro, Tokyo Night and Ayu themes bundled; Colorsublime-derived and Material themes excluded; scope table makes any theme work; user themes folder | owner |
| 2026-11-21 | T32, 2.2, T26, phases 2 and 6 | Owner: `LuaLibraryFolders` removed; TEN's `.API` is in the workspace and `.luarc.json` already configures the server; the studio stops calling `TENApiService` and stops repeating `duplicate-set-field` | owner |
| 2026-11-21 | T33, 2.2, 2.5, 2.7, phases 1, 2, 6, 7 and 9 | Owner asked to re-check the language model against TombIDE's design: engine concerns moved from `IScriptLanguage` and `LanguageBinding` into `ScriptEngineProfile` and `IEngineScriptIntegration`; redundant members removed; required files confirmed instead of locked | owner |
| 2026-11-21 | T34, T35, T37, 2.1, 2.2, phases 1, 2 and 6 | Independent architecture review: `TombLib.Scripting.Engines` for profile data (JSON), registries and integrations; language options parsing, disposable feature sets that own their backends, no engine profile in the binding context; first-match file resolution; Layer A allowed references completed | plan review |
| 2026-11-21 | T36, phases 5 and 6 | Autosave to disk off by default (WinForms never saved unasked); build on save only after explicit user saves | plan review |
| 2026-11-21 | T38, T39, 2.1, 2.4, phases 0 and 4 | `TombLib.Workbench` split into a net8.0 core and `TombLib.Workbench.Wpf`; one `NickelonyVersion` property | plan review |
| 2026-11-21 | T40, T41, T42, 2.5, 2.7, phases 5, 6 and 9 | Host project source in the hosting contract project; async rules at WinForms boundaries; TRX level registration a no-op for parity; TombIDE NLog file; plugins-changed request and silent-action finishing rules added; stale flag, import and former-id steps removed (T23, T30) | plan review |
| 2026-11-21 | T43, T16, phases 5, 8 and 11 | Owner delegated: settings declared once (descriptor registry, typed access, JSON store), Options window generated from it; Tomb Editor joins through a store adapter; built inside this plan | owner (delegated) |
| 2026-11-21 | T44, phase 10, section 7 | Owner: Nickelony libraries are in active development with TombIDE as proving ground; local preview feed during the plan, compiled DLLs in `Libs/` for a release, NuGet later; fix gaps upstream | owner |
| 2026-11-21 | T45, phases 6 and 9, section 7 | Owner delegated: TRNG usable end to end first, regular merges from `origin/develop`; ProjectMaster generates missing TEN `.API` / `.luarc.json` on project open | owner (delegated) |
| 2026-11-22 | T46, T6, T20, T29, T43, 0.1, 1.4, 2.2, 2.5-2.7, phases 1-3 and 5-9, section 7, seed | Owner proposed a per-project state folder; lowercase `.tide` at the project root (not the script folder or user data): shareable `settings.json`, git-ignored machine-local `state\`, Hidden attribute, one shared exclusion, restored paths validated; reverses the user-data location of T6; drafts stay in user data, named layouts and key bindings stay global; when no tab is restored, the main script file (`IGameProject.MainScriptFilePath`) opens as in WinForms, a missing one logs a warning | owner (delegated) |
| 2026-11-22 | T47, T20, T42, T44, 2.2, 2.4, 2.5, phases 0 and 1-10, section 7 | Sample adoption review accepted for release 1: file encodings (`NoBomEncodings` [Utf8, Windows1252], reopen and save with encoding); every CodeKit provider slot in `ILanguageFeatureSet`; real sources for Entire project Problems; `#` stays workspace symbols and the Script Catalog moves to `%`, open-editors mode added; ClassicScript `#INCLUDE` links, Reindent and Trim; sticky scroll, tab rules, pinned tabs, go to last edit, `ILogger`-to-NLog bridge; upstream prerequisites listed | owner (delegated) |
| 2026-11-22 | T26, T32, phase 6 | Owner correction: only TEN has `.API` and `.luarc.json` and ships them; TRX has neither and its Lua stub layout is not defined yet (it will have its own structure); the studio needs no change if that layout is configuration the Lua language server reads from the project, otherwise the TRX profile or integration is updated then | owner |
| 2026-11-22 | T36, T46, phase 5 | Owner: drafts of unsaved text restore silently on project open, as VS Code's hot exit (documents open dirty, no prompt, no status bar message) | owner |
| 2026-11-22 | Phase 0, T23, D3, D4, D6, D8, D9 | Owner: pre-plan working-tree changes committed as they were (`TombEngine.wad2` left uncommitted), `DispatcherTaskWaiter` committed as a T23 mechanical fix; the long-lived branch is `Nickelony/Toolkit-preview.50`; agents commit per logical step, nothing is pushed; D3, D4, D6 (with the T16 options-shell home in `TombLib.Workbench.Wpf`) and D8 keep their defaults; D9 deferred, the test-only ClassicScript + Lua profile stands in. Later note (2026-11-22): the `TombEngine.wad2` change is no longer in the working tree | owner |
| 2026-11-22 | T47a, phase 0 | New ClassicScript (TR4, TRNG) and GameFlow (TR2, TR3) files are Windows-1252, no BOM, CRLF; existing files keep their detected format (strict UTF-8 first, then Windows-1252; BOM kept); saving a character outside Windows-1252 asks first (Cancel by default; UTF-8 with BOM only keeps the text, the build rejects it); the NG_Center and TR4 copy steps decode the detected encoding and write Windows-1252 strictly; the TR4 and TRNG preset BOM is removed; Windows-1252 is a hard game requirement. Basis: NG_Scripter.NET reads unmarked text as Windows-1252 and warns on UTF-8 without a BOM and on any BOM; the WinForms studio corrupts Windows-1252 accents on open (AvalonEdit decodes as UTF-8) and copies files to NG_Center and GameFlow as UTF-8 or raw bytes; details in the phase 0 encodings item | owner (agent recommendation confirmed with changes) |
| 2026-11-22 | T47(g), phases 0, 5 and 7 | Owner: upstream prerequisites settled. Fixed upstream now: `ProjectDiagnosticsSource` implements `IWorkspaceDiagnosticsSource`, `WorkspaceStateStore` options for a hidden folder and an ignore file. Trimmed from release 1: rename and replace previews (EDITOR-209), fold state (EDITOR-225). Own grouped results pane instead of EDITOR-220. Accepted: `BookmarkWorkspaceStore` synchronous I/O. Not needed: prefix overrides, state delete and list. The owner owns the libraries and NG_Scripter.NET; gaps are fixed there directly | owner |
| 2026-11-22 | D1, phase 0 | Decided (a): AvalonDock 5.0.2 across DarkUI.WPF, Tomb Editor and the old studio; no theme port and no layout migration needed; pixel-identical in all four themes; manual docking checks listed for the owner | agent (owner delegated) |
| 2026-11-22 | T3, phase 0 | Localization of Nickelony controls: a studio-side `ControlStrings` adapter fills the libraries' options, labels records and hooks from `ILocalizationService`; hard-coded texts fixed upstream with labels records (FindBar, QuickPick help mode name, ChangeReviewPanel, FileOperations messages) | agent (owner delegated) |
| 2026-11-22 | T48, T13, T18, T44, D14, 0.1, 1.5, 2.1, 2.2, phases 0, 2, 7 and 10, after phase 10, section 7 | NG_Scripter.NET is the source of truth for the ClassicScript language: new UI-free `TRNGScriptCompiler.LanguageService` project (neutral types, no packages, read-only access to compiler tables) beside the unchanged compiler; `tr4` / `trng` dialect flag in the language service only; stage A in phase 2 (reference data as schema-checked JSON with `scripter_constants.txt` as the single source, drift fixed, grammar, tolerant syntax model, symbols, folding, links, semantic tokens); stage B after release 1 (completion, hover, signature help, definition, next free index, rename, TR4 checks, LSP server, VS Code extension); release 1 keeps the existing providers on `ITextSnapshot`; typing features need a cached environment (compiler runs take 80-105 ms); NG_Scripter.NET pinned by tag with DLLs in `Libs/` for a release; D14 opened for the DOS `script.exe` directives | owner |
| 2026-11-22 | D2, T31, 2.3, phases 0 and 3 | Decided: TextMate for every language, ClassicScript on the generic grammar from NG_Scripter.NET plus semantic tokens for exact colouring, GameFlow and TRX JSON5 on TextMate, `RegexHighlightingRuleSet` not used; the editor stays hidden until the first viewport is tokenized. Spike: typing under 1 ms per key for all; ClassicScript regex 31 ms first paint, generic TextMate 41 ms with a 20 ms flash (about 50 ms deep in the file), full-list TextMate 0.35 s deep restore so not used; theming identical (100% character match) | agent (owner direction) |
| 2026-11-22 | D14, D9, T48, phase 0, after phase 10 | Owner: the DOS `script.exe` accepts only the old commands; keep TR4 minimal (old-command filter, existing DOSBox build and regex `ErrorDetector`, no TR4 syntax checks), since vanilla TR4 will most likely be removed later; TRNG will be replaced by TRNG-CE, which also supports Lua (expected to be the D9 engine) | owner |
| 2026-11-22 | T9, phases 0, 4 and 5 | Presenter and theme bridge spikes: `EditorAvalonDockPresenter` works inside the ElementHost with Tomb Editor's look; host needs modeless keyboard interop per floating window (a host duty), while the ghost floating-window cleanup and focus return were fixed upstream in preview.54; theme bridge maps all Nickelony control keys to DarkUI tokens, with new DarkUI tokens (error, text control background, Classic gaps) and the implicit TextBlock foreground fix in phase 4 | agent (owner delegated) |
| 2026-11-22 | Phase 5 | Owner: TombIDE becomes per-monitor DPI aware (PerMonitorV2) like Tomb Editor; its WinForms windows are fixed at 100-200 % and across monitors | owner |
| 2026-11-22 | T13, T48, 1.5, phase 0 | T13 spike: NG_Scripter.NET diagnostics 5-29 ms and compile 10-28 ms warm, parity with NG_Center confirmed; the 80-105 ms first measured was ancestor-folder listing in path resolution (fixed upstream), not the constants file; diagnostics debounce 200 ms with a warm-up run; stopping errors hide all other diagnostics, so the language service needs its own tolerant parse | agent (owner delegated) |
| 2026-11-22 | Section 0, 0.1, 2.6, phases 0, 7, section 7 | Preview.54 adopted (`Directory.Build.props`, `ExternalResources.md`; 0 errors, all tests pass, no mechanical fixes needed). Upstream fixes landed: ghost floating window (CodeKit `168b9df34`), focus return with `EditorAvalonDockPresenterHooks.FocusTargetOf` (`5df40a22e`), `EditorLayout.Arrange(EditorLayoutState)` (`cb0b2a079`), public `QuickPickRowModel` constructor (`7ca09f425`), ElementHost interop documented (`68f6b499b`, still a host duty), and the localization records of preview.53 (`FindBarLabels`, `ChangeReviewLabels`, `HelpModeName`, `FileOperationMessages`, `DocumentFileOperationMessages`; U1-U4 done). NG_Scripter.NET pin moved from `96dac79` to `412c795` | agent (owner delegated) |
| 2026-11-22 | Phase 0 | Phase 0 closed: the exit criteria are met (Debug and Release x64 build with 0 errors; tests 1013 / 424 / 7 / 13 pass; the old studio opens a TRNG and a TEN project at HEAD and closes cleanly after a T23 fix for a close-time exception; `AvalonDockVersion` added; stale plan text updated after the checkpoint review). The owner manual docking pass stays open and gates phases 4 and 5, not phase 1 | agent (owner delegated) |
| 2026-11-22 | 2.1, phase 1 | Layer A may reference `Microsoft.Extensions.Logging.Abstractions` (the logger of `LanguageBindingContext` is the `ILogger` the Nickelony components take; Lsp.Lua brings it anyway) | agent (owner delegated) |
| 2026-11-22 | T33, T35, T47b, phase 1 | Language contract shapes the plan text left open: `CustomEditorContribution` carries an `EditorId` and a localization key (the editor factory is registered by the application under that id, Layer A has no UI types); `ScriptLanguageAssets` names files through `ScriptResourceFile` (area plus relative path); `ScriptLanguageOptionsResult` is Success(options) or Failure(issues) with invariant-English issues; `CatalogSource` is (source id, data folder, optional language); `ILanguageFeatureSet` uses default interface members so a language fills only its slots, and has 32 slots (the 29 of `SampleLanguageFeatures`, workspace diagnostics, workspace symbols, document synchronization); `ScriptEngineProfileMatcher` holds first-match, trigger and required-file matching; `IScriptResourceLocator` is area based (Resources, Configs, Tools=`TIDE`) | agent (owner delegated) |
| 2026-11-22 | T23, phase 1 | `TombLib.Scripting.UI` keeps its `DarkUI.WPF`, `TombLib` and `TombLib.WPF` references: the plan expected them to be unused, but `TextDiagnosticsView.xaml` uses `SpacedStack`, `ConfigurationBase` uses `XmlUtils` and `TextEditorContextMenuFactory` uses `Localizer`; the project is legacy and deleted in phase 5, so no rewrite. `UseWindowsForms` and the `DarkUI` reference were unused and are removed | agent (owner delegated) |
| 2026-11-22 | T23, 2.1, phase 1 | Lua TextMate code (`LuaTextMateSyntaxHighlighting`, `LuaBuiltInTextMateThemeDefaults`, `LuaFallbackHighlightingLoader`) stays in `TombLib.Scripting.UI` until that project is deleted: the plan allows it, and moving it into the Lua project would have to be undone in phase 2 when that project loses WPF | agent (owner delegated) |
| 2026-11-22 | phase 1 | Type renames use the language prefixes `ClassicScript`, `GameFlow`, `Trx` (the plan's `TrxDiagnosticsProvider` spelling; the older `TRX*` types such as `TRXEditor` keep their names until phase 2 touches them); `ObjectType` collided in ClassicScript and GameFlow too and was renamed with the listed types; `ScriptReplacer` became `ClassicScriptReplacer`, `GameFlowScriptReplacer`, `TrxScriptReplacer` | agent (owner delegated) |
| 2026-11-22 | 2.1, T23, phase 1 | Architecture tests live in `Tests/TombLib.Scripting.Tests/Architecture` (non-STA); the old `Scripting*` tests that froze the legacy layering (languages reference `TombLib.Scripting.UI`, editor projects reference `CodeKit.Editor`) are removed and the rules that still hold are kept. Finding for phase 2: the language libraries also reference NLog, NCalc and `Nickelony.Toolkit.ColorSpaces`, which section 2.1 does not list; phase 2 either removes them (NLog goes behind the `ILogger` bridge, T42) or adds them to the list | agent (owner delegated) |
| 2026-11-22 | Phase 1, 7.1 | Phase 1 closed: the exit criteria are met (Debug and Release x64 build with 0 errors; tests 565 + 545 (+29 phase-tagged ignores) / 424 / 7 / 13 pass; the old studio opens a TRNG and a TEN project in Debug and Release and closes cleanly). Found: the shared Debug output can keep old `NLog.dll` and `System.IO.Pipelines.dll` after incremental builds (section 7.1) | agent (owner delegated) |
| 2026-11-22 | 2.1, phase 2 | Owner: any `Nickelony.*` library may be used where it benefits the code (UI-free ones in Layer A, listed and tested when first referenced). Phase 1 dependency findings settled: NLog leaves the language libraries (ILogger), NCalc stays in ClassicScript until T48 stage B, ColorSpaces leaves with the regex highlighting (D2) | owner |
| 2026-11-22 | S1, T35, T47b, 2.2, phase 1 | Phase 1 review S1: the 32 default-interface-member slots of `ILanguageFeatureSet` become a sealed record `LanguageFeatures` (init-only nullable provider properties, static `None`, `with` composition) and `ILanguageFeatureSet : IAsyncDisposable { LanguageFeatures Features { get; } }` with a sealed `LanguageFeatureSet` that owns and disposes the backends its language created. Reason: a misspelled or mistyped property in an implementing class compiled silently and the feature disappeared; an object initializer catches that at compile time, a record is what the CodeKit sample itself uses, and `with` is how the sample composes a set from a server provider | agent (owner delegated) |
| 2026-11-22 | S2, T47b, 2.1, 2.2, phase 1 | Phase 1 review S2: `LanguageFeatures` gets the five server contracts of `ILanguageServerFeatureProvider` that had no slot, `IFileOperationTarget`, `IWorkspaceFolderTarget` (both `Nickelony.Lsp.Provider.Abstractions`), `IWillSaveTarget`, `IFeatureRefreshSource` and `IColorPresentationProvider` (`CodeKit.LanguageFeatures`), as `FileOperations`, `WorkspaceFolders`, `WillSave`, `FeatureRefresh` and `ColorPresentations` (37 slots); the core references `Lsp.Provider.Abstractions`. Reason: the Lua module only supplies the server path and observes state, so the generic host had no typed handle to rename and delete updates, folder changes, will-save edits, server-requested refresh or the colour picker, and a type test on one designated object would hide the dependency. The capabilities, readiness and range-token siblings stay out: only the code that owns the provider needs them. A test asserts that every contract the server provider implements is a slot or on that short list | agent (owner delegated) |
| 2026-11-22 | S3, T46, 2.1, phase 1 | Phase 1 review S3: `ProjectStateFolder` has one rule. `IsExcludedRelativePath(relativePath)` takes a path below the project root (rooted input throws `ArgumentException`) and `IsInStateFolder(path, projectRoot)` takes an absolute path and applies the same rule to the part below the root; any `.tide` segment, nested ones included, excludes; names compare `OrdinalIgnoreCase` on every platform (T46 wording kept, no `LocalPathComparisonPolicy` parameter); the ambiguous one-argument absolute overload is dropped and `IsStateFolderName` is now `IsName`. Reason: the two overloads disagreed on `Scripts\.tide`, and the absolute one excluded every file of a project stored under a folder named `.tide` because ancestors above the root were scanned; one rule is what the explorer, search and the watcher all need, and the archive travels between platforms so the platform case policy was the wrong comparison | agent (owner delegated) |
| 2026-11-22 | S6, T33, phase 1 | Phase 1 review S6: `ScriptLanguageId` becomes a sealed record class (get-only validated `Value`, ordinal equality, `ToString` is the text) instead of a record struct. Reason: `default(ScriptLanguageId)` had a null `Value` and compared equal across uses, and a null-returning `Value` hid the problem from the nullable annotations; a reference type has no such value (a missing id is `null`, which the annotations track), call sites are unchanged (`new("lua")`) and `ScriptLanguageId?` stays a plain nullable reference. The JSON converter comes with the profile reader in phase 2 | agent (owner delegated) |
| 2026-11-22 | S7, T35, phase 1 | Phase 1 review S7: `ScriptLanguageOptionsResult.Failure([])` throws `ArgumentException` (it read as a success with a null `Options`), `Succeeded` is `Options is not null` and carries `[MemberNotNullWhen(true, nameof(Options))]`, so callers need no null check after testing it. Reason: the doc already said a failure needs at least one issue, and the two states are now mutually exclusive by construction | agent (owner delegated) |
| 2026-11-22 | Review nit (ids), T33, T34, 2.2, phase 1 | Phase 1 review nit on mixed id types: the profile, builder, integration and catalog-source ids become sealed record classes (`ScriptEngineProfileId`, `ScriptBuilderId`, `ScriptIntegrationId`, `CatalogSourceId`) like `ScriptLanguageId`, instead of bare strings next to one struct. Reason: all five ids flow through registries and profiles, where passing a builder id for an integration id is exactly the mistake a type catches, one shape (validated get-only `Value`, no usable default) is easier to learn than two, and the one JSON converter that phase 2 needs for the profile reader covers all of them; plain strings would have meant dropping the typed language id that S6 just fixed | agent (owner delegated) |
| 2026-11-22 | S5, T18, T33, T48, 2.2, phase 1 | Phase 1 review S5: `CatalogSource` becomes `(CatalogSourceId SourceId, ScriptLanguageId? Language = null, JsonElement? Options = null)`; the required `DataFolder` is gone. A reader that loads files names its folder in `Options` (a `dataFolder` option below the Resources area, validated by the reader like language options); the TRNG source over the `TRNGScriptCompiler.LanguageService` reference catalog (T48) has no options. Reason: T48 gives the TRNG catalog no data folder, so a required folder would have forced a fake value; reader-owned options follow the pattern that `LanguageBinding.Options` already sets and keep the profile record free of per-reader fields | agent (owner delegated) |
| 2026-11-22 | S4, T17, T33, 2.2, phase 1 | Phase 1 review S4: binding identity is `BindingKey` (readonly record struct: `ScriptLanguageId` plus the normalized relative root, root compared `OrdinalIgnoreCase`; `LanguageBinding.Key`), because record equality of `LanguageBinding` compares the glob lists by reference. `BindingRoot` is the one helper for the root (relative, slashes, no `.` segments; full path through `LocalPath.Normalize`) used by `ScriptWorkspace.GetBindingRoot` and `ScriptEngineProfileMatcher`, which used `Path.GetFullPath` and `LocalPath.Normalize` separately. A rooted `RootFolder` or one with `..` throws `ArgumentException` there and in `BindingKey.Create`; the phase 2 profile reader reports it as an issue. Reason: phases 5 and 6 key feature sets and language servers per binding, and a root like `..` let a profile or a project override file point a language outside the script folder. A struct was kept as the owner proposed; a default key has no language and is documented as unusable, so keys are only made with `Create` | agent (owner delegated) |
| 2026-11-22 | Review nit (separators), T34, phase 1 | Phase 1 review nit: profile data accepts both separators on every platform. `ScriptEngineProfileMatcher` normalizes `RequiredFiles` with `Replace(backslash, slash)` instead of the platform separator, and `ScriptResourceFile.Resolve` splits on both separators and drops empty segments. Reason: the profiles are JSON files shared across platforms and hand-written on Windows, so a backslash must mean the same everywhere | agent (owner delegated) |
| 2026-11-22 | Review nit (build request), T33, D8, 2.2, phase 1 | Phase 1 review nit: `ScriptBuildRequest` drops the `Workspace` (builders are created per workspace, so a second copy could disagree) and gains an optional `SavedFilePath` for build on save (the file whose save triggered the build; `null` for a build the user ran). `ScriptProblem` keeps its optional string path for now: how a project-level problem (no file, no range) reaches CodeKit `ProblemEntry`, which needs a `DocumentUri` and a `Range`, is a phase 7 Problems decision, and the `DocumentUri` form is considered there | agent (owner delegated) |
| 2026-11-22 | Review nit (resource area), T33, phase 1 | Phase 1 review nit: `ScriptResourceArea.Tools` is renamed `Tide`. Reason: the member maps to the `TIDE` folder, which holds the templates and the TEN install data as well as the compilers and language servers, so "Tools" promised less than the folder has; the other members already carry their folder names (`Resources`, `Configs`) | agent (owner delegated) |
| 2026-11-22 | S11, 0, phase 1 | Phase 1 review S11: `Tests/TombLib.Scripting.Tests/.editorconfig` (tabs, CRLF, final newline, sorted usings) enforces the tab rule, because `TombLib/.editorconfig` does not cover the Tests folder; the nine moved space-indented files are converted to tabs, missing final newlines are added, the three redundant `#nullable enable` lines (the project enables nullable) and one unused `using` are removed and the usings are sorted. Formatting only, no test changed | agent (owner delegated) |
| 2026-11-22 | S8, 2.1, T32, T1, T23, phases 1, 2, 4, 5 and 6 | Phase 1 review S8: the architecture tests now read the project file and `project.assets.json` of every Layer A project (TargetFramework, UseWPF, UseWindowsForms, package and project references, resolved UI packages and the Windows desktop framework), "framework" is `Microsoft.NETCore.App` only, `LegacyProjects_AreTheOnlyExemptions` (it compared a constant with itself) is replaced by a test that every `TombLib/TombLib.Scripting*` project on disk is classified, per-language allowances replace the global list (NCalc and the TRNG compiler for ClassicScript, the language server client stack for Lua; a language references the core only, the engines project the core and the languages), the studio rules are syntax-aware (Roslyn tokens, with scanner tests) and target `TombIDE.ScriptingStudio.Next` until the rename, `LuaModule_ContainsNoEngineConstants` scans the studio `Languages/Lua` module only, and the test project drops its reference to `TombLib.Scripting.UI` for `MetadataLoadContext` loading through a `ReferenceOutputAssembly="false"` project reference so it can go back to `net8.0` in phase 2. Decision: the TEN helpers and the `Gameflow.lua` and `Strings.lua` writers stay language helpers in `TombLib.Scripting.Lua` (2.1, 2.2) rather than moving to `TombLib.Scripting.Engines`; T32 (no TEN constant in the Lua module) is about the studio module. The Engines and Workbench project references are added to the test project in phases 2 and 4 | agent (owner delegated) |
| 2026-11-22 | Phase 1 review S10, 0, 0.1, 2.1, phase 1 | Phase 1 review S10: plan text made consistent with the code after phase 1: the scope line and 0.1 no longer call `Tests/TombLib.Scripting.Tests` an empty shell outside the solution and the 0.1 test commands list it, 2.1 points the architecture tests to `Tests/TombLib.Scripting.Tests/Architecture`, the phase 1 exit arithmetic is corrected to 440 moved, 105 new and 8 deleted (1013 - 8 + 105 = 1110), the T46 case wording and the nested `.tide` rule match the code (S3), the stale ignore reason of the language package rule names the three settled dependency outcomes (S8), and the contradiction between the TEN helpers in `TombLib.Scripting.Lua` and the engine-agnostic Lua module test is resolved by scoping the test to the studio module (S8) | agent (owner delegated) |
| 2026-11-22 | S9, 7.1, 0 (build) | Phase 1 review S9 (owner delegated the shared output race): `NLogVersion` 5.5.0 and `MicrosoftExtensionsVersion` 9.0.9 are properties in `Directory.Build.props`, used by every project that references NLog (and `NLog.Extensions.Logging`) or `Microsoft.Extensions.*` (the hard-coded 9.0.9 in three project files is gone), `TombLib.csproj` references `System.IO.Pipelines` 8.0.0 directly (the highest version StreamJsonRpc and Nerdbank need, which lifts every project above TombLib), and the Lua, TRX and UI projects reference `Microsoft.Extensions.Logging.Abstractions` directly because the Lsp packages pulled 8.0.3 into them. Reason: all projects copy into one output folder, so a package resolved to two versions is a race (NLog 5.0.0 against 5.5.0 and Pipelines 6.0.3 against 8.0.0 broke the Tomb IDE after incremental builds); the new `SharedOutputPackageTests` guard found the Logging.Abstractions mismatch that the review had not listed. Verified: a clean Debug rebuild and builds of TombEditor, WadTool, SoundTool, TombLib and TombIDE alone in mixed order (with the DLLs deleted between them) leave NLog 5.5.0 and System.IO.Pipelines 8.0.0 in the output; Tomb Editor, WadTool and SoundTool start; a TRNG and a TEN project open in the old studio and close with exit code 0 | agent (owner delegated) |
| 2026-11-22 | Review candidate (build), 7.1 | Central Package Management with transitive pinning (`Directory.Packages.props`, `ManagePackageVersionsCentrally`, `CentralPackageTransitivePinningEnabled`) recorded as a later candidate to replace the version properties of S9, not done now; the `SharedOutputPackageTests` guard covers the same drift until then | agent (owner delegated) |
| 2026-11-22 | Section 0, 0.1, phase 0 | Preview.56 adopted (`Directory.Build.props`, `ExternalResources.md`; 0 errors in Debug and Release x64 with the plain commands and with `dotnet build`, all tests pass, old-studio smoke runs pass, no mechanical fixes needed). Changes since preview.54 that did not touch TombIDE code: `DocumentFileOperationMessages.NoReason` became `NoReasonFormat`, format records refuse wrong placeholders at assignment, and `DragOptions.ItemCountFormat` is validated. `Nickelony.Toolkit.Localization` is now a dependency of CodeKit.Editor, Documents.Views(.FileOperations), Toolkit.FileOperations, Toolkit.DragAndDrop and TreeList, so it resolves transitively in the Layer A projects and the studio. T3 still holds (it is not adopted: no code here references it, the studio keeps `ILocalizationService`); it is a UI-free Nickelony package (2.1, d2dee5858), so `SharedOutputPackageTests` and the Layer A architecture tests pass unchanged and the allowed list is not extended (like `AtomicFiles`, `TextDiff` and the other transitive Nickelony packages it is not listed because the rules check direct references and compiled references). NG_Scripter.NET pin moved from `412c795` to `87587f8`: Stanza now gates only NG_Scripter.NET's own builds, TombIDE builds never run its Stanza analyzers unless `StanzaRepoRoot` is set explicitly, and the environment variable must not be set in a shell that builds TombIDE (0.1) | agent (owner delegated) |
| 2026-11-22 | T23, 2.1, phase 2 | ClassicScript split: the AvalonEdit editor, its configuration and color schemes, the completion session coordinator, the editor-driven writers, the section renderer and the icons moved into `TombLib.Scripting.UI` under the new namespace `TombLib.Scripting.UI.ClassicScript` (callers got the new using; the UI project now references ClassicScript). Choices: the namespace follows the assembly instead of keeping `TombLib.Scripting.ClassicScript` for types in another assembly; `ClassicScriptConfigurationDefaults` stays in the language library because the neutral `ClassicScriptDocumentFormatter` takes its defaults from it; `ClassicScriptCompletionKinds` became public (the moved icon provider needs it); the language library grants `InternalsVisibleTo("TombLib.Scripting.UI")` for the mnemonic snapshot version and regex that the legacy highlighting reads (removed with the project, T23); NLog left the library: loaders, services and `NGCompiler` take an optional `ILogger` (null logs nothing, the DI services take `ILogger<T>`); `ClassicScriptResourcePaths` resolves through `ScriptResourceLocator` instead of the UI `ScriptingResourcePaths`. The 6 color scheme tests moved back to `TombLib.Tests` because they need the UI project | agent (owner delegated) |
| 2026-11-22 | T33, 2.2, phase 2 | ClassicScript writers: `ClassicScriptScriptWriter` (append level block, add plugin entry, rename level) and `ClassicScriptLanguageFileWriter` (add level name, add NG string, rename string) take a `DocumentUri` and an `ITextSnapshot` and return a `WorkspaceEdit?` (`null` = nothing to change); the shared `SnapshotEdits` in `TombLib.Scripting` builds the edits (insert at an offset, replace the first matching line, wrap in a workspace edit). The editor-driven `ClassicScriptReplacer`, `ClassicScriptLanguageStringWriter` and `ClassicScriptEditor.TryAddNewPluginEntry` are deleted; the old studio applies the new edits through `TextWorkspaceEditApplier` (`EditorWorkspaceEdits`, mechanical fix, T23) and keeps the old scrolling. Behaviour kept on purpose: the editor-driven check "is this NG string already defined" stopped one line short of the end of the file (so a string on the last line is not found and can be added twice); it is ported as it was and noted in the code, to be fixed with the integration in phase 6. One deliberate robustness change: the NG string is matched literally (`Regex.Escape`), where the old code put it into a pattern unescaped and failed on strings with regex characters. The editor-level undo and dirty-flag tests of the plugin entry became two applier tests in `TombLib.Tests` | agent (owner delegated) |
| 2026-11-22 | 2.7, T13, phase 2 | The options builder needs the plugins folder, which `ScriptWorkspace` did not carry although the 2.7 table lists it: `ScriptWorkspace` gets the init property `PluginsFolder` (`null` = the compiler default), set by the host adapter from `PluginsDirectoryPath`. Main language: the compiler warns on every run when none is selected, and the old studio always took `English.dat`, so the builder selects `English` when the script folder holds `English.txt` and leaves it to the compiler otherwise; `ClassicScriptOptions.MainLanguage` overrides it. The shared `ScriptEncodings.Windows1252` (code page provider registered once) joins `TombLib.Scripting.IO` for the encoding items | agent (owner delegated) |
| 2026-11-22 | D14, T13, phase 2 | `Tr4ScriptBuilder` decides success by the compiler run itself: `TR4Compiler.Run` deletes the staging `Script.dat` before the run and reports whether the DOS compiler wrote a new one (no timestamps, so a `Script.dat` of an earlier build can never count; Phase 2 review #2), because the DOS `script.exe` log has no machine-readable verdict (the old studio only showed the log) and D14 keeps TR4 minimal; the log lines are passed through unparsed | agent (owner delegated) |
| 2026-11-22 | T13, T47c, T48, phase 2 | `NgScripterDiagnosticsSource` keeps the project-level entries (no file or no line, and the stopped note) in its own `ProjectProblems` list instead of squeezing them into the per-document map: CodeKit `Diagnostic` needs a document and an offset range, so a project entry would have needed a fake document and would have drawn a squiggle. The Problems pane (phase 7) merges the list with the per-document sources. The "analysis stopped" note uses the heuristic "failed with exactly one located error" until the stage A language service reports the state itself (upstream need) | agent (owner delegated) |
| 2026-11-22 | T35, T48, 2.2, phase 2 | `ClassicScriptLanguage` choices: the language builds its services itself (line, command, syntax, mnemonic catalogs, the providers) from the binding context and logs through the binding logger; the application supplies what only it has through `ClassicScriptLanguageHost(IUiDispatcher, GetOpenBuffers)`, because the project-wide TRNG diagnostics need the dispatcher and the open buffers, which `LanguageBindingContext` has not (the document snapshot source cannot list the open buffers). Without a host the `trng` dialect has no diagnostics slot; the `tr4` dialect gets the regex provider as `Diagnostics`, the TRNG source goes in `DiagnosticsSource` and `WorkspaceDiagnostics`. `LanguageBindingContext` gets the init property `PluginsFolder` like `ScriptWorkspace`. `NgScripterDiagnosticsSource.DisposeAsync` marshals to its dispatcher thread, because the feature set is disposed from wherever the workspace closes. Options: `dialect`, `constantsFile`, `mainLanguage` (unknown names and wrong values are issues). Assets name `Configs/Languages/ClassicScript/{language-configuration.json,classicscript.tmLanguage.json}`, the files the stage A language service delivers; the string table editor id is `classicScript.stringTable` with the localization key `ClassicScriptLanguage.StringTableEditor` (added to `TombIDE.json`) | agent (owner delegated) |
| 2026-11-22 | T23, 2.1, phase 2 | TRX split: the editor, configuration, language services composition, completion icons and session coordinator, highlighting, color scheme provider, the editor-driven `TrxScriptReplacer`, the color scheme files and the icons moved to `TombLib.Scripting.UI` under `TombLib.Scripting.UI.TRX` (same choices as ClassicScript); `EditorCompletionTriggerHelper` (pure, used by the ClassicScript, GameFlow and TRX providers) moved to `TombLib.Scripting.Completion` in the core; the AvalonEdit-based `TextAnalysisService` became `TrxTextAnalyzer` over `ITextSnapshot` (the UI coordinator wraps its document); the schema, completion and hover services take an optional `ILogger`; `TRXResourcePaths` resolves through `ScriptResourceLocator` (with an overload for a given locator). Fix of an item 1 slip found here: the completion icons are WPF resources of `TombLib.Scripting.UI`, but the ClassicScript pack URIs still named the language assembly, which made the first completion window throw a `TypeInitializationException`; both icon providers now use the UI assembly and a new STA test asks for every icon (the pack scheme is only registered once `Application` is touched) | agent (owner delegated) |
| 2026-11-22 | T33, T35, 2.2, phase 2 | `TrxLanguage` choices: the removed-keyword diagnostics depend on the engine version, which is engine data, so it is the binding option `engineVersion` (a version string; `TrxOptions.EngineVersion`) and a binding without it has no diagnostics (the old studio always had a version); the folding provider is CodeKit `StructuralFoldingRangeProvider` configured for JSON5 (braces and brackets, `//` and `/* */` comments, double and single quoted strings, no indentation folds) behind `TrxFoldingRangeProvider`; the schema is read through the locator of the binding; the grammar and language configuration are named under `Configs/Languages/TRX` with a TODO for the phase 3 highlighting item. The old outline provider stays a content-node provider (the TRX document symbols slot is not part of phase 2) | agent (owner delegated) |
| 2026-11-22 | T23, T33, phase 2 | GameFlow split and clone removal: the GameFlow editor, configuration, services composition, completion session coordinator, highlighting, color scheme provider and files moved to `TombLib.Scripting.UI.GameFlowScript`; the clone code was the pair of editor-driven rename classes (`GameFlowScriptReplacer`, `TrxScriptReplacer`, plus the unused `GameFlowLanguageStringWriter`), which are deleted in favour of `GameFlowScriptWriter` and `TrxScriptWriter` (snapshot to `WorkspaceEdit`, like the ClassicScript writers) over the shared `SnapshotEdits.RenameFirstMatchingLine` of the core; the current studio applies them through `EditorWorkspaceEdits`. The other near-clones (line and document services, editor configurations) differ in syntax rules and are not the same behaviour, so they stay apart; the editor configurations die with the UI project (T23) | agent (owner delegated) |
| 2026-11-22 | T33, 2.7, phase 2 | `GameFlowBuilder` choices: `ScriptWorkspace` gets the init property `EngineExecutable` (the engine executable of the 2.7 contract table, `null` when there is none), because the TR3 version gate reads the product version of the executable and Layer A has no project model; the product version is read from the numeric parts of `FileVersionInfo` (`ProductMajorPart`, `ProductMinorPart`, `ProductBuildPart` and `ProductPrivatePart` when any is not zero, so a resource string such as `2, 0, 0, 0` does not matter; Phase 2 review #7), a partial version is padded with zeros, so `2.0` counts as `2.0.0.0` (the old code compared the raw `Version` string, where `2.0` is below `2.0.0.0`; owner question in phase 11: the real strings), an executable without a product version is `0.0` as before (classic compiler), and a product version string that cannot be read is a failed build with its message and a logged warning, as in the old studio, which threw and showed a message box; the compiler window pauses only when the host asks for it: `ScriptBuilderRegistry` takes a `Func<bool>` and reads it each time it creates a GameFlow builder (default off), where the old studio tied the pause to "show compiler logs after build" and read it live (Phase 2 review #8); the result texts are the old ones ("Script compiled successfully!", "ERROR: Couldn't compile script.") | agent (owner delegated) |
| 2026-11-22 | T47a, T13, phase 2 | Compile copy encoding choices: the shared pieces are in `TombLib.Scripting.IO` (`ScriptTextFile.Read` over `Nickelony.Toolkit.TextFiles.TextFileCodec` with the candidates UTF-8 then Windows-1252, `ScriptTextFile.EncodeWindows1252`, `ScriptEncodingException`; the core references `Nickelony.Toolkit.TextFiles`, which the Layer A list allows); the original text is checked before the formatter runs, so the reported line and position name the file as the user sees it (the formatter only changes spacing); a failed copy writes no target file; the NG Center include merge (`NewInclude`) now reads and writes the staged copies as Windows-1252, because it read them as UTF-8, which corrupted every accent of a merged script (a latent bug that the transcoding copy used to hide only for UTF-8 sources); the two external builders turn the exception into one error problem at the character instead of a message box; the public static `NGCompiler.Compile` and `TR4Compiler.Compile` of the current studio throw it like any copy failure, so the current studio now shows a message for a bad character instead of writing `?` | agent (owner delegated) |
| 2026-11-22 | T47e, 2.2, phase 2 | GameFlow features, interpreted: the plan says "diagnostics provider (unknown keywords, bad level references)" without a rule list, and the GameFlow keywords of a newer engine are not all in the definition catalog, so: an unknown keyword (a line that starts with `KEYWORD:`, matched ignoring case against the sections, properties, special properties and constants of the catalog; constants count because `KEY1:` is a statement) is a warning; the block sections (`OPTIONS`, `TITLE`, `FRONTEND`, `GYM`, `LEVEL`, `SEQUENCE`, `DEMOLEVEL`) must end with `END:` (`END:` without a section, a section that starts inside another and one that is open at the end of the file are errors; the `*_STRINGS` sections are not blocks); a "bad level reference" is a level name that the language file and the automation could not use: a `LEVEL:` without a name (error) or with the name of an earlier level (warning). No rule depends on game behaviour (for example the numbering of `SINGLELEVEL`), because that fact is the owner's; the folding provider folds a block section from its header to the line before `END:`; `GameFlowLanguage` has no options (any option is an issue), no custom editors and, like the others, names its grammar assets under `Configs/Languages/GameFlow` with a TODO for phase 3 | agent (owner delegated) |
| 2026-11-22 | T23, T32, phase 2 | Lua split: everything that needs WPF, AvalonEdit or the legacy editor framework moved to `TombLib.Scripting.UI` under `TombLib.Scripting.UI.Lua` (`LuaEditor` and its partials, `LuaEditorConfiguration`, `LuaEditorInteractionRules`, the hover, definition navigation and signature help controllers, the semantic token style resolver, the auto-indentation strategy, the completion icon factory, the theme classes `LuaTheme`, `LuaThemeProvider`, `LuaThemeRepository`, `LuaThemeBrushSet`, `LuaEditorColorPalette`, `LuaBuiltInThemes`, `LuaConfigurationDefaults`, and the `Configs` folder with the grammar, color scheme and theme files); `TombLib.Scripting.Lua` keeps what has no UI in it: `LuaLineParser` (now public with its state types, because the continuation overloads are what the writers need), the indentation policy of CodeKit (`LuaIndentationStrategy`, internal, visible to the UI project), `LuaSemanticTokenKinds`, `LuaDocumentSymbolsProvider` (which built its document URI through the editor base class; it now uses `DocumentUri.FromLocalPath` of the full path, the same value) and the two Tomb Engine document services. It is `net8.0` and references the core. `TombEngineLanguageScriptService.InsertLanguageScript` takes a `DocumentUri` and an `ITextSnapshot` and returns a `LanguageScriptInsertion` (the `WorkspaceEdit` and the one-based line of the new entry, which the old studio still uses to select and scroll); the closing-brace comma and the new entry become one insert when they are at the same offset, so the edit does not depend on the order of two inserts at one position. `TombEngineLevelScriptService` was already snapshot-based. The old studio applies the edit through `EditorWorkspaceEdits`. Two tests that needed the UI project only because the Lua project used to reference it (`LuaThemeConfigurationTests`, `GameFlowColorSchemeTests`) moved to `TombLib.Tests` | agent (owner delegated) |
| 2026-11-22 | T32, T35, T47b, T47c, phase 2 | `LuaLanguage` hands the language server provider of the binding to every slot that takes one (36 of the 37 slots; the request-driven `Diagnostics` slot stays empty because a language server publishes its diagnostics) and owns it through `LanguageFeatureSet`. The checklist item asked for public LSP-backed adapters to replace the private nested classes of `LuaEditor*.cs`; none is needed: `LanguageServerFeatureProvider` already implements the CodeKit provider contracts, including `ICompletionTriggerCharacters` (the server names the characters), so an adapter would only forward. The nested classes of the old editor gate requests on the editor state (session generation, document version, popups), belong to that editor and go with it (T23). `LuaServerSetup` (UI-free, in `TombLib.Scripting.Lua.Server`) creates the profile with default `LuaLanguageServerOptions` (no library folders, runtime version or suppressed diagnostics: T32, the `.luarc.json` of the project configures the server), the provider options (`ReportWorkspaceDiagnostics`, T47c) and the provider with the binding root as its one workspace folder; the executable path comes from the resource locator (`TIDE/LuaLS/bin/lua-language-server.exe`, `null` when it is not installed, which leaves the features unavailable and is not an error). `LuaLanguage` has no options (`LuaOptions`; an option in the binding is an issue that names `.luarc.json`) and an internal constructor that takes the provider factory, which the tests use to supply a fake provider. The grammar asset points at the file the current studio already loads (`Configs/TextEditors/Grammars/Lua`); the language configuration file waits for phase 3 like the other languages | agent (owner delegated) |
| 2026-11-22 | T23, phase 2 | `TombEngineFunctionNameExtractor` (UI-free, `TombLib.Scripting.Lua.Documents`) is the replacement for `ScriptingUtils.GetAllFunctionNames`; it reads snapshots through a delegate (or from disk) and keeps the old results for the normal scripts: `LevelFuncs.Name = ...` lines (dotted names such as `Engine.Node.Name` included), names in order of appearance and listed once, `__` names not listed, the files of `require` read at the line of the require, relative to the including file. Deliberate differences, all of them fixes: the engine callbacks are matched by the declared name instead of as a substring of the line (the old rule dropped `LevelFuncs.OnEndBoss` because it contains `OnEnd`, and a line such as a require of a module named `OnStartup`); `function LevelFuncs.Name(...)` declarations are listed too; comments are removed with `LuaLineParser` (so a `--` inside a string or a long comment or long string block is handled; the old code cut one character too much before a trailing comment); `require "a.b"` and single quotes work; circular includes end through a visited set instead of a depth counter that also counted sibling requires; an unreadable file contributes nothing, as before. Tomb Editor is not changed (phase 11) | agent (owner delegated) |
| 2026-11-22 | T34, phase 2 | `TombLib.Scripting.Engines` (net8.0, UI-free, tabs; references the core and the four language libraries; in the solution and referenced by `TombLib.Scripting.Tests`). The six profiles are JSON files embedded in the assembly (`Profiles/<id>.json`; the id of a profile is the name of its file) and `Schemas/engine-profile.schema.json` documents the format (JSON Schema draft 7, for editors); there is no schema validator package in Layer A, so `ScriptEngineProfileReader` enforces the same rules in code and a test keeps the profiles and the schema consistent. The reader deserializes into private file records with the one `ScriptIdJsonConverterFactory` (all five id record classes) and then validates: a syntax or type error ends the read with one issue (path from the `JsonException`), semantic problems are all reported together with a path such as `languages[1].rootFolder`; a profile with any issue yields no profile. Checked: id, at least one language, language ids against the languages given to the reader, root folders through `BindingRoot.Normalize` (rooted or `..`), at least one include glob, empty globs, the options through `ParseOptions` of the language (issue paths `languages[i].options.<name>`), duplicate binding keys, builder ids against the builders given, duplicate builders, required files (rooted or `..`), catalog languages. Not checked yet: catalog source ids and the integration id, because their registries come with the catalog and the integrations (phase 6). Comments and trailing commas are accepted in profile files. `ScriptBuilderRegistry` creates the five built-in builders (`ngScripter`, `ngCenter`, `tr4Script` through `ClassicScriptBuilderFactory`, `gameFlow2` and `gameFlow3` through `GameFlowBuilder`); the options of the TRNG builder come from the first ClassicScript binding of the workspace profile | agent (owner delegated) |
| 2026-11-22 | T26, T33, T34, phase 2 | Content of the six bundled profiles, read from the presets and the old studio: TR4 and TRNG bind ClassicScript at the script folder with `**/*.txt` and the dialect option (`tr4`, `trng`), required files `Script.txt` and `English.txt`; TR4 builds with `tr4Script`, TRNG with `ngScripter` and its triggers are `**/*.txt` (build on save of any script file, includes and language files); TR2 and TR3 bind GameFlow with `*.txt` (a glob without a slash matches at any depth, so the example files under `CODE EXAMPLES` of those presets are GameFlow files, as with the old file filter), build with `gameFlow2` and `gameFlow3` without triggers (no build on save for an external compiler), required files as for ClassicScript; TRX binds TRX (`**/*.json5`) and Lua (`**/*.lua`) at the same root, always both (T26), without builders, and without required files because the main script path (`gameflow.json5` sits in a folder per game) comes from the host contract; TEN binds Lua (`**/*.lua`, excluding `Engine/**`, the bundled scripts) with the required files `Gameflow.lua` and `Strings.lua` and no builder. Left out on purpose: `catalogs` (the catalog sources wait for the NG_Scripter.NET stage A reference data and the catalog component) and `integration` (the integrations are phase 6; the six files gain the id there) | agent (owner delegated) |
| 2026-11-22 | T23, phase 2 | `TombLib.Scripting.Tests` is plain `net8.0` now. The `ReferenceOutputAssembly="false"` reference to `TombLib.Scripting.UI` is not enough on its own: MSBuild still checks the target framework of the referenced project, so the reference also sets `SkipGetTargetFrameworkProperties="true"` (it only builds the legacy editor framework before the tests; the architecture tests read it as metadata). Under the plain net8.0 test host `WindowsBase` is part of the trusted platform assemblies (the shared runtime ships a facade of that name), so `ScriptingAssemblies.IsFramework` removes it explicitly: the name belongs to WPF and stays forbidden in Layer A. Moved from `TombLib.Tests` (STA, `net8.0-windows`) to `TombLib.Scripting.Tests`: the tests that need no editor: `ClassicScriptStringTableSerializerTests`, `EditorCompletionTriggerHelperTests`, `LuaCompletionItemTests`, `TombEngineLevelScriptServiceTests`, and the two CodeKit contract tests `TextRequestValidationTests` and `TextRangeTests` (40 tests). What stays in `TombLib.Tests` needs AvalonEdit, WPF or the UI project (editors, completion windows and session coordinators, highlighting, color schemes, themes, tooltips, path layout and color parsing of the UI project) | agent (owner delegated) |
| 2026-11-22 | Phase 2, 7.1 | Phase 2, TombIDE side, closed: the exit criteria are met (Debug and Release x64 rebuild with 0 errors; tests TombLib.Tests 526, TombLib.Scripting.Tests 1045 (+9 ignored rules of phases 4 to 6) / TombEditor.Tests 424 / WadTool.Tests 7 / SoundTool.Tests 13 pass in both configurations; the old studio opens a TRNG and a TEN project in Debug and Release and exits cleanly). Open on purpose, waiting for the NG_Scripter.NET stage A agents and the adapter agent: the three stage A items, the ClassicScript catalog sources, the folding, symbol and semantic token adapters, the `#INCLUDE` link adapter, the stage A half of the regex provider item and the consistency tests move | agent (owner delegated) |
| 2026-11-22 | Phase 2 review (d74777236..07f789128), T13, T33, T47a, T48, 0.1, 2.2, phases 2, 6 and 11 | Phase 2 review (TombIDE side, `d74777236..07f789128`, 29 commits where the review counted 28), 16 findings. Fixed in code: (1) the `--blame` `Sequence_*.xml` with local paths is removed and `**/TestResults/` is ignored (the owner's tracked `.trx` files and the history stay); (2) `TR4Compiler.Run` deletes the staging `Script.dat` first and reports whether the run wrote one, so `Tr4ScriptBuilder` no longer uses a timestamp window (tests: a failed rebuild right after a good build, and success); (3) the copy into the program-wide TR4 folder is inside the `try`, so an encoding failure leaves only the two executables there and is still reported with file, line and character (test); (4) `NgCenterBuilder` adds a fallback error problem when the verdict fails and no problem was parsed, the line matching is unchanged because the real log format is unconfirmed (3 tests); (5) the TRNG diagnostics settle for 200 ms (`NgScripterDiagnosticsSource.DefaultSourceOptions`, XML docs fixed, test); (6) `TODO(phase 2, "<item>", T48 stage A)` markers at the catalog check of the profile reader, `CreateStoppedNote` and the three JSON catalog services; (7) the TR3 gate reads the numeric parts of `FileVersionInfo` and keeps the old failure for an unreadable version string, with tests, plus an owner question in phase 11 (the real `ProductVersion` strings); (8) the GameFlow pause is a `Func<bool>` read when the registry creates a builder, and the TRX `engineVersion` injection is an unticked sub-item of the phase 6 TRX + Lua profile item; (9) empty constructor bodies are `{ }`; (10) the two moved test files use tabs; (11) `ScriptWorkspace.GetBindingRoot(ScriptLanguageId)` is the one binding-root lookup, so the TR4 and NG Center builders no longer depend on `NgScripterOptionsBuilder` (the duplicated cached Windows-1252 snapshot read of `NgScripterBuilder` and `NgScripterDiagnosticsSource` is left as it is, since both are rewritten with the stage A adapters); (12) the NG string last-line quirk has `TODO(phase 6, ...)` and a pinning test; (13) `RenameFirstMatchingLine` refuses an empty old name again; (14) the four unreferenced ClassicScript SVGs, the TRX designer `SubType` and the `UI/GameFlow` folder name (now `GameFlowScript`) are cleaned up. No code change: (15) the superseded-run project problems got a note on the stage A adapter item; (16) the Lua `require` resolution is an owner question in phase 11. Verified after the fixes: Debug and Release x64 rebuild with 0 errors, `TombLib.Tests` 526, `TombLib.Scripting.Tests` 1067 (+9 ignored; 22 more than at the exit), `TombEditor.Tests` 424, `WadTool.Tests` 7 and `SoundTool.Tests` 13 pass in both, the TRNG and TEN smoke runs pass in both (so the Release claim of the exit note is confirmed). The commit attribution of the 29 phase 2 commits says Opus although Sonnet wrote them; left as it is | agent (owner delegated) |
| 2026-11-22 | 0.1, T48 | NG_Scripter.NET pin moves to `e7443fc` (T48 stage A fast-forwarded into `develop` after an Opus review, 20 findings, and a spot check of the fix wave, 8 findings, all recorded in its `REVIEW_FINDINGS.md`). Diagnostic codes (TRNG0000-TRNG9xxx) are frozen from this commit: new codes only, never renumbered. Nickelony packages move to `1.0.0-preview.57` (renamed `CompositeFormatValidation.RequireWithSamples`, not used by TombIDE) | agent (owner delegated) |
| 2026-11-22 | T48, T21, T31, T47e, 2.2, phase 2 | ClassicScript adapters over the language service, choices: (1) one `ClassicScriptProjectContext` for each binding (language service of the dialect, the reference source, the project files, one parse for each text version of each document); the project files are read at first use and after open, save or rename, or when an edit changes the `#INCLUDE` or `File=` lines, never for another edit, because the read opens every file; a file the project does not reach is read as a script (a file that opens with a string section, as a language file), so a draft that no `#INCLUDE` names yet keeps its folding, outline, links and tokens, as the Content Explorer of the WinForms studio outlined any open file (Phase 2 adapters review #2); the unsaved texts come from what the editor host reports to the synchronization target (`ClassicScriptOpenBuffers`), never from the application thread, so no lock is held across a dispatcher call (the first design asked the host on the dispatcher under a lock and deadlocked, Phase 2 adapters review #1); a save, `NotifyFilesChanged` (`IClassicScriptProjectNotifications`, for the phase 5 file watcher) or an edit of the include or language lines reads the files and the environment again, and when the set of files or the environment differs the tokens of every open document are computed again and published where they changed (#3); (2) the semantic token source is also the `IDocumentSynchronizationTarget` (the host reports texts to it, the tokens are computed on a pool thread and only the newest report of a document publishes), and it publishes no number or text tokens, because the grammar colours them and a semantic token would repaint the `$` numbers in a colour the converted themes do not set; (3) the scope table: `.classicscript` last, constants, plugin constants, slots, statics and defines share `constant.language.mnemonic`, unknown names, commands and sections go under `invalid.illegal`, a token that the dialect lacks (an NG command of TR4) under `invalid.deprecated`; (4) outline kinds Section, Level as Module, Include as File, Define as Constant, and `ClassicScriptOutlineGroups` arranges them in the four groups of T21 (empty groups left out); (5) a link to an include that does not exist is still given, pointing beside the including file with the tooltip "(file not found)", as the links of a Visual Studio Code language service are, so the editor host reports a failed open and nothing hides the include from Ctrl+click; (6) TR4 gets the same adapters (the language service marks the NG commands, drops the includes and the include folds); (7) the grammar is not wired here: the assets and the TODO name `ClassicScriptGrammar`, and the editor host copies them in phase 3 | agent (owner delegated) |
| 2026-11-22 | T48, 2.2, phase 2 | ClassicScript regex providers over the stage A data, choices: the public API of the catalog services stays, so the 1000 tests and the current studio keep working, and their data comes from `ClassicScriptReferenceSource` (one `ClassicScriptEnvironmentCache` for a binding, checked at most every 250 ms and forced by `Refresh` and `Reload`); a service built without a source uses the default source (constants file next to the application, plugin scripts of the internal NG Center folder, `Reload(dir)` as before); the mnemonic values and hexadecimal forms are read from the Script Catalog rows, not formatted again; the syntax text keeps the `[Section] Command= arguments` form (`[Any]` when the reference gives a directive no section) because the providers parse it; the plugin constants of a binding come from its plugin folder (the folder the compiler reads) instead of the NG Center folder, so a project without synchronized plugin scripts still gets its constants; TR4 keeps the full mnemonic list (parity). Visible changes: the 15 added constants, `GTD_IGNORE_HEIGHT` and `MPS_DISABLE` as `$40000000`, `CryptPersonalKey=` completes, `FMV=` is one classic command, `TRUE` and `FALSE` are no longer completed as constants, 28 constant descriptions read slightly differently, the completion order of the command lists is the dataset order (alphabetical, directives first among the new commands), and the Reference Browser of the current studio shows the section rows in its old command list | agent (owner delegated) |
| 2026-11-22 | T48, T18, T33, phase 2 | The ClassicScript Script Catalog source: the typed catalog model lives in `TombLib.Scripting.Catalogs` (core) because the studio and every engine read it, `NgReferenceCatalogSource` maps the language service catalogs for the dialect of the binding, `ClassicScriptIds.NgReferenceCatalogSourceId` is `ngReference`, `ScriptCatalogSourceRegistry.BuiltInIds` lists the built-in sources, the reader of the profiles checks the source ids, and the two ClassicScript profiles name the source (no options). Diagnostics: `ScriptProblem` gets an optional `Code`; the code of a diagnostic is read in one private helper (`NgScripterDiagnosticMapper.GetCode`, marked `TODO(phase 2, "compiler-emitted codes", T48)`) because NG_Scripter.NET will emit the codes itself; the folding kinds are mapped in one switch (`TODO(phase 2, "folding kinds", T48)`) because the language service will split `Region` into `Section` and `Continuation`; the stopped state replaces the one-error heuristic, with a note without a place for a stop that has none; the project problems are posted only for a run that no change superseded (Phase 2 review #15) | agent (owner delegated) |
| 2026-11-22 | T48, 2.2, phase 2, phase 11 | Moveable slot names that the WinForms Reference Browser listed and the fallback list lacks (Phase 2 adapters review #4): without an `Objects.h` in the engine folder, `ClassicScriptReferenceSource` serves the stock slots of the compiler (`default-slots.json` of NG_Scripter.NET: 492 moveables and 161 statics), where the WinForms `MoveableSlotIndices.xml` had 521 moveables and 160 statics. Compared name by name, these 30 moveable names are missing now: LOCUST_EMITTER, FISH_EMITTER, KAYAK, KAYAK_LARA, CUSTOM_SPRITES, BRIDGE_TILT3, BRIDGE_TILT4, BRIDGE_CUSTOM, ROBOT_CLEANER, ROBOT_STAR_WARS, MECH_WARRIOR, MECH_WARRIOR_LARA, UW_PROPULSOR, UW_PROPULSOR_LARA, MINE_CART, MINE_CART_LARA and NEW_SLOT5, NEW_SLOT6, NEW_SLOT7, NEW_SLOT8, NEW_SLOT9, NEW_SLOT10, NEW_SLOT11, NEW_SLOT12, NEW_SLOT13, NEW_SLOT14, NEW_SLOT15, NEW_SLOT16, NEW_SLOT17, NEW_SLOT18 (FISH is the one name that is new). The fallback now follows the compiler's stock `Objects.h`, so these names disappear from the Reference Browser and the completion of a project whose engine folder has no `Objects.h` (the TRNG TombIDE preset plus its shared files has none; `TIDE/NGC/VGE/Objects.h` and `TIDE/NGC/TRNG/Objects.h` do not have them either). Whether NG Center accepts these names is an open owner question (phase 11 owner questions); no code changes until it is answered: if it does, the stock list or the project layout is incomplete and the fix belongs in NG_Scripter.NET; if it does not, this row is the record of a visible removal | agent (owner delegated) |
| 2026-11-22 | Phase 2 adapters review (1df70beff..de2731b68), T48, 0.1, 2.2, 2.7, phases 2, 3 and 5 | Phase 2 adapters review (`1df70beff..de2731b68`, 6 commits), 14 findings. Fixed in code: (1) the deadlock: `ClassicScriptProjectContext` and `ClassicScriptReferenceSource` held a lock across `Dispatcher.Invoke` (through `ClassicScriptOverlays.Create(host)`), so a pool-thread token compute and a UI-thread folding request waited for each other; the overlay now comes from the texts the synchronization target receives (`ClassicScriptOpenBuffers`, filled by open, update, rename and close; its lock never encloses another lock, a callback or a log call), nothing in the features calls the dispatcher any more, and the reference source takes its overlay before its own lock; `NgReferenceCatalogSource.Create` lost its `host` parameter (it reads the disk; nothing called it with a host); regression test `Providers_CalledOnTheDispatcherThread_DoNotDeadlockWithATokenCompute` (a real dispatcher thread, 300 opens with folding and outline requests; it hangs against the old code, which I checked in a worktree of the previous commit, and passes in 3 of 3 runs now), plus unit tests of the buffers and of the lock-free reference source (`0f44bd449`); (2) a file the project does not reach is parsed as a script, or as a language file when it opens with a string section (an unreached strings file would otherwise paint every line as an unknown command), so drafts keep folding, outline, links and tokens; tests with a new include that no `#INCLUDE` names (`0f44bd449`); (3) a save, a structure edit and the new public `IClassicScriptProjectNotifications.NotifyFilesChanged(paths)` (the feature set's `DocumentSynchronization` implements it) read the project files and the environment again and compute the tokens of every open document again when the set of files or the environment changed (a change of the file set raises an event of the context; only changed tokens, or tokens of another version, are published); the phase 5 file watcher item has an unticked sub-item and the interface has `TODO(phase 5, "file watcher", T47f)`; tests for the save, the structure edit and the disk edit (`0f44bd449`); (5) no product code builds a `ScriptWorkspace` yet (the factory is a phase 5 item and the current WPF studio does not construct the new language), so nothing could set `PluginsFolder` earlier and there is no wiring point to change now; `NgScripterPluginsFolderTests` pin that the folder reaches the build (the compiler knows the plugin constants with it and loses them without it), the options of the workspace and those of the binding, and the 2.7 table and the phase 5 factory item now require `PluginsFolder = IGameProject.PluginsDirectoryPath` with a test (`ecc04878a`); (9) `ScriptEngineProfileReader` defaults its catalog sources to `ScriptCatalogSourceRegistry.BuiltInIds`, an empty list still means none (`aacb24ea8`); (10) a stop without a location no longer repeats its message ("Analysis stopped at the error above; other problems are hidden.") and the stopped note carries the code of the stopping diagnostic (`6f86cdcd9`); (11) the token source is `IDisposable`, owned by the feature set, checks a disposed flag before computing and publishing, and a compute that finishes after a close forgets the document again (tests with a gated context for both) (`0f44bd449`); (12) the `Unknown` help topic is no longer an old command, so completion does not offer `Unknown=` (the topics stay in the Reference Browser) (`f80a87ad2`); (13) `ClassicScriptLabels` (English default `{0} (file not found)`, the placeholder is validated) is passed through `ClassicScriptLanguage` and `BuiltInScriptLanguages.Create`; the studio fills it in phase 5 (plan sub-item and `TODO(phase 5, "language labels", T3)`) (`11a1d6059`); (14) the cancellable text read is back as `NgScripterTextCache.GetAsync` (the diagnostics source uses it, the builder keeps the synchronous `Get`), the overlay failure is logged through `ILogger`, the stray blank line is gone and the diagnostics source tests are CRLF (`0f44bd449`, `6f86cdcd9`). Plan only: (6) the `TODO(phase 2, ...)` markers now read `TODO(phase 2 follow-ups, "compiler-emitted codes" / "folding kinds", T48)` and the two items exist, unticked, under "Phase 2 follow-ups (after the NG_Scripter.NET compiler-codes branch)", which also says phase 2 is closed except for them (`6f86cdcd9`); (8) the 0.1 pin is `0936f4e` ("Pin the counts of the Customize and Parameters subcommands", in NG_Scripter.NET `develop`; the `NG_Scripter.NET-adapters` worktree is removed), the consistency item and the closing note say so, and the two test counts are corrected (the catalog item is 8 methods, 13 cases with the data rows; the diagnostics item is 5 new and 2 renamed tests); (4) no code change, an owner question (see the row above for the 30 names); (7) no history rewrite: the intermediate commits `e0faf94e6`, `64337a69d`, `75ab97b4f` and `db5e33251` leave `TombLib.Tests` red (the two FMV assertions of `ClassicScriptSyntaxHighlightingTests` and `ClassicScriptEditorCompletionWindowTests` change only in `de2731b68`), and the three decision rows of the stage A adapters arrived in that closing commit; each commit stays green from here. Not fixed: (4) waits for the owner. The flaky STA test `TryHandleKeyDownAsync_F12OnSectionHeader_MovesToDefinition` did not reproduce in the review (12 runs under load); it is left alone | agent (owner delegated) |
| 2026-11-22 | 0.1, T48, 2.2, phase 2 | NG_Scripter.NET pin moves to `d43d28c` (`develop` merged the compiler-codes branch: the compiler emits the codes, `CompilerDiagnostic.Code` is a `required string`, `ClassicScriptDiagnosticCodes` and `CodedDiagnostic` are gone, `ClassicScriptAnalysis.StoppedAt` is a `CompilerDiagnostic`, `ClassicScriptFoldingKind` is Section, Continuation, Comment and Imports, and the service reports the engine-folder and plugin-folder findings and TRNG8001 to TRNG8003). The two Phase 2 follow-ups are done in the consumer switch commit: the mapper and the stopped note read the code of the compiler, the folding provider maps Section to the custom kind "Section", Continuation to None, Comment to Comment and Imports to Imports, the TODO markers are removed and both items are ticked. Nickelony packages move to `1.0.0-preview.58` (it only adds hidden overloads to `CompositeFormatValidation`, which TombIDE does not call; `Directory.Build.props`, `ExternalResources.md`, 0.1 and the adoption line) | agent (owner delegated) |
| 2026-11-22 | T48, phase 10 | Owner: ClassicScript is in maintenance mode (vanilla TR4 will likely be removed, TRNG moves to TRNG-CE with Lua, but TRNG-CE keeps `Script.txt` for a while). Release 1 gets parity and fixes for bugs users would see; stage B is deferred, not cancelled, and scheduled only by an owner decision. Maintenance mode limits scope, not code quality: a fix is skipped only when it is truly diminishing returns. Dropped as speculative: translation-ready compiler messages, a compiler namespace layering test | owner |
| 2026-11-22 | T48 | Owner asked why the language service mapped message text to codes; the compiler now emits them (`CompilerDiagnostic.Code`, public `DiagnosticIds`, codes frozen at `e7443fc`, service-owned TRNG8xxx), reviewed, fixed and spot-checked twice in NG_Scripter.NET (`REVIEW_FINDINGS.md`), in `develop` at `d43d28c`. `ClassicScriptFoldingKind` is Section, Continuation, Comment and Imports (owner: sections deserve their own kind; `Region` means marker regions in LSP) | owner, agent |
| 2026-11-22 | T48 | Design audit of the language service (`../tomb-gate4-work/reports/design-audit-service.md`) for other places that rebuild what the compiler knows. Done before release 1: service option and constants-file findings come from the compiler's own checks, the stamp resolves paths the compiler's way, one constants loader (`d43d28c`). Still before release 1 (a follow-up NG_Scripter.NET branch, with or after the Core split): the compiler's comment rule shared with the service and a test that the forgiving parser agrees with the compiler over the parity corpus, the file and language-file lists compared with the compiler over every fixture, NG command sections and the section/directive sets compared with the compiler's tables. The rest is stage B (see "Later, after release 1"). Correct as is: the tr4 dialect flags, sounds, default slots, the grammar, and no data flowing from the service to the compiler | agent (owner delegated) |
| 2026-11-22 | T48, phase 2 | NG_Scripter.NET Core project split (owner agreed): mechanical, after phase 2 and before release 1, see the item before phase 3. The validate/encode separation is rejected (parity risk, no user gain); the public Core API waits for stage B | owner |
| 2026-11-22 | T48, 0.1, 2.1, phases 2 and 10 | NG_Scripter.NET Core split done and pinned (`6cbffc5`): `TRNGScriptCompiler.Core` holds the layers the service may read, the service references Core only, and the three `ClassicScriptAnalysis.From` overloads over the compiler's result types are removed (callers pass the diagnostics and `ReachedComposition`; agent choice over moving the result records into Core, which would let the service name the compiler's vocabulary again); the pre-release design-audit tests are in (shared comment rule, syntax and project-file oracles over every fixture workspace, NG sections, section headers and directives against the compiler, no disagreement found); the dataset's NG sections stay a help convention (one section per syntax) held to sections the compiler accepts, so the Script Catalog is unchanged; the owner's staged PD-44 test and notes are committed (`65f5139`, citations corrected in `be78275`); Layer A allows `TRNGScriptCompiler.Core` for ClassicScript and `Libs/` will hold three NG DLLs | agent (owner delegated) |
| 2026-11-22 | 0.1, phase 10 | Working files of the plan (smoke scripts, the T13 benchmark and its generator, the stage A tools, every review and audit report) live in `../tomb-gate4-work` (README.txt inside), not in a session scratchpad; delete it in the phase 10 clean-up item with `../tomb-gate4-sources` | owner |
| 2026-11-22 | D1, T9, 7 | D1 pass follow-ups, choices: (1) floating windows are observed by `DockFloatingWindows` (creation event plus a class handler on `Loaded`), because AvalonDock 5.0.2 raises `LayoutFloatingWindowControlCreated` only for dragged-out windows, not for restored ones; the keyboard interop, the monitor rescue and any later host duty hang off it. (2) A floating window counts as lost when its 24 px caption strip has less than 48 x 16 px on every work area (not only when it intersects none), since a 5 px sliver cannot be grabbed; it moves to the nearest work area (gap, then centre distance), keeps its size and is reduced only when larger than the area. Pixels in the process coordinate space (`GetWindowRect` + `EnumDisplayMonitors`), so mixed DPI needs no conversion. (3) Tomb Editor hotkeys keep the existing design (the thread filter message, then the text-input check) and only widen the `IsActive` gate to the floating dock windows of both docking managers; dialogs opened from there are owned by the main window. (4) The root cause of the tiny default panes was that `DefaultLayouts` sizes were put on `LayoutAnchorablePane`s that AvalonDock collapses out of their `LayoutAnchorablePaneGroup`; the groups carry them now, a pane listed in two groups appears once, and a settings file without a dock state for the workspace uses the default layout (an empty state opened every pane at its minimum). (5) Flyout size: `AutoHideWidth` / `Height` are only set when zero, so a width the user dragged survives; the minimum is always set (studio: `StudioDockPane.MinimumSize`, default 180 x 120 capped by the default size; Tomb Editor: what the pane asked for while docked, 150 to 480). (6) Side tabs use their own `DarkUIAutoHideTab*` brushes with the palette's own background and text pairs, and a label bound to the tab foreground (the VS2013 header template binds to a `TabItem`, the DarkUI TextBlock style sets Foreground); a host `AnchorableHeaderTemplate` no longer applies to side tabs. (7) Two new host tests need a dispatcher frame and skip when an earlier test of the process left a finished WPF `Application` behind (a process-wide WPF limit); they pass when `StudioAvalonDockHostViewTests` runs alone. | agent (owner re-check pending) |
| 2026-11-23 | T38, D6, phase 4 | Workbench projects created (phase 4 item 2). `TombLib.Workbench` is `net8.0`, `TombLib.Workbench.Wpf` `net8.0-windows` with WPF; both `Nullable` enabled, `ImplicitUsings` off (explicit usings like Layer A), spaces (the `TombLib/.editorconfig` default), file-scoped namespaces. No `CS1591` gate (Layer A has one): public types are documented where their contract is not obvious, as `AGENTS.md` asks. Tests: a new project `Tests/TombLib.Workbench.Tests` (`net8.0-windows`, WPF) holds the behaviour tests of both projects, because `Tests/TombLib.Scripting.Tests` is plain `net8.0` and tab-indented; its `WpfTestHost` starts one STA thread with one `Application` (through `WPFInitializer`, like the editors) for the whole process, since WPF allows one `Application` per process and a thread per test cannot work once a test needs the application resources. `Tests/TombLib.Scripting.Tests` references `TombLib.Workbench` normally and `TombLib.Workbench.Wpf` with `ReferenceOutputAssembly="false"`, reading it as metadata through `LegacyAssemblies.LoadWindows`, like the legacy UI project. The architecture rules are all active and gain one rule: the WPF half targets Windows. The first types are `IEditorFocusProbe` (neutral) and `EditorKeyScope` (WPF; an attached property marks the editor surfaces and the focus is tested against the marks), because the editor tier of the key dispatch needs them and the WPF half must reference the neutral half | agent (owner delegated) |
| 2026-11-23 | 7.1, T38, phase 4 | `System.IO.Pipelines` moves from 8.0.0 to 10.0.13 for the whole shared output folder. `Nickelony.Toolkit.Commands` (the root of `TombLib.Workbench`) depends on `System.Text.Json` 10.0.13, which needs `System.IO.Pipelines` 10.0.13, so the Workbench projects resolved 10.0.13 next to 8.0.0 everywhere else, the drift the shared-output guard exists for (the last writer wins, and an 8.0.0 file beside an STJ 10 that references 10.0.0.0 fails at load). The 8.0.0 of the StreamJsonRpc and Nerdbank chains is a lower bound, so 10.0.13 satisfies it. One property, `SystemIoPipelinesVersion` in `Directory.Build.props`, is used by the direct references in `TombLib.csproj` (lifts every project above TombLib), `TombLib.Scripting.Lua`, `TombLib.Scripting.Engines` and `TombLib.Workbench` (the projects that do not reach TombLib). `SharedOutputPackageTests` now expects 10.0.13, also guards `System.Text.Json` and `System.Text.Encodings.Web`, and the Layer A project file rule allows `System.IO.Pipelines` as a version pin only (`ScriptingAssemblies.SharedOutputPins`; it adds no compiled reference). `Tests/TombLib.Scripting.Tests` reads both workbench projects as metadata instead of referencing `TombLib.Workbench` for real, because the STJ 10 of the neutral workbench in the test host made the Layer A framework rules read `System.Text.Json` as a non-framework assembly. Other worktrees that touch these rules (phase 3) need the same property when they add a Commands-based project | agent (owner delegated) |
| 2026-11-23 | T9, T38, phase 4 | DarkUI palette tokens and the theme bridge (phase 4 item 1). Every palette (Dark, Black, Light, Classic) now has `Color_Text_Error`, `Color_Text_Info`, `Color_Text_Muted` and `Color_Background_TextControl` with `Brush_` twins (`Brush_Text_Error`, `Brush_Text_Info`, `Brush_Text_Muted`); Classic gains the tokens it lacked (`Color_Text_Warning`, `Color_Text_Highlight`, their brushes, `Opacity_Icon`). `Color_Background_TextControl` replaces the per-palette choice that `Brush_Background_TextControl` hid (Control colour on Dark and Classic, the plain background on Black and Light), so the spike's code alias is gone and a Nickelony key can read the token; the brush keeps its value in every palette, and the brightness path of `DarkColors` sets the token with the other control colours. Values: error `#FF6B6B` (Dark, Black), `#C42B31` (Light), `#700000` (Classic); info `#6AA9E9`, `#5AA0E8`, `#0B5CAD`, `#000080`; muted `#A9A9A9`, `#9A9A9A`, `#5F5F5F`, `#303030`; Classic warning `#5A3000` and highlight `#000080`. A test holds each of these at a contrast of 3 or more on the palette background (the first error red, `#E5484D` from the spike, was 2.7 on Dark and was replaced). Classic hover: `Color_HoveredHighlight` is White and `Opacity_HoveredHighlight` 0.3, so menus, toolbars, the find bar and the docking buttons show a hover on Classic; the two classic templates that drew hover with that opacity (`Button`, `ToggleButton`) keep their Win95 look through a literal 0, so Classic buttons look as before. Tomb Editor, WadTool and SoundTool start on Dark: Dark, Black and Light render as before (the token values equal the old ones; an offscreen render of the DarkUI controls on all four themes was read by eye, and the three tools were started from the Debug build and ran with a responsive window), Classic gains the hover. The implicit `TextBlock` style stays: it cannot lose its `Foreground` setter, because WPF hosted in a WinForms `ElementHost` and every window without a DarkUI style has no other source of the text colour (there is no implicit `UserControl` style), and a style value beats an inherited one, so scoping is done opt-in: `TextBlockForeground.Inherit` (an inherited attached property) on a template root or a row makes the text below take the foreground of its nearest `Control`, which a selected row sets. Nothing changes for a template that does not set it, so no existing screen regresses; the studio's row templates set it. The bridge is `TombLib.Workbench.Wpf.Theming.NickelonyThemeBridge` (one dictionary, no fixed colour or opacity left, a source scan test holds that), merged by `Install()` and replaced on every `ThemeManager.ThemeChanged`; the completion popup keys join with the bridge item (item 8) | agent (owner delegated) |
| 2026-11-23 | T2, T4, T7, T38, 2.4, phase 4 | `CommandHost` (phase 4 item 3). One class in `TombLib.Workbench` owns a `MutableCommandCatalog`, the `CommandRunner` over it, an `OperationTracker` and the undo groups, built from one `CommandHostOptions` (the `IUiDispatcher`, a fault callback); it holds no feature code, and everything that runs a command (key, menu, toolbar, palette, agent bridge) goes through `host.Runner`. Slices and modules add commands with `Register(contributor, descriptors)`, which returns the handle that removes exactly that batch, or by implementing `ICommandContributor`, which the DI registration collects when the host is first resolved (`AddWorkbenchCommands` registers the host and exposes its catalog, runner and tracker as singletons; `AddCommandContributor<T>` adds a slice); contributors never touch the host, and a module that activates per project registers and disposes its handle. Undo groups: the runner opens one group per run through one factory, but several histories exist (documents, the explorer), so `AddUndoGroupSource(factory)` adds a source per history and the host opens every source in the order added and closes them last opened first as one group, a source may return null to leave a command out, a source that throws closes the groups already opened and ends the run as `Failed` before the handler starts, and a source is removed through its handle; this keeps one run one step in each history without the host knowing any history (the sources come from `Toolkit.Undo.Commands`, phase 5). A failed run is logged once through `ILogger` (warning, request text), because `Ran` is the one history and the host is its first subscriber; `Unavailable` and `NotFound` are not defects and are not logged. Allowed Workbench references grow by `Nickelony.Toolkit.AsyncCoordination` (the dispatcher type of the options), `Nickelony.Toolkit.Operations` (the tracker) and `System.Text.Json` (the arguments of a request), all in the architecture test | agent (owner delegated) |
| 2026-11-23 | T4, T7, D1, 2.4, 7, phase 4 | Key dispatch (phase 4 item 4). `WorkbenchKeyBindings` (neutral) wraps one `KeyBindingCatalog`, one `KeyBindingService` with a `JsonKeyBindingOverrideStore`, and a `KeyBindingDispatcherChain` of two tiers over that one service, as the sample host does: the editor tier consumes a stroke while the editor probe says an editor has the focus (any command), the global tier consumes it for commands declared `KeyScope.Global` wherever the focus is; a tier consumes a stroke only for a command that `CommandHost.CanRun`, so an unavailable command (and the first stroke of a chord no tier can finish) falls through to the control, and past the last tier to the key's normal route. One catalog per tier was rejected: the plan's text, the shortcut editor of phase 8 and the override file all want one command-to-chord table, and a scope per command is enough (the sample's design); a command that needs a different key per tier gets two commands. The catalog is fixed when the service is created, so slices declare the bindings of every command they can contribute, also of modules activated later, as `WorkbenchKeyBinding` records (command id, scope, default chords, remapping policy, former ids) through `IKeyBindingContributor`; `FindUnknownCommands(catalog)` is the startup check (a binding to a command nobody registered) and the tests use it. Creation is async (`WorkbenchKeyBindings.CreateAsync`, `WorkbenchKeyBindingsFactory.GetAsync` registered by `AddWorkbenchKeyBindings(path)`, awaited once by the composition root before the window shows): the sample blocks with `Task.Run(...).GetAwaiter().GetResult()`, which the plan forbids. An override file that cannot be read or that the service rejects (another schema version, two commands on one chord) leaves the defaults in force and the file untouched (`RejectionNotice` says why, a rebinding is refused until the user fixes the file); former ids keep a saved override working after a rename (T30 means no migration of the old studio, not of the new one). Positional keys: declarations may use `KeyStrokeKind.Position` strokes (the sample's Go Back and Go Forward on the bracket keys), the service starts on US QWERTY because it exists before any window, and `ObserveLayout(source)` (the router passes the `KeyLayoutSource` of its first scope) makes the shortcut text name the key of the layout in use and raise `BindingsChanged`. `EditorKeyScope` is the editor probe of WPF: controls mark themselves with an attached property and the focused element is checked with its ancestors (the visual tree, then the logical tree for the text inside a document), so a floating dock window is covered. `WorkbenchKeyRouter` hooks `PreviewKeyDown`, `PreviewKeyUp` (the double tap of a modifier) and `MouseDown` (mouse gestures, read as the event bubbles so the editor has put the caret under the pointer) of any scope, abandons a chord on Escape and on focus loss, and consumes nothing the bindings do not name, so Alt, F10, Tab and the arrow keys keep their route (a test walks them). Floating windows (section 7 gotcha, D1): `AttachFloatingWindows(manager, onWindow)` observes the floating windows of a docking manager through `DockFloatingWindows` (dragged out and restored ones) and attaches each, detaching it when it closes; the host duty `ElementHost.EnableModelessKeyboardInterop(window)` stays the host's and is passed as `onWindow`, because the neutral workbench cannot know about WinForms. Tests: tiers, fall-through, chords, positions, persistence across a restart, reset, conflicts, a rejected file, former ids, layout, the DI factory, and a real floating dock window | agent (owner delegated) |
| 2026-11-23 | T3, T8, T9, T44, 2.4, phase 4 | Surfaces (phase 4 item 5). `WorkbenchSurface` (neutral) builds the `CommandSurface` over the host's runner with the hooks wired once: the shortcut text comes from `WorkbenchKeyBindings.GetDisplayText`, the title, menu header and menu access key from an optional `ICommandTextProvider`, and `BindingsChanged` refreshes every entry (a rebinding, a reset and a layout change all reach the menus; disposing the surface unhooks it). Titles are not localized in the workbench: `Localizer` answers a missing key with a fallback string and never `null`, so a generic "translate if present" hook cannot be written over `ILocalizationService`; the studio implements `ICommandTextProvider` over its own string table (T3) and calls `RefreshText()` on a language switch (titles and shortcuts) or `Rebuild()` (menu names). `WorkbenchSurfaceEmitter` (WPF) reuses the library's `CommandSurfaceEmitter` (menu bar, toolbars, context menus; the controls follow the surface, state, checks and shortcuts) instead of writing its own, and adds what the library lacks: the DarkUI look and the icons. DarkUI styles are implicit, so every emitted control must be of the exact type: `Menu`, `ToolBar`, `MenuItem`, `Button`, `ToggleButton` and `Separator` are, a test pins `Menu` and `ToolBar`; the library's context menu is a private subclass of `ContextMenu` that an implicit style does not reach, so the emitter sets the `ContextMenu` style on it by reference (it follows the theme). `CreateToolbarTray(names)` lays one `ToolBar` per name in a `ToolBarTray`, as the editors lay out their toolbars, and a toolbar with no command collapses (no empty grip) and appears when a module places one. A toolbar group break is a separator inside one `ToolBar` (the library's model), where Tomb Editor starts a new `ToolBar` per group; offscreen renders of both on all four themes look the same (grip, separator, icons, checked and disabled states), so the library model stays. Icons: `WorkbenchIconFactory.Create(key)` takes `Category/Name` for `TombLib.Icons` (a vector `Image` that reloads itself while it is in a window when `ThemeManager.ThemeChanged` flips the glyph inversion of light palettes, with the DarkUI `ImageIcon` style so `Opacity_Icon` applies), a `pack://` URI or a `.png` path for the studio's PNG resources (frozen, cached), and a host resolver asked first (`AddWorkbenchWpf(resolveIcon)`); a key that names nothing gives no icon and one NLog warning, never an exception in a menu. Upstream notes for the library owner: (1) `CommandSurfaceEmitter.CreateContextMenu` returns a private `ContextMenu` subclass, so a host's implicit `ContextMenu` style does not apply (checked: `Style` stays null where a plain `ContextMenu` gets the DarkUI style); it could set the style by reference to `typeof(ContextMenu)` itself; (2) `Nickelony.Toolkit.Commands` (preview.58) depends on `System.Text.Json` 10.0.13, which forces `System.IO.Pipelines` 10.0.13 on every project that shares the output folder with it (handled here, see the Pipelines row); (3) not a gap: the WPF key adapter reads the modifier keys of a key down event from the keyboard device, which a test cannot set without posting window messages, so the tests drive Control chords through `KeyPress` and function-key chords through hand-raised WPF events | agent (owner delegated) |
| 2026-11-23 | T47d, T7, T3, 2.4, phase 4 | Palette (phase 4 item 6). The prefixes are one table, `PaletteModes` in `TombLib.Workbench` (rows: files `""`, commands `>`, document symbols `@` and `@:`, line `:`, workspace symbols `#`, open editors `edt `, Script Catalog `%`, and the list of modes `?`, which the library reserves and no provider can take); a row is a `PaletteMode` (id, prefix, English name, the id of the command that opens it). A provider is offered under a row (`PaletteHost.AddMode(mode, provider)`) and the host hands the controller the prefix of the row, never the one the provider reports, so a feature cannot claim a prefix; a row is taken once, a provider serves one row, a mode that is not a row of the table is refused. Tests: no two modes share a prefix, an id or a command id, `?` belongs to the list of modes alone, the only prefix that starts with another is the deliberate `@:` over `@` (the library takes the longest), and a drift guard reads the prefix of the library providers (commands and open editors now, the CodeKit ones with item 8) so a library that moves a prefix is noticed. `PaletteHost` owns one `QuickPickController` over the command mode (the catalog of the `CommandHost`, accepted commands run through its one runner, so `Ran` stays the one history) and the modes slices add; the library fixes the modes when it creates a controller, so the host creates it on first use (on the UI thread, it takes that thread's context) and again after the set of modes changed, and raises `ControllerChanged`; `WorkbenchPalettePresenter` (WPF) shows the library popup against a window element and follows the replacement. A slice that is always there supplies modes through `IPaletteModeContributor` (collected when the host is created), a module that activates per project calls `AddMode` and disposes the handle; the host never disposes a provider it did not create. The shortcut text is a delegate (`GetShortcutText`, read on every listing, so a rebinding shows at once) that the composition root points at the key bindings, because those are created asynchronously; `ICommandTextProvider` gains `GetCategory` as a default interface member (T3: titles and categories are translated by the studio, never here). Recent items persist through `JsonQuickPickRecentStore` when `RecentsPath` is set. `PaletteCommands` contributes one command for each row (`palette.commands`, `palette.files`, ...) and the default keys (commands Ctrl+Shift+P and F1, files Ctrl+P, line Ctrl+G, symbols in the editor Ctrl+Shift+O, workspace symbols Ctrl+T; the others unbound but declared so the user can bind them), all in the global tier; a command is unavailable while no provider serves its mode, so its key falls through to the control (a test checks Ctrl+P is not consumed until a files provider exists) and its menu item and palette row are dimmed with the reason; they are `Interactive`, so the agent bridge never offers them. DI: `AddWorkbenchPalette` (host, commands and keys, created lazily because the palette needs the command host that registers its commands) and `AddPaletteModeContributor<T>`. The allowed Workbench packages grow by `Nickelony.Toolkit.Settings.QuickPick` | agent (owner delegated) |
| 2026-11-23 | T3, T38, 2.4, 7, phase 4 | `MessageBoxService` (phase 4 item 7). The contract is `IMessageBoxService` in the neutral `TombLib.Workbench` and speaks the neutral types of `Nickelony.Toolkit.MessageBox` (`MessageBoxOutcome`, `MessageBoxButton<TOutcome>`, `MessageBoxPromptResult`), so a view model or a slice asks and a test answers without a window, and a command still never opens a dialog (section 7: the view model asks, then calls the runner); three async members (preset buttons, the host's own buttons with an outcome of the caller's choice such as Save, Discard and Keep, and a one-line prompt) and extensions for the usual questions (`ShowInformationAsync`, `ShowWarningAsync`, `ShowErrorAsync`, `ConfirmAsync`, where a risky question shows the warning icon and defaults to No and closing the box answers No). The WPF half implements it over `MessageBoxWindow.ShowAsync`; the old synchronous `IMessageService` of `TombLib.WPF` is left alone. Decisions: (1) the box is a window by default (`MessageBoxServiceOptions.Presentation`), taking the DarkUI window style `CustomWindowStyle` through `WindowStyleOverrideKey` (an implicit window style never reaches the box's type) when the application has it, and the colours of `MessageBoxContent` from the theme bridge, so a box follows Dark, Black, Light and Classic; the buttons take the implicit DarkUI button style. (2) A WPF modal box returns when the user answered, with the UI thread pumping inside `ShowDialog`: this is the framework's modal, not a block on a task, and the overlay mode is the one that is asynchronous throughout. (3) Cancellation: a canceled token closes the box as if the user dismissed it and ends the call with `OperationCanceledException`, because the agent bridge cancels its approval question at the time limit (`CommandMcpServerOptions.ApproveAsync` gets a token so a dialog can close itself); the closer only ever closes a `MessageBoxWindow`, so a cancelable call forces the window presentation (the overlay lives inside the owner window, which must never be closed), and a token that is already canceled opens nothing. (4) The owner: `GetOwner` (a WPF window), else `GetOwnerHandle` for a WinForms host with WPF inside (TombIDE), else the library's own search (active window, then main window). (5) Labels are a property (`Labels`, a `MessageBoxLabels`) that the studio assigns from its own string table at start and after a language switch (T3), never read from `ILocalizationService` here. (6) A call from another thread is marshalled to the dispatcher of the application. `AddWorkbenchWpf` registers the service for `IMessageBoxService` and for its own type (one instance), and takes a registered `MessageBoxServiceOptions`. Tests drive real boxes: the clicked button, the default button, the cancel role on close, a prompt, cancellation, marshalling, the owner and the DarkUI window style, the labels. The allowed Workbench packages grow by `Nickelony.Toolkit.MessageBox` | agent (owner delegated) |
| 2026-11-23 | T9, T31, T38, 2.4, phase 4 | Theme bridge dictionaries (phase 4 item 8). The bridge now covers QuickPick, TreeList, MessageBox, FindBar, the ChangeReviewPanel, the AvalonDock presenter and the completion popup family of `Nickelony.CodeKit.LanguageFeatures.Wpf` (the completion popup and its tooltip, the code action menu, the hover and signature popups `FeaturePopupChrome` with their links, the breadcrumb sibling list), so `Workbench.Wpf` references that package. What is left out is left out on purpose, and `ThemeBridgeCoverageTests` enforces it: every colour key of the seven key holders is either mapped or in a short list with its reason (the editor surface and what draws on it, the diff and merge tints, the overview ruler, the breadcrumb bar and sticky scroll strips belong to the VS Code theme of T31 and follow the editor background; the message box dimming layer and the transparent tree row chrome are right in every variant), and a stale entry of the list fails too, so a new upstream key cannot pass unnoticed. Verification on Dark, Black, Light and Classic is now automated, three ways. (1) Contrast: 38 foreground and background pairs of the mapped keys (a translucent background is mixed over its backdrop) must read at 3:1 on every palette; it found two defects that are fixed: the message box question icon was `Color_Highlight` (2.7:1 on Black), now `Color_Text_Info`, and the find bar pressed button text was `Color_Text` over the black pressed highlight of Classic, now `Color_Text_OnHighlight`. (2) Offscreen renders of real controls (the palette opened through `PaletteHost` and `WorkbenchPalettePresenter` with an active row, the tree list with a selected row, the find bar with its replace row open, a completion popup and its tooltip, a message box through `MessageBoxService`, the emitted menu and toolbar) are written as PNGs to `%TEMP%\workbench-theme-renders` and read by eye, and the ink of the text that matters is measured on the render (an open menu header, the active palette row, the replace toggle glyph, the message text). (3) The review panel draws nothing without a session (which needs a document coordinator) and the dock tabs need a docking manager, so both are held by the contrast pairs here and get their first render in phases 5 and 9. Three Classic defects were found by the renders and fixed without touching the other palettes. They share one cause: the implicit DarkUI `TextBlock` style sets `Foreground`, which beats the foreground a template inherits, so a state that recolours text never reached text drawn as a `TextBlock`. (a) The open top-level menu header (the existing finding of the first step) drew black on black on Classic when its header has no access key (a header with an underscore is an `AccessText`, which inherits; the emitted menus use plain names). Fix in `Menu.xaml`: the header content of the two top-level templates sets `TextBlockForeground.Inherit` from a new palette flag `Flag_MenuHeaderTextFollowsForeground`, false on Dark, Black and Light (their plain headers keep the text colour they had) and true on Classic; a general fix would have turned the plain open headers of the other palettes white, which the instruction not to change them forbids, and `PaletteTokenTests` now also knows the `Flag_` prefix and pins the flag per palette. (b) The selected row of the palette drew black text on the black Classic selection, and (c) the checked replace toggle of the find bar drew a black glyph on black: both are library templates that cannot be edited here, so the bridge carries two implicit styles that set only `TextBlockForeground.Inherit` (the property is inherited, so one setter on `QuickPickBox` and on `FindBar` is enough, and the control keeps its theme template because the theme style is a separate layer below the implicit style). A host that creates a `FindBar` or `QuickPickBox` with a style of its own must set that property too. The bridge xaml also gained `MessageBoxContentBorderBrush` (transparent, the DarkUI window draws the frame) | agent (owner delegated) |
| 2026-11-23 | T7, T38, 2.4, 7, phase 4 | `AgentBridgeHost` (phase 4 item 9), the rules written down once. Off by default: registering the host (`AddAgentBridge`) starts nothing, only `Start()` does (a test checks that no pipe exists after resolving the host); the host needs an approval prompt and `Start` answers `NoApprovalPrompt` without one, so there is no unattended mode. The transport is the library's named pipe: the pipe name derives from the bridge name (`AgentBridgeOptions.Name`, default `tombide`, at most 24 characters) and the current user, the pipe admits that user alone and refuses network logons, and no TCP port or HTTP listener exists; an architecture test keeps every networking assembly (`System.Net.Sockets`, `HttpListener`, `WebSockets`, `Http`, `Security`, `Quic`, ASP.NET Core) out of the references of both workbench projects. The reach is `AgentAllowRule`, an immutable list of exact command ids with no default (`AgentAllowRule.None` is a choice, and the constructor of the host has no overload without a rule), never a pattern; the ids that control the bridge (prefix `agent.`) can never be listed, an invalid or reserved id throws instead of being dropped, and the rule is read on every call, so `host.AllowRule = ...` applies to the running bridge at once. A command that is not listed is neither shown nor runnable and answers `NotFound` before any question; the library additionally refuses interactive commands and presets (which is why the palette commands never reach an agent even if listed). The user is asked through `IAgentApprovalPrompt` before the first run of each listed command in a session, for `run_command` and `query_command` alike (reading the document is an action of the agent too), `list_commands` and `describe_command` never ask; the answer is refuse, allow once (asked again on the next call) or allow for the session (that command, any arguments, until the agent disconnects); a prompt that throws, does not answer within `ApprovalTimeout` (one minute by default, shorter than the library's two) or returns a value this version does not know is a refusal, a refusal holds the same command back for `RefusalCooldown` (30 s). The question carries the command id and title, its description, the arguments of the call as JSON (cut at 800 characters) and the client name, which the WPF prompt shows as the client's claim and no proof (threat model of the library). The WPF prompt (`AgentApprovalPrompt` over `IMessageBoxService`, texts in `AgentApprovalTexts` for the studio to translate) makes Refuse the default and cancel button, so Enter, Escape and a closed box refuse, and the box closes itself and refuses when the bridge stops waiting. The agent runs through a runner of its own (new `CommandHost.CreateRunner()`, same catalog, dispatcher, undo groups and operation tracker), so `AgentRan` is the trail of what an agent did apart from the keys and the menus and each run is logged. `Start` returns a result instead of throwing for the expected problems (name in use by another instance, invalid name, no prompt). `GetSnippets()` writes the setup text of every agent for the running bridge through the library factory (empty while off, because the text names the bridge that serves) with `--mcp-relay` as `RelayArguments`, `CopySnippet(agent)` puts one on the clipboard through `AgentBridgeOptions.CopyText` (`WorkbenchClipboard.SetText` in the WPF half, which retries a locked clipboard), and a clipboard that fails answers false. The relay itself (`CommandMcpRelay.RunAsync(name)`, detected in `Main` before WPF types load) belongs to the application entry point of phase 9. Tests drive the real bridge: a stock MCP client connects over the pipe like an agent through the relay. Dependency: `ModelContextProtocol.Core` 2.3.0 under `Nickelony.Toolkit.Commands.Mcp` asks for `Microsoft.Extensions.Logging.Abstractions` 10.0.13, so `MicrosoftExtensionsVersion` moves from 9.0.9 to 10.0.13 for the whole shared output (the same reason as the Pipelines pin; the shared-output test still holds one version, the full solution builds, all test suites pass and Tomb Editor, WadTool, SoundTool and TombIDE start and respond); phase 3 needs the same property value when it adds its Commands-based projects | agent (owner delegated) |
| 2026-11-23 | T30, T38, 2.4, phase 4 | Phase 4 tests and exit (item 10). Coverage of the item list: command availability (`CommandHostTests`: `CanRun`, the reason of an unavailable run, `StateChanged`; `PaletteCommandsTests`: a palette command is available while a provider serves its mode), key dispatch tiers and fall-through (`WorkbenchKeyBindingsTests`, `WorkbenchKeyRouterTests`: global from anywhere, editor tier only in an editor, an unavailable or unregistered command and the keys of the control fall through, chords, positions, floating windows), override persistence (`Overrides_PersistToTheJsonFileAndSurviveARestart`, conflicts, a rejected file keeps the defaults), surface refresh on rebinding (`WorkbenchSurfaceTests`, `WorkbenchSurfaceEmitterTests`), palette filtering (`PaletteHostTests`) and agent allow-rule enforcement (`AgentAllowRuleTests`, and `AgentBridgeHostTests` with a stock MCP client over the real pipe). What was missing was the exit itself, so `WorkbenchTestWindow` composes the workbench the way the studio will (command host, palette and its commands, key bindings with the real `EditorKeyScope` rules, router, surface, emitted menu and toolbar, palette presenter, an editor control and a plain text box) and `Phase4ExitTests` asserts each criterion on it: the emitted menu and toolbar take the DarkUI styles and paint the DarkUI background and show icons and shortcut text; a global key works from an editor and from a non-editor control, an editor key only in the editor, an unavailable command does not consume its key; the palette lists the commands of the window with their shortcuts and dims the unavailable ones; one rebinding reaches the menu text, the keys and the palette; and `TombLib.Workbench` is `net8.0` with no WPF, Windows or Forms reference (assembly references, target framework attribute and the project file). `Manual_ShowTheWorkbenchWindow` is the cheap manual harness: with `TOMB_WORKBENCH_HARNESS=1` it shows the same window on screen until it is closed (otherwise it reports inconclusive, which is the one skipped test of the project). T30: the checklist says no former-id or import tests and T30 says no former-id or import code is written, so the former-id support that item 4 added (`WorkbenchKeyBinding.FormerCommandIds` and its test) is removed; a renamed command id orphans a saved override, which is what T30 accepts before the first release | agent (owner delegated) |
| 2026-11-23 | T23, 0.1, phase 5 | DPI awareness (phase 5 item 1; code committed, the item stays unticked until the owner runs `../tomb-gate4-work/DPI-CHECKLIST.md`). TombIDE is Per-Monitor V2 through its manifest only (`true/PM`, `PerMonitorV2, PerMonitor, System`, as Tomb Editor); no `SetProcessDpiAwarenessContext` call is added because it is redundant once the manifest sets the context (it fails with access denied) and the manifest is in force before the WPF application of `WPFInitializer` exists; the SDK's WFAC010 note (prefers `Application.SetHighDpiMode`) is silenced in the csproj for that reason. Verified on this machine's 100 %, 150 % and 100 % monitors with PrintWindow screenshots (`scripts/dpi-probe.ps1`, `scripts/dpi-start.ps1`: the form created on each monitor through the cursor position, and moved across monitors with real WM_DPICHANGED); 125 %, 175 % and 200 % and every dialog are on the owner's checklist (nothing changes a display setting). Findings and fixes: (1) `FormMain` anchored `panel_Main` at four sides and the side bar filled the form, so a move to another monitor laid the content out twice (content wider than the window); the side bar is now `Dock.Left` and the content `Dock.Fill`, and the side bar widens by the system scroll bar width (`GetVerticalScrollBarWidthForDpi`) when it scrolls, because a short window scrolls it sooner at a higher scale. (2) A WinForms `SplitContainer` scales its panel minimum sizes and splitter distance apart from its own size: in `LevelManager` the panels ended offset and about half size on a 150 % monitor, whatever the AutoScale mode, so the split is a two-column `TableLayoutPanel` (the splitter was never persisted; both columns were 50 %; the user can no longer drag it, which the plan accepts because the Level Manager is redesigned with the project model, T25), and `PluginManager`'s two split containers get their minimum sizes at pixel scale and a centred splitter after scaling (`SplitContainerDpiExtensions`; the minimum is capped at half the container, so a window narrower than the old 2 x 360 design still shows two panels). (3) Every TombIDE form and control uses `AutoScaleMode.Dpi` with 96 x 96 instead of `Font` with the 6 x 13 design font of MS Sans Serif that the runtime font (Segoe UI 8.25) never matched: the factor is now exactly monitor DPI / 96 and identical to the old layout at 100 % (a UIA dump of the 100 % layout matched the designer sizes). (4) DarkUI's `DarkTreeView` hard-coded 16 pixel expand arrows and icons and a plain-pixel `ItemHeight`; it now exposes `ScaledItemHeight`, scales indent, arrow and icon areas, draws node icons into their area, measures its nodes again on font and DPI change (the project list of the start window had its game badge on top of the name), and `FormStart` scales its own icon placement constants. Other DarkUI WinForms controls are not audited beyond what the TombIDE screens use; the checklist lists the dialogs. Floating dock windows of the old studio are not part of the new work; the new studio's floating windows follow the DPI context of their process and get `EnableModelessKeyboardInterop` with the docking item. | agent (owner delegated) |
| 2026-11-23 | T1, T23, 0, phase 5 | `TombIDE.ScriptingStudio.Next` and `Tests/TombIDE.ScriptingStudio.Tests` (phase 5 items 2 and 3, one commit because the solution file holds both entries). The new studio's root namespace is the final `TombIDE.ScriptingStudio` (assembly name `.Next`), so the rename of T23 changes the project, assembly and file names and no source file; the two studios share namespaces during the switch (no public type name is shared: the old one has `AddScriptingStudioHostComposition` and `Host/IScriptingStudioShell`, the new one `AddScriptingStudioNext` and `Hosting/`). `TombIDE.ScriptingStudio.Next` is `net8.0-windows`, `UseWPF` and `UseWindowsForms` (WinForms for the host boundary only), `Nullable` enabled (so no `#nullable` directives), `ImplicitUsings` off like the workbench projects, tabs. `TombIDE/.editorconfig` is a root file with tabs, CRLF, the using order and the brace rules of the repository style (it deliberately has no analyzer severities, so no old TombIDE project changes its build); `Tests/TombIDE.ScriptingStudio.Tests/.editorconfig` repeats it, like the one of `Tests/TombLib.Scripting.Tests`. The test project is `net8.0-windows` with WPF (views and the host boundary need STA), MSTest 2.2.10 like the others, tabs; `StaTest` is a copy of the one in `Tests/TombLib.Tests` in the studio's namespace (the existing helpers sit in other test projects that this one does not reference). | agent (owner delegated) |
| 2026-11-23 | T42, T47f, phase 5 | TombIDE NLog file (phase 5 item 4). `Program.Main` creates `TombLib.Utils.Logging` first, with level Info, `writeToFile: true` and no archive files (Tomb Editor defaults to Debug and no archives; TombIDE has no log settings in `IDEConfiguration` yet, and library debug output would fill the file, so Info; the settings of T43 can expose it later). The file is `TombIDELog.txt` next to the executable (the product name of the entry assembly plus `Log.txt`, the rule of `Logging.LogFileName`). `Logging` also sets the default culture to en-US, as it does for Tomb Editor; TombIDE has no culture-dependent parsing of user text, and its strings come from `ILocalizationService`. The `ILogger` bridge is `AddStudioLogging` in `TombIDE.ScriptingStudio.Next/Composition`: `AddLogging` with the providers cleared and NLog the only one, minimum level Trace so that NLog's rules are the only filter; the composition root of the old studio no longer registers its own `AddNLog` (two providers would write every line twice), and the new composition root takes `AddStudioLogging` from `Program`, so both studios share it. Unhandled UI thread exceptions are logged before WinForms' own dialog (`Application.ThreadException` with `ThreadExceptionDialog`, same choices as the default dialog), and `Logging` hooks `AppDomain.UnhandledException` itself. The smoke script reads `TombIDELog.txt` now (its temporary `NLog.config` is ignored once `Logging` sets a configuration in code). Tests: `StudioLoggingTests` (a library warning reaches the NLog target with its text, NLog's rule filters Debug, an exception is logged with its type, the registration leaves NLog as the only provider). | agent (owner delegated) |
| 2026-11-23 | T25, T27, T40, 2.5, 2.7, phase 5 | Hosting boundary (phase 5 item 5). The contract is its own project `TombIDE/TombIDE.ScriptingStudio.Hosting` (`net8.0-windows`, WinForms only for `Control` and `Form`, nullable enabled), referencing TombLib (for `TRVersion.Game`, because the profile catalog maps that enum, 2.7 and section 7) and TombLib.Scripting (the request records the engine integrations answer), and nothing in TombIDE.Shared (a test reads the restore result). `IScriptingStudioHost`: `Mount(Control, Form)` (the owner form handle is the dialog owner; no `Form.ActiveForm`), `RequestCloseAsync` (the async save prompt, T40), `StopAsync`, `NotifyMainWindowFocusChanged`, `NotifyHostTabActivated`, `ExitRequested` (File > Exit) and `ExternalContentChanged` (a request changed a file in the background; TombIDE answers with `IDE.ScriptEditor_IndicateExternalChange`, which the side bar already listens to, so the side bar is untouched). `IScriptingStudioHostFactory.Create(IScriptingStudioProjectSource)` takes no `IDE`. `IScriptingStudioProjectSource` has one member per row of the 2.7 table (project root, display name, script folder, engine folder and executable, `GameVersion`, main script file, language names, default language file, plugins folder, levels as name and folder); the optional binding override is a file, not a member, and the change-notification row has no event on the source: a new, renamed or removed level and changed plugins arrive as requests (item 11), because one way in is simpler than two. The new studio's host (`Hosting/ScriptingStudioHost`) owns one DI scope per project, created by `ScriptingStudioHostFactory` and initialised with the source through the scoped `ProjectScope` before anything resolves (the source is resolvable from that scope only; from the root it throws), mounts an `ElementHost` that today shows `StudioPlaceholderView` (the workbench view replaces it), and answers the close question through `StudioCloseCoordinator`, which awaits every scoped `IStudioCloseParticipant` in turn and stops at the first refusal (the documents slice will register the save prompt). Nothing blocks: `RequestCloseAsync` returns the task of the prompt. TombIDE side (`TombIDE/Hosting`, `#nullable enable`): `GameProjectScriptingSource` implements the contract over `IDE` and `IGameProject` (the only reader of the project model in the host), and `LegacyScriptingStudioHostFactory` lets the old studio answer the contract (its shell takes an `IDE`, so it requires a `GameProjectScriptingSource`; its close answer is the old synchronous `IDE.CanClose()`, the stopgap that goes with the old studio, and it relays the old `ScriptingRequestCloseMessage` to `ExitRequested`). `FormMain` takes the factory, subscribes to `ExitRequested` and `ExternalContentChanged`, and closes the way T40 says: the first close is always cancelled, the studio is asked and stopped asynchronously (a failing prompt counts as a refusal and shows an error, so unsaved work is never lost to an error; a failing stop is logged and the close goes on), then the form closes again; the restart after a script or levels folder change awaits the same question from an async handler instead of `IDE.CanClose()`. The smoke run closes the real TombIDE gracefully (one hang in six runs right after a rebuild did not repeat in five more). Tests: `ScriptingStudioHostTests` (scope per project, mount fills the container and records the owner handle, stop removes the view and disposes the scope once, an async prompt is awaited without blocking, the first refusal stops the questions, exit and focus notifications) and `HostingContractTests`. | agent (owner delegated) |
| 2026-11-23 | T23, T27, phase 5 | TombIDE switch (phase 5 item 6). The switch is the environment variable `TOMBIDE_STUDIO`: the value `new` registers `AddScriptingStudioNext`, anything else (or nothing) registers the old `AddScriptingStudioHostComposition` plus the legacy host adapter, so exactly one set of IDE and messenger handlers exists (`TombIDE/Hosting/StudioSwitch`, read in `Program.Main`). A variable and not a setting because `IDEConfiguration` lives in `TombIDE.Shared`, which gets nothing new (T27), and because the choice is made before the configuration is loaded; the default stays the old studio until the last item of the phase. The new composition registers no `IMessenger` and no `IUiDispatcherService`, so `IDE` gets none and falls back to its events (the side bar already handles that), which keeps the old messenger handlers off. Found while testing the switch: closing the form from inside its first `FormClosing` is undone by that close's own cancellation, which the new host showed at once because every await of its close question completes synchronously (the old studio always hopped through its dispatcher, which hid it; it explains the one hang of the previous item); `FormMain` now closes with `BeginInvoke(Close)` after the first close has returned. Smoke: the real TombIDE on a generated TRNG project opens, selects the studio tab and closes gracefully with both values of the variable (the new studio shows `StudioPlaceholderView`, whose text comes from the `StudioPlaceholder` section of `TombIDE.json`; the localizer trims the `View` suffix of the component name, so the section has no suffix, and a test pins the key). | agent (owner delegated) |
| 2026-11-23 | T7, 7, phase 5 | `--mcp-relay` check (phase 5 item 7). `Program.Main` is now `int Main(string[] args)`: its first statement is `AgentRelay.IsRequested(args)` (an argument equal to `--mcp-relay`, ignoring case), which returns `AgentRelay.Run()` (`CommandMcpRelay.RunAsync(AgentBridgeOptions.DefaultName)`, blocking, because an STA entry point cannot be async and no synchronization context or window exists yet), and everything else is in `Run(args)`, because the runtime loads the types a method names when it compiles it (the library guide's rule). `AgentRelay` names no UI type; `TombIDE.csproj` references `TombLib.Workbench` (neutral) for the bridge name `tombide`, which is the name phase 9 gives `AgentBridgeHost`, so the agent configuration is static. The bridge is off by default (T7), so today the relay finds nobody and exits 1 after its few seconds with a sentence on standard error; phase 9 only has to start the host. The exit code of the normal start is 0, and 1 for a non-.trproj argument (the old `void` returned 0 there too). Test: `AgentRelayStartupTests` starts the built `TombIDE.exe --mcp-relay`, lists the loaded modules after 1.5 s (no `PresentationFramework`, `PresentationCore`, `WindowsBase`, `System.Windows.Forms`, `DarkUI`, and the list must contain the MCP package, or the check proves nothing), checks that no window exists, that it exits 1 with text on standard error and nothing on standard output. The test project references `TombIDE.csproj` without its output (`ReferenceOutputAssembly=false`) so the executable is built first. | agent (owner delegated) |
| 2026-11-23 | T3, T38, T40, 2.5, phase 5 | Composition root (phase 5 item 8) and the language labels. `AddScriptingStudioNext(IUiDispatcher? = null)` registers the dispatcher with `TryAdd` (a dispatcher registered first, by the host or by the workbench, wins; without one it captures `UiDispatcher.FromCurrent()` of the calling thread, which has to be the UI thread, exactly as the old composition does, because the dispatcher refuses a thread-pool thread and a scope can resolve anywhere) and then one `AddStudio<Slice>()` extension per slice, each registering only what the slice owns, so a test composes a slice alone: `AddStudioCommands` (`AddWorkbenchCommands`: one `CommandHost` per application), `AddStudioHosting` (the host factory and the per-project `ProjectScope`) and `AddStudioLanguages` (labels and languages). Later items add their slice with one line (workspace, project state, settings, script requests). Decisions taken with the workbench review in mind: project-scoped slices are never `ICommandContributor`s, because the host resolves contributors inside its singleton factory; a project-scoped slice registers with `CommandHost.Register` when its scope starts, disposes the handle with the scope and declares its default key bindings through an `IKeyBindingContributor` (written into the `AddStudioCommands` remarks for the slices to come); handlers never assume the UI thread; the floating-window key hook is the router's `AttachFloatingWindows` with `ElementHost.EnableModelessKeyboardInterop` as its callback, one mechanism (the item that builds the docking presents it). One chord belongs to one command across both key tiers, so go to line reuses `palette.line`. The scope is validated in the tests (`ValidateScopes`, `ValidateOnBuild`). Language labels: `StudioLanguageLabels.CreateClassicScript` reads `~TombIDE.Controls.ClassicScriptFileNotFoundTooltip` (the absolute key, section `Controls` of `TombIDE.json`, the English default `{0} (file not found)`) and uses the text only when it has the `{0}` placeholder, because the localizer answers the last segment of a key it cannot find and `ClassicScriptLabels` refuses a format without the placeholder; the languages are `BuiltInScriptLanguages.Create(classicScriptHost: null, labels)`, so the TRNG dialect has no project-wide diagnostics until the ClassicScript module of phase 6 passes the host (the dispatcher and the open buffers, which only the documents slice has). The plan names a `ControlStrings` adapter that does not exist in the code; the labels function is the first piece of it and later records (find bar, palette, message box) join it. Tests (`CompositionRootTests`, `StubLocalization`, `UiDispatcherStub`): the root registers every slice and validates, each slice composes alone, a dispatcher registered first wins, scoped services are per project and the command host is one, the labels come from the localization service and keep the English default for a missing text, and a German label reaches the tooltip of a missing `#INCLUDE` through the real ClassicScript feature set. | agent (owner delegated) |
| 2026-11-23 | T17, T25, T27, 2.7, 7, phase 5 | Project model boundary and the `TombIDE.Shared` boundary (phase 5 items 9 and 10, one commit because the rules test the same files). Where the adapter sits: T40 says TombIDE implements `IScriptingStudioProjectSource` over `IDE` and `IGameProject`, so the one reader of the project model is `GameProjectScriptingSource` in the TombIDE project (host side of the contract), and the studio reads only the source: `Composition/ScriptWorkspaceFactory` turns it into a `ScriptWorkspace` (root, script folder, engine folder, `EngineExecutable`, `PluginsFolder`, the profile and `IScriptResourceLocator` over `DefaultPaths.ProgramDirectory`) and `Composition/ScriptEngineProfileCatalog` maps `TRVersion.Game` to the bundled profile (TR2 `tr2`, TR3 `tr3`, TR4 `tr4`, TRNG `trng`, TombEngine `ten`, TR1, TR1X, TR2X and TR3X `trx`, as `PathHelper.GetScriptFilePath` does today) and is, with the factory, the only studio code that names `TRVersion`. An engine without a profile (TR5, which TombIDE has no scripts for) gets the plain profile with no bindings, so its files open as plain text instead of failing the project; the profile override file of T17 joins the catalog with the language modules (phase 6). The catalog reads the bundled profiles once and throws when one has issues (a defect of the application, caught by the profile tests). `AddStudioWorkspace` registers the catalog, the locator, the factory and the `ScriptWorkspace` as scoped services, so the workspace exists only in a project scope. Tests (`ScriptWorkspaceTests`): a workspace for every `TRVersion.Game` value (the expectation table is checked against the enum, so a new engine fails the test), profile ids and bound languages per engine, the folders and executable from the source (a script folder outside the root or equal to it), the TRNG workspace has the plugins folder of the project while TR4 and TEN have none (the adapter gives a folder only when `SupportsPlugins`), the TR4 and TRNG profiles carry their dialect, a project scope resolves its workspace and the root cannot, and a drift guard classifies every member of the contract (mapped to a workspace property or read by another consumer), which is the check that the 2.7 table matches what the factory fills. Architecture rules (`StudioArchitectureTests`, un-ignored): only the factory, the catalog and the `Hosting/` folder of the studio name the project model; no file of the studio uses `TombIDE.Shared`; no file uses `PathHelper`, `GameVersionHelper`, `SharedMethods`, `DefaultLayouts` or `IDE.Instance` (new scanner rule `UsesLegacyHelpers`, with its own tests, syntax-aware like the others); and the restore results of the studio and of the hosting contract contain none of `TombIDE.Shared`, `TombIDE.ProjectMaster`, the old studio or `TombLib.Scripting.UI`. The studio does not reference `TombIDE.Shared` at all, which is stricter than the allow-list of the plan (the allow-listed adapter files sit in TombIDE). The `LuaModule_ContainsNoEngineConstants` rule stays ignored until the Lua module exists. | agent (owner delegated) |
| 2026-11-23 | T27, T33, T40, 2.5, 7, phase 5 | Script requests from ProjectMaster (phase 5 item 11). `IScriptingStudioRequests` (host contract, `IScriptingStudioHost.Requests`) has six async members that replace the `IDE.ScriptEditor_*` events for the new studio: `GetLevelStatusAsync` (the old presence checks, now a typed answer, `LevelScriptStatus`), `RegisterLevelAsync(LevelRegistration)` (the old append script plus add level string in one request, because the engine integration produces one edit for both), `RenameLevelAsync`, `AddPluginEntryAsync`, `AddNgStringAsync` and `PluginsChangedAsync` (replaces `ScriptEditor_ReloadSyntaxHighlighting`). "External change" is not a request but the host event `ExternalContentChanged` (the studio raises it after it changed files in the background; the side bar already listens to `IDE.ScriptEditor_IndicateExternalChange`). New studio: `Automation/ScriptRequestRouter` (scoped, one per project) sends status, register and rename to the `IEngineScriptIntegration` that the profile's `IntegrationId` names (found through scoped `IScriptIntegrationFactory` registrations that modules add; the bundled profiles name none yet, phase 6 does), the plugin entry and the NG string to the optional `ITrngScriptIntegration` (new interface in `TombLib.Scripting.Integration`, asked by type as T33 says), and the plugin change to every scoped `IStudioPluginsListener` in order. An engine without an integration, or without the optional interface, makes a request a logged no-op (a status request answers "nothing defined", as the old IDE did when nobody listened). Edits go to `IWorkspaceEditSink`, which the documents core implements over `WorkspaceEditApplier`; until then `UnavailableWorkspaceEditSink` refuses every edit so a request fails visibly, and an empty edit is neither applied nor flagged. The host returns the router as `Requests` and the router is deliberately not registered as the interface: TombIDE registers its own `IScriptingStudioRequests` (the relay) in the same container and a second answer made the relay forward to itself (found by smoke as a stack overflow at project open, pinned by `TheHostRequests_AreTheRouterOfItsScope_NotTheApplicationsRelay`). TombIDE side: `StudioRequestRelay` (singleton, what ProjectMaster resolves through the service locator; `FormMain` attaches the host's requests after creating it and detaches them before stopping it; with nothing attached a request is logged and changes nothing) and `LegacyScriptingRequests`, which translates each request into the old event for the old studio (`ScriptGenerator` is called there from the `LevelRegistration`, so ProjectMaster no longer generates script text: the setup and import services now return a `LevelRegistration` where they returned a `ScriptGenerationResult`). This reverses the direction in the plan text ("the host adapter translates the old events into the API"): ProjectMaster calls the API, and the old studio gets the old events from the adapter, so there is one path in ProjectMaster and deleting the old studio deletes the translation only. ProjectMaster (async per T40, no blocking): `SectionLevelList` awaits `GetLevelStatusAsync` before it builds `FormRenameLevel` (the form and `ILevelRenameService.GetInitialRenameState` take the `LevelScriptStatus` instead of two functions) and awaits `RegisterLevelAsync` after a level is added or imported (a failure is a warning dialog, the level stays added); `FormRenameLevel.button_Apply_Click` awaits `RenameLevelAsync` and closes with OK only after it, so the Apply button has no dialog result of its own any more; `PluginManager` awaits the plugin entry and the NG string one after the other when a plugin is installed, and tells the studio about a plugin change without waiting (`async void` helper with its own try and error dialog, because the list refresh must not wait). Tests (`ScriptRequestRouterTests`): each request reaches the integration or the optional interface, the edit is applied once with its description and flags the external change, no integration and no optional interface change nothing, an empty edit is not applied, the plugin listeners run in order, a refusing sink fails the request, and the project scope hands out the router. | agent (owner delegated) |
| 2026-11-23 | T5, T30, T36, T43, T46, 2.4, phase 5 | Settings schema and store (phase 5 item 12). The schema is in the neutral `TombLib.Workbench/Settings` (Tomb Editor can adopt it, T38; `TombLib.Workbench.csproj` takes a direct `Nickelony.Toolkit.Settings` reference, which `Settings.KeyBindings` brought in transitively). `SettingDescriptor<T>` follows T43 (id, category, default, title, description, scopes, editor hint, validation), on a non-generic base so the registry and the Options window enumerate descriptors without the value type; `LocalizedText` is a string-table key plus the English text (the neutral project has no localization service); `SettingScopes` is `User`, `Project` or both; the editor hints are `Range`, `Choice`, `Font`, `Color` and `Path`. A descriptor refuses a scope-less declaration, a blank id and a default that its own validation refuses. `ISettingsRegistry` takes batches that return a handle (a duplicate id throws and adds nothing; disposing removes exactly that batch, once), so a language module contributes its page while it is bound. `JsonSettingsStore` is `ISettingsStore` over `JsonDocumentStore<SettingsDocument>`, a flat JSON object by setting id through `JsonExtensionData` (so a value of a module that is not loaded or of a newer build stays in the file and is written back); it reads comments and trailing commas (a project file is hand-edited), writes atomically, carries `"version": 1` from its first write (one identity upgrade step, so a later change of the format only appends a step; nothing of an older program is read, T30), and follows the library rule that a file that could not be read is never overwritten (the write answers `Rejected` with the reason and a reload after the user fixed the file ends it). `SettingsService` is `ISettings` over the registry, the user store and an optional project store: the effective value is the project value (only when the setting allows the project scope), else the user value, else the default; a value of the wrong type, `null` for a value type, or one that the validation refuses is ignored and logged once per file, id and value, the next scope or the default takes over and the file keeps it so the user can fix it; writes validate, check that exactly one allowed scope with an existing store was asked for, and report `Saved`, `Invalid`, `ScopeNotAvailable`, `Rejected` or `Failed` instead of throwing; changes are found by comparing the effective value of every known setting before and after a write or a reload (values compare by JSON text, so lists and objects do not look changed on every read), which gives one event per changed id, none for a reload or a write that changes nothing, and `Subscribe` gives a per-setting callback; events can come from any thread (documented). Nothing blocks the UI thread: the service starts on unloaded stores (the defaults) and `SettingsLoadStep` reloads both stores when the studio is mounted, which raises the change events; for that the host runs the scoped `IStudioStartupStep`s from `Mount` without waiting (`ScriptingStudioHost.Startup`; a failing step is logged and the next one still runs; `StopAsync` cancels them and waits before the scope is disposed). Studio slice `AddStudioSettings`: `ISettingsRegistry` (singleton, with the settings of the studio core: `documents.autoSave`, off by default as T36 says and never a build trigger, and `workbench.toolbar.visible`, on, T8), the user file `<ProgramDir>\Configs\ScriptingStudioSettings.json` (`StudioSettingsOptions`, replaceable), and per project scope the project store `<root>\.tide\settings.json` and the `SettingsService`. The project store has no `prepareWrite` yet: the project state item gives it the one that creates and marks `.tide` before the first write. The Options UI over the registry is phase 8. Tests: `Tests/TombLib.Workbench.Tests/Settings/SettingsServiceTests` (21: defaults with no file, wrong type falls back and is logged once, validation refusal, project over user and the user-only setting, an invalid project value lets the user value apply, one event per changed id and none for no change, per-setting subscription, a write keeps unknown keys and carries the version, enums as text, scope checks, no project store, a broken file survives and a reload frees it, reset, the prepare step, the registry, the descriptor rules, a descriptor registered later) and `Tests/TombIDE.ScriptingStudio.Tests` (`SettingsSliceTests`, `StartupStepTests` with a `StaTest.Pump` helper because a continuation posted to the WinForms context needs a pumping thread). | agent (owner delegated) |
| 2026-11-23 | T6, T46, 2.5, 7, phase 5 | Project state folder (phase 5 item 13). `State/ProjectStateService` (scoped, slice `AddStudioProjectState`, takes the root and the script folder from the project source) is the only code that knows `<root>\.tide`: `state\` goes through `WorkspaceStateStore` built with `HideFolder = true`, `IgnoreFileContent = "/state/\n"` and `ContainerFolderName = ".tide"`, so the first write creates the folder, hides `.tide` and writes `.tide\.gitignore` once, never over an existing file, and the service never creates `state\` itself (creating it, reading and asking for paths touch no file; a `state\` folder that already exists is never marked; tests pin each). `SettingsFilePath` is `.tide\settings.json` beside `state\`, which the project settings store of item 12 now takes from the service (the store writes it, with the library's atomic writer, which creates a missing `.tide` unmarked; the marks arrive with the first state write, a project that only ever had settings keeps a visible `.tide` with nothing to ignore, which is harmless and avoids a second place that writes marks). Reads and writes are typed (`ReadAsync<T>`, `WriteAsync<T>`; JSON by reflection metadata) and never throw for the disk: a write that cannot happen (read-only project, full disk, a file where the folder should be) returns `false` and logs one warning per service however many writes fail, a state file that cannot be read returns `null` and logs once, and the next write replaces it. Restored paths: `TryResolveKey` accepts a key only when its path lies below the project root or the script folder (which may lie outside the root, or be the root), is a local path (a full path to `\server\share`, `//server/share` or `\?\` is never followed), is not inside `.tide` (`ProjectStateFolder.IsInStateFolder`, the shared exclusion, also when the script folder is the root, and ignoring case), and is not a key that leaves the root (`..\..\x`, `Script\..\..\x`); `TryGetKey` makes the key for a file (relative with slashes below the root, the full path in a script folder elsewhere) and refuses files that are not part of the project; `IsAllowed` is the one rule. A project stored under a folder that is itself named `.tide` keeps its files (only the part below the root counts). Tests (`ProjectStateServiceTests`): no file touched, the first write hides `.tide` and ignores `state`, an edited `.gitignore` survives a later write and a recreated `state`, an existing `state` is never marked, a failing write is one logged result, an unreadable file is logged once and replaced by the next write, 14 hostile keys are never followed, valid keys and keys in an outside script folder are, key mapping, the script folder as the root, the case-insensitive exclusion and the project under a `.tide` folder. The tabs and layout files, the restore of the saved arrangement and the explorer expansion are the later items of this phase and call this service. | agent (owner delegated) |
| 2026-11-22 | T1, 2.1, 2.3, phase 3 | `TombLib.Scripting.Wpf` created (phase 3, first item). Choices: (1) the host references the core `TombLib.Scripting` and the CodeKit WPF packages only, and no language: a language reaches it through `IScriptLanguage` and `LanguageFeatures`, so a language project, the engines project, the studio and `TombLib.Scripting.UI` are forbidden by architecture tests on four levels (the project file, the restore result, the compiled references read as metadata through the `MetadataLoadContext` that already loads the legacy UI, and a syntax-aware source scan for the qualified names), and a fifth scan keeps the legacy framework types that CodeKit replaced (`TextEditorBase`, `CompletionData`, ... the "never use in new code" list of this phase) out of the host; (2) `TombLib.WPF` and `DarkUI.WPF` are not referenced yet and join with their first use; (3) the tests of the host are a new project, `Tests/TombLib.Scripting.Wpf.Tests` (`net8.0-windows`, tabs, an STA thread with a dispatcher in `WpfTest`, `InternalsVisibleTo` from the host), not `Tests/TombLib.Tests`, which still references the legacy UI and changes in phase 5; the logic that needs neither WPF nor STA stays in `Tests/TombLib.Scripting.Tests` | agent (owner delegated) |
| 2026-11-22 | T47b, 2.2, 2.3, phase 3 | Language-configuration behaviours (phase 3, third item). Choices: (1) the reader is in the core, not in the host, because it is file and JSON logic with no UI (`LanguageConfigurationParser` is CodeKit.Editor, which Layer A may use), so it is tested without WPF and a second host reuses it; it never throws, a missing or invalid file gives `LanguageConfiguration.Default` and the reason, and the host logs the reason as a warning and carries on; (2) each language project ships its own `language-configuration.json` as content below `Configs/Languages/<Language>` (the place `ScriptLanguageAssets` names), because a configuration is language data and the host stays generic; ClassicScript copies the file of `TRNGScriptCompiler.LanguageService` at build time (the source of truth, T48) instead of keeping a second copy; (3) the configurations: GameFlow and TRX keep the comment and string styles of the old editors (`//`; GameFlow adds triple quotes, TRX single quotes and `/* */` for JSON5), Lua keeps `--` and adds the block comment and long strings, and the auto-closing pairs are those of the old editors, which closed `(` `{` `[` and the double quote and never the single quote (`TextEditorBase.HandleAutoClosing`; parity inventory, section 5): ClassicScript `[` and `"` only, as the language service's file has it; GameFlow none; TRX braces, brackets and the double quote; Lua all four (corrected in the phase 3 review: the first version of this row and of the TRX and Lua files kept `'`, which the old editors never closed), and the Lua indentation rules are ours (an indent after `function`, `if ... then`, `elseif`, `else`, `for ... do`, `while ... do`, `do`, `repeat` and an open bracket, an outdent before `end`, `else`, `elseif`, `until` and a closing bracket; a one-line `function ... end` or `if ... then return end` does not indent); (4) wheel zoom has no switch because the CodeKit subscription has none, so the host always installs it and the studio's zoom commands call `ZoomIn` and `ZoomOut`; the auto-closing pairs come from the file, and the old per-pair settings of WinForms (parity inventory 1b) are four switches of `ScriptEditorSettings` that only narrow the pairs of the file (phase 3 review); the TRX `AutoAddCommas` closers are a phase 6 item | agent (owner delegated) |
| 2026-11-22 | T47b, T31, 2.3, phase 3 | `ScriptEditorView` host (phase 3, second item). Choices: (1) one `UserControl` for each document, built for a language and a view id and given the document URI and the `LanguageFeatures` of its binding by `Attach`; the binding owns the providers and the view only borrows them; a CodeKit controller serves one document, so a rename builds them again: the view follows the `DocumentRenamed` event of its document view by itself, and `Attach` with the new language is the studio's call only for a rename that changes the language, which replaces the language configuration as well (phase 3 review: `OpenAsync` binds the view to the document and the coordinator in one call, `Dispose` leaves the coordinator first); (2) the commands are methods of the view that take no arguments and return what happened, declared on the neutral `IScriptEditorCommands` of the core so the studio's handlers never hold the control (phase 3 review) (`GoToDefinitionAsync`, `FormatDocumentAsync`, `ExpandSelectionAsync`, `FindReferencesAsync`, `PrepareRenameAsync` and `GetRenameEditsAsync`, `OpenLinkAtCaretAsync`, the color presentations), so the command catalog of phase 4 binds them directly and none opens a dialog; (3) what the application supplies is `ScriptEditorServices` (apply a workspace edit, show a location in another document, open a link, run a lens command, the document identity policy of the store, the logger, `ScriptEditorLabels`), every member optional: without `ApplyEditAsync` there are no code actions (nowhere to put the edit), without `OpenLinkAsync` a link is underlined and opens nothing; (4) semantic tokens are painted only when the theme gives the view an `ISemanticTokenStyleResolver`, because CodeKit has no ready resolver over a `SemanticTokenStyleSet` (upstream finding: both CodeKit samples write the same adapter); the controller options that carry tokens through typing (`Changes`, `ChangesVersionOf`) need the version bookkeeping of the document store and are left to the Lua module of the studio; (5) code lenses exist only while their setting is on, because the CodeKit controller has no `IsEnabled` (the inlay hint, color, linked editing and inline completion controllers have one; upstream finding), and inline values follow the caret line as the stopped location while the setting is on and never evaluate, since TombIDE has no debugger; (6) a language that fills `ColorPresentations` with another object than `DocumentColors` still gets its swatch picker: the CodeKit controller finds the presentations by a type test on the color provider, so the view joins the two in a small private adapter (upstream finding: the factory could take the presenter as an argument); (7) not wired, because they are not editor features: workspace symbols (`WorkspaceSymbolQuickPickProvider` is a palette mode), document symbols (outline, breadcrumbs and sticky scroll have their own items), call and type hierarchy (panes), workspace diagnostics (Problems) and the five server contracts that the studio drives; (8) the Markdown of the hover, signature help and completion tooltips is rendered with `MarkdownRenderTheme.Default` until the theme items give the view a theme, and the application sets the labels of the controls it places (the find bar `Labels`, `ScriptEditorLabels.QuickFix`) from its localization service, so the host needs no `TombLib.WPF` yet | agent (owner delegated) |
| 2026-11-22 | T46, T47b, 2.3, phase 3 | Margins (phase 3, fourth item). Choices: (1) the bookmarks, the change markers and their trackers belong to the view for its whole life, not to the session, because the tracker anchors to the text document of the editor and the session is rebuilt on a rename or a language change; the folding margin stays with the session (the CodeKit factory installs it and the item was already done) and is added after the two others; (2) the store is a seam, `ScriptEditorServices.BookmarkStore : IBookmarkStore`, and the editor knows no folder: the studio builds a `BookmarkWorkspaceStore` over the `.tide\state` store of the project state service (phase 5 owns the folder, its Hidden attribute and the ignore file), which keeps phase 3 free of a second owner of `.tide`; no sidecar is read, as decided; (3) saves go through `BookmarkTracker.SaveToAsync` (ordered, off the UI thread, so a toggle never blocks on disk and the host stays async end to end), restores through `IBookmarkStore.LoadAsync`, and a store that throws is logged as a warning and never fails the editor; (4) a restore is not a change: it never saves (restoring into a text shorter than the stored lines would otherwise delete the stored bookmarks), and it is dropped when the user toggled while it loaded or when the document was replaced, so the user wins; (5) a view that is bound before its document is opened (the order of the coordinator is phase 5) restores again on the first `SavedTextChanged` of its document view, because a restore into an empty text finds no lines; (6) a rename keeps the in-memory bookmarks and stores them under the new URI, and the studio moves the stored entry of the old one with `TryRename`, as it does for closed documents (the sample does the same), because `TryRename` of an unknown old entry deletes the new one; (7) clear-all keeps its Yes/No prompt through `ScriptEditorServices.ConfirmAsync` (a `Func<string, Task<bool>>`, the question is `ScriptEditorLabels.ClearBookmarksPrompt`), and without the callback the command clears nothing, because commands never open a dialog (section 7) and a destructive command that cannot ask must not run; it asks even when there are no bookmarks, as WinForms did; (8) next and previous put the caret at the end of the bookmarked line, as `TextEditorBase` did, and wrap through `AdjacentBookmarkLineResolver`; (9) the change markers follow the saved text of the document view (`UnsavedChangesTracker.Follow`), so no studio code sets a baseline, and a view that never opened through the store keeps every line marked, which is only the standalone case; (10) CodeKit gaps: none found. Tests in `Tests/TombLib.Scripting.Wpf.Tests/ScriptEditorMarginTests.cs` | agent (owner delegated) |
| 2026-11-22 | T14, T47b, T47f, 2.3, phases 3 and 5 | Breadcrumbs and navigation history hooks (phase 3, fifth item). Choices: (1) the breadcrumbs and the sticky scroll share one `DocumentSymbolController` (the `SymbolFeature` of the session), so the language's symbol provider is asked once for both, and the outline pane of phase 7 keeps its own request path; (2) the bar is the view's, not the session's, because the layout belongs to the view (a row above the editor); the session fills it and a session that is disposed or has no symbols leaves it collapsed and empty, so a rename to a language without symbols does not leave a stale path; (3) the bar shows by default (`ScriptEditorSettings.Breadcrumbs = true`, section 4 lists the bar), applied live; (4) the history is the workbench's (phase 5, one for the window) and arrives as `ScriptEditorServices.NavigationHistory`, not as a method the studio calls for every view, so a view built without a history costs nothing and a view built with one is reported from its first `Attach`; (5) the editor-side hook is the CodeKit `NavigationHistoryObserver`, exposed as `ScriptEditorView.NavigationObserver` instead of wrapped in view methods, because the workbench needs exactly its members (`CreateLocation` for each `Begin...` call, `HandleActivated`, `ReportsTextChanges`, `DocumentUri`) and a wrapper would only forward them (AGENTS.md: no forwarding members); the observer also attaches the history to the editor, so `GoToDefinitionAsync`, the other go-to commands and the Ctrl+click record their jumps with no host call; (6) `ScriptEditorView.ShowLocation(NavigationLocation, focus)` is the one new method, because applying a location needs the `CodeEditor` of the view (selection, caret, scroll), which the workbench does not hold; (7) the first view of a document must be the only one that reports its text changes (library rule): the workbench sets `ReportsTextChanges` on the others, as the sample does; (8) CodeKit gaps: none found. Tests in `ScriptEditorNavigationTests.cs` and `ScriptEditorSymbolTests.cs` | agent (owner delegated) |
| 2026-11-22 | T47f, 2.3, phase 3 | Sticky scroll (phase 3, sixth item). Choices: (1) it lives in the `SymbolFeature` next to the breadcrumbs, over the one shared `DocumentSymbolController` (decision of the breadcrumbs row), so the provider is asked once and the two features cannot disagree about the symbols; (2) the setting is on by default (`ScriptEditorSettings.StickyScroll = true`), because the phase 8 item lists sticky scroll beside inlay hints and code lenses and says only those two are off by default; the library itself pins nothing until a host calls the factory, so the default is this host's choice and one record initializer to change; (3) a toggle disposes and recreates the controller (disposal removes the strip from the text view) instead of hiding the strip, so an off feature costs no layer and no scroll handler; (4) the library defaults stay (at most five headers, `StickyScrollControllerOptions.Default`), with no setting for the count, since phase 8 asks for a toggle only; (5) what is pinned is the language's choice through the ranges of its symbols: ClassicScript (sections) and Lua (language server symbols) answer them, TRX and GameFlow do not, so those two get neither sticky headers nor breadcrumbs until their language items add a provider (a phase 6 consequence, recorded as a sub-item of the TRX module); the host has no per-language scope rules, as T17 asks; (6) the tests use a fake provider and a long script, not a real language, because the host is generic (T17 and the architecture tests); (7) CodeKit gaps: none found; the strip colors are `LanguageFeaturesResourceKeys` brushes for the theme bridge. Tests in `ScriptEditorSymbolTests.cs` | agent (owner delegated) |
| 2026-11-22 | D2, T31, T48, 2.3, phase 3 | Highlighting (phase 3, seventh item). Choices: (1) a grammar is a file next to its language (`Configs/Languages/<Language>/`), read once and shared by the editors of the language (`ScriptGrammarCache`, re-read when the write time changes); one that cannot be read is logged as a warning and the editor shows plain text, never fails; (2) the ClassicScript grammar is the generic one of the language service, linked at build like its language configuration; a new mnemonic or constant needs no grammar change and the exact colours come from the semantic tokens; (3) GameFlow and TRX keep keyword lists in their grammars (a generic JSON5 grammar cannot tell a collection from a property from a constant), generated from `GameFlowDefinitions.json` and from the schema the way `TRXGameFlowSchemaService` derives them, and pinned by drift tests that name the missing and the extra keywords; (4) the TRX grammar improves on the regex rules: a collection or property keyword colours only as a key (followed by a colon, quoted with either quote or bare), a keyword used as a value is a plain string, strings end at the end of their line while typed (an unfinished string never swallows the file), escapes are `constant.character.escape`, block comments span lines, numbers are `constant.numeric` like `true`/`false`/`null` (the old scheme left numbers uncoloured; this is the scope table's "Values"); (5) GameFlow keeps the old behaviour (sections, special properties and properties at the line start with their colon, constants anywhere, every word character a value) plus `/* */` block comments, scoped `comment.block.gameflow`, which the four converted TombIDE themes that colour GameFlow now list beside `comment.line.gameflow` (README table updated); (6) the editor is hidden (opacity zero, so layout, focus and input stay) when one insertion of 16 KiB or more makes at least half of the text, which is the load of a document (the document view replaces only the lines that differ), and shown when every line on show and the caret line are tokenized, after one forced re-layout, with a 500 ms timer as the floor so a grammar that never finishes cannot leave it blank; typing and small edits never hide anything; the size threshold exists because a smaller script tokenizes in a frame or two, so there is no flash to hide and a hide would be the flicker; (7) the TextMate session starts with the first text of the document, not with the view: CodeKit preview.58 loses the tokens of the first line when the text of an empty document is replaced within the first milliseconds after `Start` (30 of 50 loads in a pure CodeKit repro; later starts and delays of 30 ms are fine), so the host never starts a session on an empty document; upstream finding for the CodeKit pass; (8) `ScriptEditorView` also calls `EditorSurface.ApplyStyle` (the editor takes its colours from the theme keys, which the application writes with `EditorThemeColorApplier`) and exposes `Theme`; (9) the test script and the viewport check follow the D2 spike (a frame counts as unhighlighted when a line on show has no element coloured by the theme); the tests were run with the hide switched off to prove they fail without it (2 to 4 unhighlighted frames) | agent (owner delegated) |
| 2026-11-22 | D2, T48, 2.3, phase 3 | Typing latency check (phase 3, eighth item). Measured on the real host with the generic ClassicScript grammar and the language service's semantic tokens: 3 runs of 200 keystrokes in the middle of a 5k-line script; keystroke to final colours, pooled median / p95 / max: Debug 21.8 / 46.3 / 63.2 ms, Release 15.3 / 37.1 / 85.2 ms; no keystroke above 250 ms, so the generic grammar ships. The spike's 4.9 s stall did not reproduce (6 runs) and its raw data points to a stall of the machine in one process (render pass, not the tokenizer; the edited line is tokenized in 0.3 ms median); no code cause found. Choices: the check is an opt-in test (`TOMBLIB_SCRIPTING_PERF=1`), not part of the normal run, because a 250 ms limit on a loaded developer machine would fail at random; "final colours" is the frame after the last of the first frame, the grammar tokens of the typed line and the published semantic tokens of that text version, which is what the spike called final colours plus the new semantic layer; the measurement uses a throwaway style resolver in the test because the product resolver is the token resolution item | agent (owner delegated) |
| 2026-11-22 | T31, 2.3, phase 3 | Theme catalog (phase 3, ninth item). Choices: (1) the catalog is an immutable list that a read replaces (bundled themes in manifest order, then the user's by origin and label), not a `ThemeCatalog<TTheme>` of the toolkit, whose ordering by name and one-name lookup do not fit a list grouped by origin with stable ids; (2) the manifest's `uiTheme` is the kind (passed to `ColorThemeReader`), so Tokyo Night Light, which declares `dark` upstream, is light; (3) the application theme picks the default through a boolean (dark for DarkUI Dark, Black and Classic, light for DarkUI Light), because the host does not reference DarkUI.WPF; the manifest names the two defaults and a missing one falls back to the first theme of that brightness, so the catalog never has no default unless it is empty; (4) the whole bundled folder is read when the catalog loads (17 themes, tens of milliseconds), so a theme that cannot read is skipped at list time as the item asks, not on first use; the studio loads it off the UI thread; (5) the folder ships to `Configs/Themes` with the licence files (the MIT licences ask for the notice to travel with the themes) and without the README; (6) the files of the manifest may not leave the folder; (7) the theme files that the old schemes were converted to are unchanged except that the four that colour GameFlow also list `comment.block.gameflow` (highlighting row) | agent (owner delegated) |
| 2026-11-23 | T31, 2.3, phases 3 and 8 | User themes (phase 3, eleventh item). Choices: (1) the folder is the application's to place (the user settings directory, phase 5/8); the service takes its path, so the host knows no settings layout; (2) top-level files only, so an extension's own folders never double-list; a `.json` is a theme when the reader accepts it, with no sniffing for other JSON, so a non-theme file gives the reader's issue or an empty theme rather than being guessed at; (3) a `.vsix` is unpacked (the reader reads includes from disk) into a folder named by file name, size and write time, once, and never into the watched folder; entries outside `extension/` are not extracted, an entry that would leave the target folder fails the whole archive (it is hostile, not merely irrelevant), and 64 MB unpacked is the limit; (4) ids are `user.<file>` and `user.<vsix>.<label slug>`, so a user theme can never take a bundled id and a rename of the label inside an extension changes the id (stored selections then fall back to the default, which is the same as a removed file); (5) `uiTheme` of an extension entry is the kind as in VS Code, defaulting to `vs-dark` when absent (VS Code does the same); (6) reading is debounced 400 ms after the last file event and only the user's files are read again; events are raised on the synchronization context of the caller of `StartWatching`; (7) the Options page is phase 8: this item gives it `Catalog.Issues` with file, line and column | agent (owner delegated) |
| 2026-11-23 | T23, 2.3, phase 3 | Enforcement of "never use in new code what CodeKit covers" (phase 3). Choices: (1) it extends `EditorHostArchitectureTests` (the host source rule and the compiled-reference rules were already there from the first step) instead of adding a second class: the list grew from the 11 types the checklist names to the 32 of the whole item (the per-language editor classes and their configurations, and the color scheme classes and providers of `TombLib.Scripting.UI`), and the same scan (qualified legacy namespace, listed identifier, project references) now also covers `Tests/TombLib.Scripting.Wpf.Tests`, which is new code too; (2) the scan matches identifier tokens, so a new type that reuses one of these names is refused as well: until phase 5 deletes the legacy UI the names are reserved for it, and the list goes with it; (3) a typo in the list would hide a violation, so `LegacyTypeList_NamesOnlyTypesTheLegacyUiDeclares` reads the declared types of the legacy sources and is inconclusive once the folder is gone (T23); (4) the other new projects (`TombLib.Workbench*`, the new studio) do not exist yet and join the scan with their creation items | agent (owner delegated) |
| 2026-11-23 | T47b, 2.3, phase 3 | Editor tests (phase 3). Choices: (1) the hover is reachable from the keyboard: `ScriptEditorView.ShowHoverAsync` (VS Code's "Show Hover", Ctrl+K Ctrl+I for the command catalog of phase 4) asks the provider at the caret and shows it with the diagnostic there, because the pointer path of the CodeKit controller reads the real cursor and cannot be driven by a test, and because a hover that only a mouse can reach is an accessibility gap; the request is cancelled by a newer one and by a disposal, an answer that arrives after the caret moved is dropped, a failing provider is logged as a warning and the diagnostic is still shown; `HoverFeature.BuildContent` is internal so the test reads what the popup says; (2) pixels, not geometry: a squiggle, a fade and a highlight are tested by rendering the text view and comparing it with a rendering without them; the faded and struck-through tags are measured as ink in the text band of the range (a split of the text into runs moves the pixels of the words beside it, so any-pixel-differs is the wrong test) and the squiggle in the band under it; (3) Tab before the list has selected its best match only closes the list and inserts nothing: the engine selects when the dispatcher is idle, a moment after the list opens, so the tests let the dispatcher run before pressing Tab. Upstream finding for CodeKit (a human cannot press Tab inside that moment, so it is not a defect of the host): a Tab that arrives before the first selection swallows the key; (4) undo across store edits is tested with the real document store, coordinator and `WorkspaceEditApplier` and no history tracker (the recorder and the tracker are the phase 5 composition), which shows the edit of the store enters the one undo history of the editor as one step in the order it happened; (5) Ctrl shortcuts and the wheel read the real modifier keys, so they are not tested through the host: the F3 and Escape keys of the find bar are | agent (owner delegated) |
| 2026-11-23 | T23, 2.3, phase 3 | Test isolation of the WPF `Application` (phase 3, requested after the dock tests of the main branch skipped in a full run). Cause: `ScriptingPhase0CompositionTests` and `WorkbenchCollaboratorLifecycleTests` took `Application.Current ?? new Application()` for the DarkUI dictionaries on their own STA test thread; the application stays the `Application.Current` of the process when that thread ends, with no thread to run it, and a later test that finds it has to skip (the `PumpDispatcher` check of `StudioAvalonDockHostViewTests`; they pass alone). Choices: (1) `WpfTestApplication.Ensure()` (in `Tests/TombEditor.Tests/ScriptingStudio`) owns the one application on a background STA thread that runs a dispatcher for the life of the process, with explicit shutdown mode, and both tests take it from there; it throws a message that names the cause when it finds an application of a finished thread, instead of leaving the next test to skip; (2) the tests keep adding and removing their dictionaries from their own thread, as before, because `Application.Resources` takes no thread check and the dictionaries are created by the thread that uses them; (3) the dock tests themselves (a branch of the studio dock work, not in this branch) need no change: their check passes once no dead application is left; (4) `Tests/TombLib.Scripting.Wpf.Tests` had no such test (no test creates an `Application`), so it gets the guard and not the fix: `WpfTest.Run` fails a body that leaves an application on its own dispatcher, with a message that points to the shared helper, which the project links from the studio tests; (5) not reproduced as a hang: the old way ends the test thread cleanly and a later frame still runs, so the observable hazard is the dead-thread application that the skip check finds, which is what the new tests assert is gone | agent (owner delegated) |
| 2026-11-23 | T47b, T48, 2.2, 2.3, phase 3 | Exit tests of the editor host (phase 3). Choices: (1) one automated STA test for each language, plus one that types a ClassicScript command, in `ScriptEditorLanguageTests`: ClassicScript (the TRNG dialect with a `ClassicScriptLanguageHost`, so its diagnostics are the compiler that runs in the process, over a project of the shared `NgProjectFixture`), GameFlow and TRX run their real language objects, and Lua runs the real `LuaLanguage` over a fake provider (`FakeLanguageServerFeatureProvider`, linked from `TombLib.Scripting.Tests` instead of copied) because the real server is a process that is not in the test output; `LuaLanguage`'s constructor that takes the provider factory is internal, so the Lua project makes it visible to the tests project; (2) the squiggle check compares the ink under the diagnostic with a second view of the same text whose features have no diagnostics, because a pull provider has answered before a picture without its squiggle can be taken from the same view; (3) finding: `ClassicScriptCompletionProvider` returned nothing unless the request carried one of its three custom contexts (`EmptyLine`, `Contextual`, `Word`), which only the completion session coordinator of the legacy editor sets, while the generic host asks with an invoked request (Ctrl+Space, a typed word) or a trigger character, so completion could never have worked in the new editor. The provider now resolves such a request from the caret: before the first `=` of the line the commands, sections and directives (the kernel filters them by the typed word), after it the contextual items (ENABLED, DISABLED, flags) and then the mnemonic words; string sections stay empty; the three custom contexts and the legacy editor are unchanged; 6 provider tests. Not ported, and a sub-item of the ClassicScript module in phase 6: the file name completion of `#INCLUDE "` of the coordinator (it needs the path of the document and a directory scan); (4) `ScriptEditorHarness` is a test that opens a window by hand when `TOMBLIB_SCRIPTING_HARNESS=1` and never in a run, so no tool project is added; its editors are unthemed, because the theme bridge is phase 4 and the token resolution item is open | agent (owner delegated) |
| 2026-11-23 | T44, D2, T47b, 2.3, phase 3 | Packages move to `1.0.0-preview.61` (the CodeKit gaps that the phase 3 host reported: `ThemeSemanticTokenStyleResolver`, `TextRunStyleCache`, `DocumentColorControllerOptions.PresentationProvider`, `CodeLensController.IsEnabled`, `WheelZoomSubscription.IsEnabled`, the TextMate first-line fix; preview.59 and .60 are superseded). Adopted: (1) the host's private `JoinedColorProvider` is gone, `DocumentColorFeature` passes the presentation provider of the language in `DocumentColorControllerOptions.PresentationProvider` (null still asks the color provider when it implements the interface, so a language that answers both from one object works as before); (2) the code lenses are created once with the session when the language has a provider and `ApplySettings` sets `CodeLensController.IsEnabled`, like the inlay hints, instead of creating and disposing the controller on each toggle (the controller is kept, the provider is not asked while off); `ScriptEditorSession.CodeLenses` is now non-null for a language with a provider whatever the setting says, so the tests read `IsEnabled`; (3) `ScriptEditorSettings.WheelZoom` (on by default, applied live) drives `ScriptEditingBehaviors.IsWheelZoomEnabled` over `WheelZoomSubscription.IsEnabled`; the zoom commands keep working while the wheel is off, because they are not the wheel; (4) the workaround for the TextMate first-line race is removed: `SyntaxHighlightingFeature` starts the session as soon as it has the grammar, on the empty document, and no longer waits for the first text. Proof: `Load_RightAfterTheViewWasCreated_ColoursTheFirstLine` (40 loads that replace the text of the empty document at once; it failed 30 of 50 on preview.58) passes, and `ScriptHighlightingTests` (the 5k-line and the caret-at-line-4000 loads show no unhighlighted frame, typing is coloured in the first frame) passed five runs in a row and three full runs of the project. The shared-output guard tests pass unchanged: preview.61 does not change a transitive `System.*` or `Microsoft.Extensions.*` version of the host | agent (owner delegated) |
| 2026-11-23 | T31, D2, T48, 2.2, 2.3, phase 3 | Token resolution (phase 3, item 10). Choices: (1) the host's own resolver, not the sample one: ClassicScript has token types of its own (`ngCommand`, `constant`), which no VS Code theme names, so the theme's `semanticTokenColors` cannot be the only source; the resolver asks them first (a theme may restyle one type, and Lua depends on them) and falls back to the scope of the type through the token rules, which every theme has (T31: any theme works); (2) the scope map is a core interface on `IScriptLanguage` as a default member (`SemanticTokenScopes`, null by default), so the host stays language-free and the four languages and the fakes needed no change except ClassicScript; the scopes themselves stay in `ClassicScriptSemanticTokenScopes`; (3) the view owns the resolver and a theme change only redraws (the colorizer asks the resolver for each line), so the application sets `Theme` and nothing else; `SemanticTokenStyles` stays an override and no theme means no semantic paint, as before; (4) the goldens are data (`OldSchemeGoldens.json`, extracted once from the old scheme files with the CSS names resolved) and not a reading of the legacy project, so the tests survive its deletion (T23); the old Lua behaviour is the old rules through the same TextMate resolver, because a rule without a font style inherits it from a broader rule, as in VS Code; (5) "distinct colours" holds for every bundled theme but NG Center, whose old scheme was black everywhere except the comments (bold and italic tell the categories apart there: tested), and the three converted themes that had only a Lua scheme got ClassicScript, GameFlow and TRX rules from their Lua palette (keyword colour for sections, function colour for commands, and so on) because their ClassicScript text otherwise fell back to the plain colour; (6) deviations from the old editors, kept on purpose: a read-only Lua variable is the Constant colour (the old resolver gave it the Variable colour; the converted theme followed the VS Code convention), the ClassicScript `//` comment is coloured as a comment (the old regex rules left it plain; the generic grammar tags it), and the old bold of the `>` line-continuation key is lost (the scope is shared with the NG commands, which were not bold); (7) the typing latency test uses the product resolver now (3 runs, same pass: no keystroke above 250 ms) | agent (owner delegated) |
| 2026-11-23 | T23, phase 3 | The uncoloured documents of the old studio (found by the smoke run of the "verify the current WPF studio" item) are not a regression of this branch: a copy of the main branch build, run with the same smoke script, shows the same plain text in the TRNG and the TEN project. Cause for ClassicScript, GameFlow and TRX: the old highlighters parse the scheme colours with `ArgbColor.TryParse`, which reads `#hex` only, and the default schemes (VS15, NG Center) use HTML names; Obsidian, which is hex, colours. The old Lua editor is plain in the main build too, cause not isolated. Not fixed: both predate the branch and go with `TombLib.Scripting.UI` (T23); the new host reads the converted themes (hex) and shows the colours; phase 3 review: the three `ParseColor` lines now use `ScriptingColorParser` (HTML names and hex), with a test for each highlighter, so the default schemes colour in the current studio; the old Lua editor stays uncoloured and its cause is still not isolated (read, not run: the grammar path, the hex theme JSON and the string colours of the rules are fine), which needs a run of the old studio and goes with `TombLib.Scripting.UI` (T23) | agent (owner delegated) |
| 2026-11-23 | T47b, T31, 2.2, 2.3, phases 3, 5, 6 and 8 | Phase 3 review (`5b8195a34..64b5d116f`): 31 findings of the host side (the review has 32; #23 is about the LanguageServer branch), fixed in `882130e74` (host API: 1-5, 8-10, 18, 20-22, 29, 30, 32), `5b1fa48b4` (6, 24), `456728d29` (11-15, 27, 29), `eec9d32c8` (17), `bb0d47a3d` (19), `c5a17a493` (25, 26), `16a8ad792` (the T23 `ParseColor` fix of the current studio) and this commit (28, 31 and the plan). Choices: (1) plain text is a language, `PlainTextLanguage` in the core, and `ScriptLanguageAssets` has optional files (`None`, `ResolveGrammar`, `ResolveLanguageConfiguration`), so no fake language and no warnings; (2) `ScriptEditorView.OpenAsync(coordinator, uri, features)` is the one call that binds the view to the document and the coordinator; a rename in the store is followed by the view itself through `DocumentRenamed` (one place), a rename to another language is the studio's `Attach` with the new language, `Dispose` detaches from the coordinator before it removes anything, and `Attach` asserts in debug builds that its URI is the one of the opened document view; (3) `IScriptEditorCommands` is in the core (`TombLib.Scripting.Editing`, neutral CodeKit types only; `Toolkit.ColorSpaces` joins the Layer A list for `RgbColor`), the view implements it, and a test keeps UI types out of it; (4) `CommentLines` and `UncommentLines` put the delimiter at each line's own indentation and leave blank lines alone, as WinForms; deviation kept on purpose: the CodeKit default writes one space after the delimiter and removes it again (WinForms wrote none); the toggle stays as an extra command at the smallest common indentation; (5) host settings are the old ones the editor owns (font family and size, undo size, word wrap, line numbers, current-line highlight, visual spaces and tabs, autocomplete, live error underlining, four auto-closing switches) with the old defaults (Consolas 16, undo 256, line numbers and the current line on, which the host did not show before); each applies live: autocomplete off removes the completion controller (so Ctrl+Space is off too, as in the old Tomb1Main and GameFlow editors), live error underlining off asks the diagnostics provider nothing (no squiggles, no diagnostic in the hover, no quick fixes), a switch only narrows the pairs of the language configuration, and a font size change keeps the zoom level; `ZoomLevel` is a percentage of the font size of the settings, with `ResetZoom` and `ZoomChanged`; studio-owned and language-owned settings are listed in the plan (the theme, the ClassicScript `Tidy_*` options, the section separators, TRX `AutoAddCommas`); (6) the semantic-token fallback keeps the grammar colour: the style is what differs from the root scope alone, per attribute, as VS Code leaves the TextMate colour (a rule that gives the scope exactly the default style cannot be told from none); (7) theme service: reads are serialized by one lock in the order they start (a sequence number is not needed then), a failing read or handler is logged and never reaches the timer thread, the caps are 2,000 entries and 64 MB declared (public constants, checked before anything is written), the default extraction folder is `Cache\ThemeExtensions` beside the themes folder (phase 5 may pass its own), a marker records the file count and size so a folder that a cleaner emptied in part is unpacked again, an unpacking goes to a staging folder that moves in whole, only folders this loader made are deleted, and a repeated user theme id is an issue; (8) auto-closing keeps the old pair sets only (no `'`), and the CodeKit rules about the character after the caret stay (the old editors closed `(` `{` `[` unconditionally; deviation kept on purpose); (9) `HoverDelay` applies live by replacing the pointer controller, because the library takes the delay when it creates it. Not fixed, and why: #7 (no guard test, optional: no language with its own token types exists besides ClassicScript, which has its map; D9 adds the test with its first one), #16 (includes of a dropped theme are not confined, documented in the loader: the CodeKit reader has no option, the file is the user's own and is only parsed as a theme), #22 partly (the hidden editor still uses `Opacity`: nothing else styles it, and the timeout path is tested now), #26 partly (the delays the review named are gone; the remaining `SettleAsync` calls of the folding, margin, session and highlight tests wait for a debounce timer that has no signal to wait on), #25 partly (the 250 ms measurement stays opt-in, a one-second smoke variant always runs). Moved to later phases: TRX `AutoAddCommas` and the ClassicScript section separators (phase 6), the editor settings page and `Tidy_*` (phase 8) | agent (owner delegated) |
| 2026-11-23 | T31, phase 3 | What the Lua goldens represent (phase 3 review #28): the ClassicScript, GameFlow and TRX values of `OldSchemeGoldens.json` are those of the WinForms scheme files, and the seven Lua schemes are the Lua themes of the WPF branch (`TombLib.Scripting.UI`, commit `4511db533`), because the WinForms Lua editor had no schemes, only a fixed XSHD (parity inventory section 5). T31 adopted those themes as the reference for the colours of Lua (the converted themes carry their rules and the rules of the old Lua semantic resolver), so the Lua goldens deliberately stand for the WPF-branch themes and not for WinForms; the source text of the golden file says so | agent (owner delegated) |
| 2026-11-23 | T44, T31, phase 4 | Packages move to `1.0.0-preview.62` (the consumer-reported CodeKit gaps: the completion Tab/Enter race, emitted WPF context menus that take the implicit `ContextMenu` style, library text blocks that bind their foreground and so no longer lose to a host implicit `TextBlock` style, the AvalonDock presenter's `AttachWindow` for restored floating windows, an `Lsp.Provider` timer fix; no public API change). Removed because preview.62 makes them unnecessary: the by-reference `ContextMenu` style that `WorkbenchSurfaceEmitter.CreateContextMenu` applied to the library's private subclass (the library now applies it itself; the test reads the style of the opened menu), and the two implicit `TextBlockForeground.Inherit` styles that the theme bridge added for `QuickPickBox` and `FindBar` (and their test); `TextBlockForeground.Inherit` stays for our own templates. Proof: `ThemeRenderTests` (`TheQuickPickBoxReadsOnEveryTheme`, `ThePaletteWithAnActiveRowReadsOnEveryTheme`, `TheFindBarReadsOnEveryTheme` and the rest, on Dark, Black, Light and Classic) pass unchanged, with their contrast checks, after the removal | agent (owner delegated) |
| 2026-11-23 | T38, T3, T44, T47f, 2.4, 7, phases 4, 5 and 9 | Phase 4 review (4511db533..46213a095): 26 findings; fixed in `816d462d3` (preview.62 and the workarounds it removes), `a0e29c019` (the API findings 1, 2, 5, 6, 7, 8, 9, 10, 11, 12, 17, 18, 21, 23, 24 in the workbench libraries), `f1a5323c7` (3, 4, 14, and 25 in one of its files) and `cbc640815` (16, 19, 20, 23 in DarkUI, 25), and in the docs of this commit (26, the plan texts of 3, 5, 13, 14 and 15). Not fixed, and why: #15 (Tomb Editor on Black, Light and Classic) needs the owner's eyes: nothing is ticked for it, and the four-theme check of Tomb Editor (menus, toolbars, numeric spinners, dock buttons, auto-hide side tabs and flyouts) is now part of the owner re-check line of the D1 follow-ups; #13 (the FindBar and QuickPickBox fixes reach only controls without a style of their own) lost its cause, because preview.62 binds the foreground of the library text blocks and the bridge no longer styles those two controls, and rendering the find bar as the editor view hosts it on all four palettes is added to the phase 5 "Workbench view" item, since the editor view is not hosted in the studio yet; #18 needed no code change: the walk of `EditorKeyScope` already crosses a popup (a test with a focusable element in an open `Popup` inside a marked editor passes on the old code, so the review's suspicion did not hold and the test stays as a guard); #22 is a statement and needs nothing; the null guards of the phase 5 part A code (`TombLib.Workbench/Settings`, `TombIDE.ScriptingStudio.Next`) are not swept, because they lie outside the reviewed range and belong to that slice's own review (finding 23 covered the phase 4 projects, the DarkUI dock helpers and the old studio host view). Other choices: #6 moves the English out of the neutral workbench (`RejectionNotice` became the raw `RejectionReason`, `AgentBridgeStartResult.Message` is technical detail only and the studio words the sentence from the outcome, `PaletteCommandLabels` carries the titles, the category and the unavailable reason with English defaults); #7 `AgentBridgeHost` is `IDisposable` too (the synchronous stop blocks on a pool thread so a UI context cannot deadlock it; `DisposeAsync` stays the preferred path); #8 the approval prompt asks one question at a time (a `SemaphoreSlim` awaited with the token of the call, so the approval timeout covers the wait); #9 `WorkbenchMessageBoxService` takes the dispatcher from its options, then `Application.Current`, then the dispatcher the calling thread already owns, and throws `InvalidOperationException` when there is none (that last branch is not unit-tested, because `Application.Current` exists in the whole test process); #10 the new type is `WorkbenchMessageBoxService` with `WorkbenchMessageBoxServiceOptions`; #11 a failed key bindings load is not cached and a caller's token stops only its own wait; #12 a change of the palette modes waits until an open palette closes (a pending rebuild is applied at once when the user opens a mode) and the recents live in a host-owned in-memory store when there is no file; #14 the two D1 host tests ran in the last full run (TombEditor.Tests 450, none skipped, after the phase 3 isolation fix), the restored-window case now waits for the real `Loaded` and a dead `Application` fails the test instead of marking it inconclusive; #16 the networking rule reads the direct references of `Nickelony.Toolkit.Commands.Mcp` too and the rule says "direct references" (`ModelContextProtocol.Core` references `System.Net.Http` for its client transports, which is not read); #17 an out-of-range time limit is `InvalidOptions`, a stop after a fault is logged, and a start while the old bridge is still stopping answers `StillStopping` and never `NameInUse`; #19 the always-transparent Classic hover rectangle and its trigger are gone from the Button and ToggleButton templates; #20 the flyout constants are doubles and the measure comment says it is a rough lower bound; #21 the exit test asserts that the key fell through and the 3:1 contrast floor is a named constant (`ThemeTestKit.MinimumContrast`: the WCAG level for large text and UI parts; normal text is 4.5:1, the muted, error and info tokens and the selected-row text are held to 3:1 only, and raising the bar is the owner's call); #24 `WorkbenchIconFactory` takes an `ILogger<WorkbenchIconFactory>`; #25 the two test files end with a line feed (their committed blobs were CRLF with a bare CR at the end, so the diff of one of them shows every line); #26 the plan texts (7.1 versions, 2.4 names, section 7) and the `Directory.Build.props` comment (one version for each package, not for the family; TombIDE resolves `Microsoft.Extensions.Configuration.Abstractions` 8.0.0 through `NLog.Extensions.Logging` beside the 10.0.13 packages). Counts (Debug x64): TombLib.Tests 529, TombLib.Scripting.Tests 1285 (+1 skipped), TombEditor.Tests 450, TombLib.Scripting.Wpf.Tests 346 (+2 skipped), TombLib.Workbench.Tests 208 (+1 manual harness), TombIDE.ScriptingStudio.Tests 71, WadTool.Tests 7, SoundTool.Tests 13. TombIDE smoke (old studio and `TOMBIDE_STUDIO=new`), Tomb Editor, WadTool and SoundTool: all start, respond and close with exit code 0 | agent (owner delegated) |
| 2026-11-23 | T3, T38, T40, 2.4, 2.5, phases 4 and 5 | Dispatcher by default (phase 4 review #1). `AddWorkbenchWpf` registers `IUiDispatcher` with `TryAdd`, as an adapter over `Application.Current.Dispatcher` (the dispatcher of the application and not of the resolving thread, because a scope resolves on any thread; it falls back to `UiDispatcher.FromCurrent()` when there is no `Application`). The phase 5 composition root keeps its own `TryAdd` (`AddScriptingStudioNext` captures the UI thread at composition, or takes the dispatcher the host passes): both use `TryAdd`, so whichever runs first wins and there is one registration, never two (a test counts the descriptors). `CommandHost` therefore runs handlers on the UI thread by default and exposes `HasDispatcher`; `KeyBindingService` raises `BindingsChanged` through the same dispatcher and `WorkbenchSurface` also posts the refresh of a rebinding to the dispatcher it is given, because the emitted controls are updated there; `AgentBridgeHost.Start` answers `NoUiDispatcher` over a host without one, since an agent's command would run on a bridge thread. Tests: `AddWorkbenchWpf_GivesTheCommandHostTheDispatcherOfTheApplication` (resolved from a pool thread), `AddWorkbenchWpf_KeepsADispatcherTheHostRegisteredFirst`, the surface tests with a queueing dispatcher, `StartRefusesWithoutAUiDispatcher...` | agent (owner delegated) |
| 2026-11-23 | T38, 2.4, 2.5, phases 4 and 5 | Contributors and project scopes (phase 4 review #2). Decision: contributors stay singletons for the commands that live as long as the application, and a slice that lives for one opened project registers through `CommandHost.Register` handles; both rules, and "declare the keys of every command up front", are in the XML docs of `ICommandContributor`, `AddWorkbenchCommands` and `AddKeyBindingContributor`, and in the phase 5 composition item of the plan. `ICommandContributor.CreateCommands` now takes an `ICommandStateNotifier` (the host passes itself), so the normal need of a contributor, `RaiseStateChanged` for the availability of its commands, never resolves the host from the container. The `Func<PaletteHost>` of `PaletteCommands` stays, because no clean design removes it: the palette host takes the command host, whose singleton factory resolves the contributors, so a palette host taken in the constructor recurses; resolving contributors after the host is constructed would need the host to populate its catalog on the first read of any member (a hidden side effect on `Catalog` and `Runner`) and the palette host to stop reading the runner in its constructor, for one contributor. The remarks of `PaletteCommands` say why | agent (owner delegated) |
| 2026-11-23 | D1, T9, T23, T44, 7, phases 4 and 5 | One floating-window mechanism (phase 4 review #3 and #4). The owner of the host duties (the key routing and `ElementHost.EnableModelessKeyboardInterop`) is `WorkbenchKeyRouter.AttachFloatingWindows` over `DockFloatingWindows`, which reports the windows the user drags out and, through the `Loaded` class handler, the ones a restored layout brings back. The presenter's `AttachWindow` hook is left unset for those duties: since preview.62 (CodeKit `fd2f065b6`, found by the TombIDE consumer, T44) the presenter calls the hook for restored windows too, so wiring both would attach the router twice and enable the interop twice (two message filters per window). Attaching the same scope twice is harmless anyway (`Attach` returns the first attachment). `DockFloatingWindows.Observe` returns an `IDisposable` that removes the observer and its `LayoutFloatingWindowControlCreated` handler; the router keeps and disposes the handle, its callback ignores windows after the dispose, and `FloatingWindowRescuer.Attach` returns the same handle, so a floating window after the router is gone throws nothing. Section 7 and the D1 notes of the plan are updated. Tests: `AttachFloatingWindows_AttachesARestoredFloatingWindowExactlyOnce` (restores a serialized layout with a floating window, one interop call, one command run for one key press) and `AttachFloatingWindows_StopsWhenItsHandleIsDisposedAndAfterTheRouterIsDisposed` | agent (owner delegated) |
| 2026-11-23 | T4, T7, T38, 2.4, phases 4 and 5 | Chord ownership (phase 4 review #5). One chord belongs to one command across both key tiers, because the application has one `KeyBindingCatalog`; the rule, the chords that the palette claims (Ctrl+Shift+P and F1 commands, Ctrl+P files, Ctrl+G `palette.line`, Ctrl+Shift+O document symbols, Ctrl+T workspace symbols) and the consequence (go to line is `palette.line`) are in the remarks of `WorkbenchKeyBindings` and `PaletteCommands` and in the phase 5 core commands item. A duplicate chord still fails the composition (decision: a startup failure that a test finds is better than a silently dropped default, and the first `GetAsync` is awaited before the window shows), and the exception now names both commands and the chord (`ThrowForSharedChords`; a clash that only the layout pairing of the library finds keeps the library's message). A key that means different things by focus (F2, Delete, Ctrl+C in a tree) is one command built with the new `FocusDispatchedCommand`: one handler per focus context added and removed by a handle (a project scope disposes its own), unavailable where no handler serves the context so the key falls through to the control, with the reason text given by the studio. The phase 5 item to add is a test that composes every `IKeyBindingContributor` of the studio with the palette and awaits `GetAsync` | agent (owner delegated) |
| 2026-11-23 | T3, T8, T9, T11, T38, 2.5, 7, phase 5 | Workbench view (phase 5 item 14). The window is built by `Workbench/WorkbenchFactory`, a scoped service that awaits the key bindings (`WorkbenchKeyBindingsFactory.GetAsync`, so the first resolve fixes the key catalog) and then creates the router, the command surface with its emitter, `StudioDock`, the three-zone status bar placeholder and the palette presenter in the order they need each other; the `WorkbenchView` owns all of it and disposes it (palette, dock, router, surface) with itself. Startup steps run in registration order, so the composition root registers the settings step first, then `ViewCommands` (which registers the commands of the project scope with `CommandHost.Register` and disposes the handle with the scope: the project-scoped rule of the phase 4 review) and last `WorkbenchStartup`, which hands the view to `ProjectScope.SetContent`; the host swaps its placeholder for it (`ContentChanged`) and disposes the content before the scope on stop. The menu order is the order in which commands are first registered (the library lists menus as the catalog first names them), so a slice that adds File and Edit registers before this one. `StudioDock` wraps `EditorAvalonDockPresenter` over the `EditorLayout` of the documents with `DarkUIDockTheme`, the splitter styles and sizes of Tomb Editor, and hooks the floating windows once through `WorkbenchKeyRouter.AttachFloatingWindows` with `ElementHost.EnableModelessKeyboardInterop` as its callback (the presenter's `AttachWindow` stays unset); `StudioDockOptions` lets a test replace the callback, and a test asserts one interop call for one floating window. Found by the four-palette render: on Classic the title of the selected document tab was black on black, because the implicit DarkUI `TextBlock` style overrides the foreground that the tab gives its header; the fix is `TextBlockForeground.Inherit` on the docking manager (the opt-in of the phase 4 theme work), and the render shows white on black. The find bar as the editor view hosts it and the palette popup over the real window were rendered on Dark, Black, Light and Classic (`WorkbenchThemeTests`, PNGs in the temp folder `studio-theme-renders`, looked at) and read on all four; the tab strip, the find bar toggle and the palette selection are readable on each. Command and menu titles come from `StudioCommandText` over the string table (`Commands.<id path>`, `Menus.<last segment>`, `Categories.<area>`), which answers `null` for a missing text so a command that carries its own title (the palette commands) keeps it, because the localizer never answers `null` (it answers the last key segment, which the provider recognises); a test lists the commands of the studio against the table. The configs-folder files of the workbench are `StudioWorkbenchOptions` (key bindings `ScriptingStudioKeyBindings.json`, layouts `ScriptingStudioLayouts.json`), registered before the slice to move them, as the settings options do. The editors colour themselves with the bundled default theme of the palette's kind (`EditorThemeService`: `ScriptThemeCatalog.LoadBundled`, `EditorThemeColorApplier` over the application resources, picked again on a palette change); choosing a theme, user themes and the page are phase 8. A minimal piece of the documents core was needed by the dock (it needs an `EditorLayout`, a closer and the editor of a tab) and is taken as `DocumentSession` (store with `NoBomEncodings [Utf8, Windows1252]`, coordinator, layout, closer, one `ScriptEditorView` per tab as its tag, plain text as the language until phase 6, `OpenAsync` that shows an existing tab instead of making a second one, `SaveAsync`, `ReleaseAsync`) with a single-tab close question (`DocumentCloseConfirmation`: Save, Don't Save or Cancel through `IMessageBoxService`; the dropped text is released after the tab closed); everything else of the documents core item stays open (history tracker, workspace edit applier, multi-document prompts, drafts, autosave, reload, encodings UI, tab menu, recycle bin, commands). The editors reach the navigation service through `IEditorNavigationHandler`, which the service sets on the session when it is created (the service opens documents through the session, so it cannot be a constructor argument of it). Test infrastructure: the studio tests now run on one STA thread that owns the process's WPF `Application` (`WpfTestHost`; `StaTest.Run` delegates to it), because a view created on another thread fails with a cross-thread error once any test created the application, and `StudioHarness` composes the real root for a project in a temporary folder and runs the startup steps without a WinForms host. Smoke (`dpi-probe.ps1`, `TOMBIDE_STUDIO=new`, PrintWindow): the Script tab shows the menu row with View on the DarkUI look and an empty dock; the status bar and the toolbar row are empty until their items | agent (owner delegated) |
| 2026-11-23 | T6, T15, T46, 2.6, phase 5 | Named layouts and session persistence (phase 5 item 15). Panes: `StudioPaneCatalog` lists the seven T15 panes (explorer, outline, scriptCatalog, problems, output, findInFiles, references: ids are the dock's `ContentId` and never change), each with a string-table title and an empty-state `PlaceholderPaneView` until a slice registers an `IStudioPaneContributor` for its id (phase 7). Built-in layouts: `StudioLayoutPresets` makes the AvalonDock text of "Default" (no left column; right column split in half, explorer and outline as tabs above the Script Catalog; bottom group problems, output, find in files, references) and "Classic" (outline left, explorer right, one bottom group starting with the Script Catalog) from an in-memory layout model serialised by `XmlLayoutSerializer`, so no XML is written by hand; the dock applies it with `RestorePanels`, and the editor area comes back through the presenter's reconcile. The store: `NamedLayoutStore` (singleton) wraps the CodeKit `DockingLayoutStore`, re-seeds both built-ins at every start, refuses to save or delete a built-in name (case-insensitive) and never writes the built-ins to disk (the file `Configs\ScriptingStudioLayouts.json`, a `JsonDocumentStore`, holds the layouts of the user and the name in force); a layouts file that cannot be read, is of another version or is damaged is never overwritten and the built-ins stay available (deviation from the per-project rule of "damaged text is replaced", chosen because it holds named work of the user). Built-ins carry an empty `EditorLayoutState` and `StudioDock.Apply` then leaves the open tabs where they are. `StudioLayoutService` (scoped) does switch (a layout of the user in force keeps what the user arranged when they leave it, a built-in keeps nothing), Reset Layout (applies the layout in force again, so a hidden panel returns), Save Layout As (name prompt through `IMessageBoxService.PromptAsync`, a built-in name is refused with a message) and Delete (confirm; the default layout takes its place); an unreadable saved text is logged and leaves the dock as it was. `LayoutCommands` makes the View > Layout menu (Default, Classic, the layouts of the user as `view.layout.user.<n>` re-registered when the list changes, Reset, Save As, Delete); Save and Delete are `Interactive` because they ask a question, the menu follows the catalog by itself. Per project (`.tide\state`): `tabs.json` (workspace key, caret line and column, first visible line, pinned, active tab) and `layout.json` (layout name in force, panel text, `EditorLayoutState`), camel-case JSON (the state service now writes camel case and reads either spelling). `SessionPersistence` is a startup step (restore) and a new `IStudioStopStep` (save; the host runs stop steps after the startup steps ended and before the window and scope go): restore opens the saved tabs through `ProjectStateService.TryResolveKey` (paths outside the project, `.tide` and network paths open nothing), pins, applies the saved arrangement over the layout in force, activates the saved tab, and opens the main script when no tab was restored (a missing main file logs a warning and opens nothing); saves are debounced 500 ms after every change of the arrangement and once at stop, nothing is written before the restore finished, and a tab that was never shown keeps its restored first line (its editor has no layout to read). The first visible line is read half a line below the scroll offset so a scroll aligned to a line reads as that line. `ProjectStateService.ReadStateAsync` tells Missing, Read, Damaged (a `JsonException` or another version: default and replaced) and Unreadable (an IO failure: default and never written over; the test holds the file open). Tests (`LayoutTests`, `SessionTests`, 99 studio tests in all): seeding and guard, the pane structure of both layouts, the menu and its check mark, reset, save, switch, keep and delete of a layout of the user and its survival of a restart, an empty and a non-empty session, caret and scroll per tab, pinned tabs, the layout per project, damaged and unreadable files, a missing main file, hostile tab keys. Smoke (`smoke-studio` helpers `explore-menu.ps1`, PrintWindow, `TOMBIDE_STUDIO=new`): the Script tab opens `Script.txt` in the Default arrangement; View > Layout lists Default (checked), Classic, Reset Layout, Save Layout As..., Delete Layout (disabled); a real click on Classic rearranges the dock; a second process on the same project comes back in Classic with the tab open, and both runs exit with code 0 | agent (owner delegated) |
| 2026-11-23 | T10, T11, 2.5, phase 5 | Status bar in three zones (phase 5 item 16). `StatusBarService` (scoped) is the one registration API: a `StatusBarSegment` is an id, a zone (`Left`, `Center`, `Right`), an order and the element that shows it, a slice or module contributes through a scoped `IStatusBarContributor` (asked once when the window is built) or calls `Register` and disposes the handle (a duplicate id throws); `StatusBarView` is the DarkUI `StatusBar` over three item controls bound to the zone collections (auto, star, auto columns). The editor-driven segments are one contributor, `EditorStatusContributor`: row and column ("Row 3, Column 5"), the selection length (collapsed when nothing is selected), the error and warning counts (read from `ProblemCounts`, zero until the Problems slice of phase 7 sets it), the argument hint box in the centre, and on the right the zoom percentage with a Reset button; it follows the editor of the shown tab (caret, selection and zoom events of the active view) and collapses its segments when no tab is open. The build state, the server state and the encoding item are not built here: they belong to the build (phase 6), the Lua module and the encodings item of this phase, which register their segments through the same API. The argument hint box (`ArgumentHintBox`, T10) shows the signature in Consolas bold, left-aligned and never wrapped, underlines the argument under the caret (nothing on the command name, before `=` or past the last argument), measures with `FormattedText` and slides so that the current and the next argument stay visible, sliding back on the first (`ComputeSlide` is the rule and is tested on its own); its text colour is the DarkUI text colour, not yet the editor theme (the colour of the editor theme is left for the settings phase). Its data: `ArgumentHint.From` reads `SignatureHelpInformation` (parameter ranges, or the parameter text searched in order when a provider gives none) and the contributor asks the language after the caret rested 150 ms, cancelling the request of a caret that moved on. Gap found in the phase 3 host, fixed in it: `ScriptEditorView` had no way to ask for the signature without opening the popup, so it gets `GetSignatureHelpAsync` (the provider of the binding, the caret and the text; `null` for a language with no signature help); the plain-text documents of this phase have none, so the box stays empty until the language modules of phase 6, and the hint is covered by unit tests on the model and the box. Tests: the registry (order, handle, duplicate, contributor), the three zones of the studio, row, column and selection following the caret and another tab, zoom and reset, the problem counts, the underline rules, the slide rule and a real narrow box, and the hint made from a signature. The Dark, Black, Light and Classic renders of the whole window show the bar with the position on the left and the zoom and Reset on the right | agent (owner delegated) |
| 2026-11-23 | T14, 2.5, phase 5 | Navigation service and `NavigationTarget` (phase 5 item 17). `NavigationTarget(DocumentUri Document, TextPositionRange? Range, NavigationSymbol? Symbol)` is a file, an optional range and the optional identity of the symbol (name, kind, container); the range is in the position form of the language libraries (zero-based line and UTF-16 column), so a result that knows a line and a column needs no text to build its target (`ForFile`, `ForPosition`), and the service turns it into offsets once the document is open and clamps them to the text. The symbol is carried for the history and for navigation by name; the service uses the range when there is one (resolving a symbol by name needs the symbol providers of phase 6). `INavigationService.GoToAsync(target, NavigationOptions?, ct)` is the one jump (outline, search results, problems, references, output links, Script Catalog): options are preview, activate and the editor group; it begins a history step with the place the user leaves (`NavigationHistoryObserver.CreateLocation` of the active editor), opens the file or shows the tab that has it, applies the location with `ScriptEditorView.ShowLocation` and completes the step, so a missing file or a failed open answers `false`, logs a warning and leaves the history as it was. The editors begin a step of their own around a go to definition, and `NavigationHistory.BeginJump` answers `null` while one is pending, so a jump that started in an editor is recorded once, by the editor; `NavigationService` therefore also implements the session's `IEditorNavigationHandler` (a `DefinitionLocation` in another file, a document link) with the same method and does not record on its own. The service is a startup step that does nothing, only so it exists and sets itself on the `DocumentSession` before the first editor opens (`AddStudioNavigation`, registered before the workbench slice). Tests: opening and selecting a range, no range, an open tab shown and not duplicated, clamping, a missing file, preview replacement, the history entry, the editor callbacks, the factories | agent (owner delegated) |
| 2026-11-23 | T14, T47f, 2.5, phase 5 | Navigation history (phase 5 item 18). One `NavigationHistory` for the workbench (scoped, built over the identity policy of the session and given to every editor through `ScriptEditorServices`). `NavigationCommands` registers `navigation.back`, `navigation.forward` and `navigation.lastEdit` (Edit menu; back and forward are also the first two items of the "Main" toolbar, so the slice registers before the others that add toolbar buttons and the Edit menu comes before View) with their availability read from `CanGoBack`, `CanGoForward` and `CanGoToLastEdit` (the reason texts are localized) and the state raised on `AvailabilityChanged`, so a button greys and a key falls through while there is nowhere to go. A step is `begin(here)`, show the place, `Complete()`; a place whose file is gone is forgotten (`HandleDocumentDeleted`) and the step tries the next place, so a deleted file never leaves back stuck; a closed file is opened again to show its place; the step changes the history only when it completes. Keys (`NavigationKeyBindings`, declared up front in the global tier): Alt+Left and the mouse back button, Alt+Right and the mouse forward button (`KeyCode.MouseBack` and `MouseForward`, which the router already reads as the window is clicked), and the chord Ctrl+K Ctrl+Q for the last edit (VS Code's key, which no palette chord claims). The round arrow icons are vectors (`NavigationIcons`: a filled blue circle with a white round-capped chevron, served to `WorkbenchIconFactory` through its host resolver). `DocumentSession.RenameAsync` renames through the coordinator and tells the history (`HandleDocumentRenamed`); the explorer hooks of phase 7 call the same history methods for files renamed from the tree. Tests: back and forward across two files with availability, a rename, a close, a deleted file, the last edit across a tab switch (an edit joins the history only while the editor has the keyboard focus, which an off-screen window cannot give it, so the test records the edit as the observer does), the Edit menu and the two buttons, and the declared keys (including the mouse buttons and the global tier); the Dark render shows the two round buttons at the start of the toolbar | agent (owner delegated) |
| 2026-11-23 | T18, 2.6, phase 5 | Reference group plumbing (phase 5 item 19). `ReferenceGroupService` (scoped) sits on the neutral `EditorLayout` and sets itself as the `IEditorGroupPolicy` of the `DocumentSession`: a file that is opened with no group named goes to the code group, which is the active group unless that is the reference group, else the last non-reference group that was active, tracked on every layout change (a group that left the layout is replaced by the first other group). A reference tab is a tab whose tag is `ReferenceTabContent` (the description view and the title), its URI is `reference:<catalog>/<key>` with both parts percent-encoded (`ReferenceUri`, which refuses blanks), `DocumentSession.TitleOf` and `ContentOf` serve it to the dock, and the closer asks nothing because the store has no entry for it. First lookup: the recipe of 2.6 (`OpenBeside(uri, code, side, tag, activate: false, isPreview: true)`; the deviation that this row recorded first, a `KeepOpen` loop over the preview tabs of the code group before `Open` plus `MoveToNewGroup`, made to honour "a lookup never replaces a code tab" because `Open` with `isPreview` replaces the preview tab of its target group, is resolved since preview.63: `OpenBeside` opens the preview tab into a new group, so the code group is never touched and the active group stays; see the preview.63 row). `MoveToNewGroup` stays only in the normalisation of a reference tab that was dragged into a code group, where an existing tab moves. Later lookups open into the reference group with `isPreview` and select the tab (the preview reference is replaced; a reference the user kept stays and the next opens beside it). Normalisation runs on every layout change with a re-entrancy guard: a code tab found in the reference group moves to the code group, a reference tab found in a code group moves to the reference group (made beside the code when there is none), so a drag never mixes them. The side is derived from the parent split (columns or rows, first or later child) and remembered even after the group left; the group and the side are written to `layout.json` (`ReferenceGroupState`, an optional field of the version 1 form) and the side comes back after a restart; the id comes back only when the saved arrangement still holds a group of references, which is rare because reference tabs have no file and are not saved in `tabs.json` (a test checks that). A group that loses its last tab leaves the layout by the library's rule and the reference group is none again. Tests: first lookup (group beside the code, preview, focus in the code, right side), reuse and replacement and a kept reference, a preview code tab surviving a lookup, a file opened while the reference group is active landing in the code group, the group closing with its last tab without a question, code and reference tabs never mixing in either direction, the side kept across a close and a restart, and the URI | agent (owner delegated) |
| 2026-11-23 | T3, T38, phase 5 | `Localizer.TryGet` and the end of the last-segment heuristic. `Localizer.TryGet(key, out value)` (`[NotNullWhen(true)]`) answers whether the key exists in the loaded files, where the indexer answers the last segment of a missing key and so cannot be told from a real text; it resolves keys exactly as the indexer does (blank key, a key with no file segment, a section instead of a string: missing). It is also a member of `ILocalizationService` (not a default interface member: a stub that guessed "found" would hide missing texts, so the three test stubs, the old studio's included, implement it and answer found with the key as the text, as their indexer already does); `LocalizationService` shares the key building of the indexer and TryGet in one private method (the `~` handling is unchanged, namespace and component prefixes are still added to an absolute key, which the studio never sets). `StudioCommandText.Translate` is now `TryGet ? text : null`, so a real text that happens to equal the last segment of its key (the old rule read it as missing and dropped it) is kept; `StudioLanguageLabels` keeps its placeholder check, which tests a property of the format and not the presence. Tests (`CommandTextTests`, 10): a found key, a missing key (indexer fallback unchanged), blank and unresolvable keys, a section, the service with an absolute key, a missing title, category and menu title as `null`, and a text equal to its last segment. | agent (owner delegated) |
| 2026-11-23 | T36, T40, 2.5, phase 5 | Documents core (phase 5 item 20). What the workbench item took as `DocumentSession` (store, coordinator, layout, closer, one `ScriptEditorView` per tab) grows by the rest of the item, and the session becomes a partial class by responsibility (`DocumentSession.cs` open, rename, release and views; `.Saving.cs`; `.Edits.cs`). (1) One `DocumentHistoryTracker` (`DocumentSession.Undo`; the navigation history keeps the name `History`): every tab gets an `EditorUndoRecorder` over its `EditorDocumentView` when it opens, so a key, a menu item and `TextEditor.Undo()` reach the history of the document, and the recorder is disposed before its view (a dictionary beside the tabs, not the tab tag, which stays the view). (2) One `WorkspaceEditApplier` with `OpenOptions = the store options with CreateIfMissing = false` (an edit that names a missing file is an issue: a save never brings a file into existence), `CommitsUnattachedDocuments = true` (the silent actions of ProjectMaster have no editor to keep their text in; a document a tab shows stays unsaved, the user decides), `Histories = Undo` and the annotation hook (`DocumentPrompts.ConfirmAnnotatedEditAsync`: one Yes/No question that lists the labels, the document counts and the descriptions; without a hook the library refuses such an edit, and an unasked accept would defeat the annotation). `ApplyEditAsync(edit, description)` opens a named undo group around the apply, so an edit over open and closed files is one undo step, then settles what the apply did before judging it: each committed document raises `Saved` with the origin Automation and, when the apply opened it, is released (the store keeps no clean document nobody sees), then the outcome is a `DocumentEditResult` (declined or unconfirmed, a failed file operation, a plan issue, a partial replacement, a failed commit: each says why and is logged; a plan with an issue changes nothing, a replacement that fails keeps the documents before it). `ScriptEditorServices.ApplyEditAsync` (code actions) and `ConfirmAsync` (the editor questions) are now wired. `DocumentEditSink` replaces the sink of the automation slice (`ServiceCollection.Replace`, because the automation slice composes first and `TryAdd`s the refusing one): ProjectMaster requests go through the same applier and a failure throws `InvalidOperationException` with the reason, so a request never fails silently. (3) The origin of a save (T36): `DocumentSaveOrigin` (User, Autosave, Automation) and `DocumentSession.Saved` (`DocumentSavedEventArgs`) raised only when a document that had unsaved text was written (a save of a clean document writes nothing and says nothing); build on save will listen and act on User only. `SaveAsync` now returns a `DocumentSaveResult` (Saved, Conflict, Failed, HeldBack, NotTracked, with the reason in the words of the store) instead of a bool: a view that holds text back is never saved over older text, and an external change is told apart (the reload item resolves it). (4) Multi-document prompts (parity inventory 12, WinForms `AskSaveAll`): `DocumentPrompts` holds every question (save changes Yes/No/Cancel, the failed save Retry/Cancel as WinForms, the editor yes/no, the annotated edit); `DocumentCloseConfirmation.ConfirmAllAsync` asks one question per document with unsaved text (tab order first, then documents no tab shows), showing its tab first, and acts only after every question was answered: Yes answers are saved with Retry/Cancel on failure, No answers are discarded last, so a Cancel at any question or a save the user gave up on drops nothing (a save that succeeded stays saved). One question per document and not one list, because WinForms asked per file and the user sees which file each answer is about. A closed question counts as Cancel. `DocumentSession.TextDropped` tells the drafts of the next item when text is dropped on purpose (a discard, or the last tab of a dirty document closed without saving). New strings: `Documents.SaveFailed*`, `Documents.ConfirmEdit*`. Tests (`DocumentsCoreTests`, `DocumentCloseConfirmationTests`, `ScriptedMessageBox` as shared test infrastructure): the undo of an editor goes through the history, an edit over an open and a closed file is one undo step that also writes and restores the closed file, a missing file changes nothing, a declined and an accepted annotated edit, the sink applies and fails visibly, save origins and a clean document, a conflict, one question per document with Yes and No, Cancel changes nothing, the tab is shown, Retry then Cancel keeps the text, and no question when nothing is unsaved. | agent (owner delegated) |
| 2026-11-23 | T40, 2.5, phase 5 | TombIDE exit (phase 5 item 21). The host side was done with the hosting boundary (`FormMain` cancels the first close, awaits `RequestCloseAsync` and closes again with `BeginInvoke(Close)`); this item registers the participant that has something to ask: `DocumentExitParticipant`, a scoped `IStudioCloseParticipant` of the documents slice that runs `DocumentCloseConfirmation.ConfirmAllAsync` (one Yes/No/Cancel question per document with unsaved text, tab shown first, acted on only after the last answer; see the documents core row). The same question serves the restart after a script or levels folder change, which already awaits the host question. The refusal is the participant's `false`: Cancel, a closed question, or a save the user gave up after the Retry/Cancel question keeps TombIDE open with every text still there. Nothing pumps: the WPF message box is a modal window of the UI thread that returns when answered (its own nested loop, the standard dialog, not a wait on a task), and the call chain from `FormClosing` is awaited end to end. Tests (`ExitTests`): a dirty document blocks the coordinator while a question is pending (the call returned, the dispatcher serves other work meanwhile) and Cancel keeps the text and the file; Yes saves and No leaves the file and drops the text, both let the exit go on; no question when nothing is unsaved. Smoke (new script `../tomb-gate4-work/scripts/smoke-documents.ps1 -Scenario exit`, `TOMBIDE_STUDIO=new`, PrintWindow renders that were looked at): the real TombIDE on a generated TRNG project, text typed into `Script.txt` (the tab shows the unsaved dot), the main window closed: the "Unsaved changes" box appears (Yes, No, Cancel) and TombIDE stays; Escape (Cancel) keeps TombIDE open with the file unchanged; closing again and answering Yes saves (the file starts with the typed text) and the process exits with code 0. UI Automation sees nothing inside the ElementHost and the side bar is not reliably exposed, so the script clicks the side bar by position (48,265 DIPs in the 1400-wide window it configures) and types with SendKeys only after it checked that the foreground window belongs to the process under test (input is aborted otherwise); it restores Configs. | agent (owner delegated) |
| 2026-11-23 | T36, T46, 2.5, phase 5 | Documents drafts and autosave (phase 5 item 22). Slice `AddStudioDrafts` (composed after the workbench slice, because startup steps run in registration order and the drafts are restored after the session: the saved tabs are open and arranged first); options `StudioDocumentOptions` (drafts folder, draft delay 500 ms, autosave delay 2 s; tests register short delays). (1) Drafts, always on: `DocumentDraftService` creates a `DocumentDraftStore` in `%LocalAppData%\TombIDE\drafts\<hash of the project root>` (the folder name comes from `WorkspaceStateStore.CreateInUserData(...).StateFolderPath`, so it is the library's own hash and one folder per project) and one `DocumentDraftSynchronizer` for the life of the scope (the library says a second one leaves stale drafts), never in `.tide` (a test checks that nothing of the kind is written there). Restore is silent (owner, 2026-11-22): each draft goes through the library's `DocumentDraftRestorer` (opened with the session's `OpenOptions`, now exposed), the document opens in a tab (not activated) dirty with the draft text, and only a log line says how many were restored. Outcomes: Restored opens the tab; FileChanged (the file changed on disk since the draft was typed) still restores, by a `ReplaceAsync` of the draft text over the opened document, so nothing the user typed is lost and saving later meets the changed file as a conflict (the reload item adds the external-change prompt that decides; the library restorer alone would have left such a draft untouched and invisible); AlreadySaved (a crash between a save and the deletion of its draft) deletes the stale draft; anything else (an unreadable draft file, a draft of an untitled document, a path outside the project or the script folder checked with `ProjectStateService.IsAllowed`, a file that is gone, a failed open) is logged and left on disk, never deleted, because it may be the only copy. The restored documents are flushed (written again) before the obsolete drafts are deleted, so a crash in between loses nothing. Deleting: the synchronizer deletes a draft when the document is saved or returns to its saved text; the user's explicit drop (`DocumentSession.TextDropped`: a discard, the answer "don't save" at a tab close or at the exit) deletes the draft through the store at once, because the synchronizer deletes only drafts it wrote itself in this run when a document closes. A normal stop flushes the pending drafts and disposes the synchronizer (which deletes nothing), so text the user did not decide about keeps its draft; the exit prompt (`ConfirmAllAsync`) decides every document first, so after a normal exit no draft is left. `DraftFailed` (raised on a pool thread) is logged through NLog. (2) Autosave, behind the existing setting `documents.autoSave` (off by default; its description now says "and when the window loses the focus"): `DocumentAutosaveService` creates a `DocumentAutosaver` (idle delay of the options, `SavesOnFocusLoss = true`) when the setting is on and disposes it when it turns off, on the UI thread whoever changed the setting, and forwards `ProjectScope.MainWindowFocusChanged(false)` to it (TombIDE notifies the focus of its main window). Its saves are announced as `DocumentSaveOrigin.Autosave` through `DocumentSession.NotifySaved`, so build on save ignores them (T36); the autosaver leaves a document whose file changed on disk (the file wins, the prompt decides) and one whose editor holds text back. Tests (`DraftTests`, 11; the harness got `CrashAsync`, which ends a studio with no stop step, and a drafts folder under its user folder): a draft in the user data once the typing paused and none in `.tide`, a crash leaves the draft and the next start opens the tab dirty with the text, no prompt and no file written, the restore opens the tab even when the session file is gone, saving and a revert remove the draft, the answer No at the exit removes it and a stop without a decision keeps and restores it, a draft over a changed file still opens dirty, a stale draft goes, two projects use two folders, autosave off by default then on (saved as Autosave, never as User) then off, and the autosaver never writes over a changed file. Smoke (`smoke-documents.ps1 -Scenario draft`, `TOMBIDE_STUDIO=new`, PrintWindow renders that were looked at): text typed into `Script.txt`, a draft file of 1472 bytes appears under `%LocalAppData%\TombIDE\drafts\<hash>` within a few seconds, the process is killed (the file on disk is untouched), TombIDE started again on the project shows `Script.txt` with the typed text and the unsaved dot and no prompt, closing asks "Unsaved changes", Yes saves (the file starts with the typed text), the process exits with code 0 and the draft folder is empty. | agent (owner delegated) |
| 2026-11-23 | T47f, T46, 2.5, phase 5 | Documents reload (phase 5 item 23, with its ClassicScript sub-item). `DocumentReloadService` (documents slice, scoped, startup and stop step): a `FileWatchSupervisor` over the script folder (the folder WinForms watched; `*` with sub folders; the debounce is `StudioDocumentOptions.WatchDebounce`, 250 ms by default, and `MaxLockedFileWait` is 2 s so a file its writer still holds reloads when the writer closes it), and one `FileReloadCoordinator` over the store with the hooks of `DocumentViewReloadHooksFactory`. The dispatch drops every change below `.tide` (`ProjectStateFolder.IsInStateFolder` against the project root, so it also holds when the script folder is the project root, T46), queues the paths and starts a pass without awaiting it (a prompt would stall the watcher and a failing pass would count as a failed dispatch), tells the listeners and hands the batch to `ApplyTrackedChanges`. Behaviour: a document with no unsaved text is reloaded at once and silently (the library's reload, the editors follow through the coordinator, the undo history marks the saved point; only a log line). This is the one deliberate difference from WinForms, which asked a Yes/No question for every changed file whose text differed: a prompt for an unmodified document is noise (a build writes files, a checkout rewrites a folder) and no text is at stake, so only a conflict asks, as in VS Code. A document with unsaved text whose file changed is a conflict, and `DocumentPrompts.AskExternalChangeAsync` asks with three buttons of its own: Reload from disk (the file wins, the unsaved text is dropped: `ResolveWithDisk`, announced as `TextDropped` so its draft goes), Keep my version (the text wins and overwrites the file: `ResolveWithLogical`, announced as a save of the User), and Decide later (the default and the answer of a closed question: nothing changes, and a save then meets the conflict as `DocumentSaveOutcome.Conflict`; the first two always leave one text lost on purpose, the third loses nothing). The question waits until the main window of TombIDE is in the foreground (`ProjectScope.MainWindowFocusChanged`, which FormMain raises from a foreground hook), as WinForms queued its reload prompt until the window regained the focus, so it never opens over another program; a conflict that was resolved while it waited is not asked about. The stop step cancels the pass (a waiting question or an open box is ended), so a stop never waits for the user. Draft restore over a changed file: the store reads the changed file when the document opens, so no conflict is recorded and saving the restored text would overwrite the other program's change without a word; `ResolveRestoredDraftAsync` therefore asks right after the restore (not awaited, the start of the studio is never held up) with two buttons, Keep my version (the default: the text stays unsaved, and the question says that saving it later overwrites the other change) and Reload from disk (`DiscardAsync`, which drops the draft); this is how "the external-change prompt decides" of the drafts row is met. Sub-item: `IProjectFilesListener` (scoped services, called on the UI thread with every reported path; a failing listener is logged and the next one runs) and `LanguageFilesNotifier`, which tells the feature set of every open editor (`ScriptEditorView.Features`, a new read-only property of the phase 3 host) that implements `IClassicScriptProjectNotifications` through `NotifyFilesChanged(paths)`, once per binding however many editors share it; the `TODO(phase 5, "file watcher")` at the interface is gone. Tests (`ReloadTests`, 9, with `scriptFolderIsRoot` and a message box script with button choices in the harness): the script folder is watched, a clean document reloads without a question, a conflict asks with the three buttons and Reload from disk drops the text and announces it, Keep my version overwrites the file and is a User save, Decide later changes nothing and a save is a conflict, the question waits for the window, `.tide` is never reported while another file is, a binding is told about a changed file, and the end to end test of the plan: with the real ClassicScript binding attached to the open editor, a file listed in `File=` by another program changes the tokens of the open document (unknown words become text); `DraftTests` gained both answers of the changed-file question. Note found while writing the services: the scope disposes a service once for every registration that names it (the instance is registered as itself, as a startup step and as a stop step), so the `Dispose` of `DocumentReloadService` and `DocumentDraftService` is idempotent. | agent (owner delegated) |
| 2026-11-23 | T47a, 2.5, phase 5 | File encodings (phase 5 item 24). (1) Opening: the store keeps `NoBomEncodings = [Utf8, Windows1252]` (`DocumentFormats.Candidates`, strict UTF-8 first, then Windows-1252, so the accented letters of a code-page file are no longer destroyed as the WinForms studio did), the code pages are registered once (`DocumentFormats.RegisterCodePages`), and each file keeps the format it was detected in when it is saved: encoding, byte-order mark and line terminators (tests: a Windows-1252 file with accented letters, a euro sign and CRLF is decoded and saved byte identical but for the edit; a UTF-8 file with a BOM keeps it, one without gains none; an LF file and a CRLF file keep their terminators). (2) The format of a new file (`NewFileFormatPolicy`, `DocumentSession.OpenOptionsFor(path)`): the engine profile decides, through `ScriptEngineProfileMatcher.FindBinding` (T37), so a file the profile gives to the ClassicScript or GameFlow language (TR4, TRNG, TR2, TR3) is Windows-1252, no BOM, CRLF (the phase 0 owner decision), and any other file (Lua, JSON5, plain text) is UTF-8, no BOM, CRLF; a test per game version and a test that a new script file of the project is created as Windows-1252 and saved as such. (3) A character the file cannot store (the owner decision of phase 0): `DocumentSession.SaveAsync` checks the text against the encoding of the document before it commits (`DocumentFormats.FindUnencodable`, which reports the character, line and column and treats a surrogate pair as one character) and answers `DocumentSaveOutcome.Unencodable` with nothing written; the save of the user (`DocumentCloseConfirmation.SaveUntilDoneAsync`, which the Save command, the close prompt and the exit prompt share) then asks with two buttons of its own, Cancel (the default and the answer of a closed box: the file stays as it is, the text stays in the editor) and Save as UTF-8 with BOM (keeps the text; `SaveWithFormatAsync` converts the document and writes), and for a Windows-1252 file the text names the game requirement and that the build rejects the character until it is removed (`UnencodableGamePrompt`; `UnencodablePrompt` for another encoding). An autosave or an automation never gets the question: the autosaver writes through the library and a text it cannot store fails as a write that leaves the file alone. (4) `DocumentEncodingService`: Reopen with encoding (`ReloadAsync` with the encoding in every editor of the document; the store never reads a document with unsaved changes again, so the user is asked first, Yes saves with the usual Retry/Cancel, No drops the text, Cancel and a closed box change nothing; a file that cannot be read says so and stays as it was) and Save with encoding (`SaveWithFormatAsync`: the document takes the format through a replacement with the same text so every editor follows, the file is written, and a write that fails restores the format the document had; a target encoding that cannot store the text is refused with a message that names the character and the encoding, nothing is written). (5) `EncodingStatusContributor` (right zone, order 50, so the zoom stays last): a flat button with the encoding of the active tab ("Windows-1252", "UTF-8 with BOM"; the tooltip adds the line terminators) that follows the active tab and every change of its document (reopen, save with another encoding, rename) and collapses with no tab; its click opens a menu with Reopen with Encoding (the encodings, the one of the file checked, the byte-order mark ignored because a mark in the file decides) and Save with Encoding (the formats with and without a mark, the format of the file checked). The list is UTF-8, UTF-8 with BOM, UTF-16 LE and BE, and Windows-1252, 1250, 1251, 1253, 1254, 1257, 932 and 936. The build, server and zoom segments are unchanged; menu commands for the palette come with the core commands. Strings: `Documents.Unencodable*`, `Documents.Reopen*`, `Documents.SaveWithEncodingFailedPrompt`, `StatusBar.Encoding*`. Note found while writing the tests: the file tools of the session write `\u` escapes as the characters themselves, so the test sources were checked to be ASCII (the escape form is what the file holds). Tests (`EncodingTests`, 20): the round trips above, the shown format, the policy for six engines, reopen (Windows-1251 reads 0xE9 as a Cyrillic letter, nothing is written), the three answers of the unsaved-changes question, save with encoding (UTF-8 bytes, UTF-8 with BOM) and a refused target, the unencodable question with Cancel (file untouched) and with Save as UTF-8 with BOM (BOM and the character as UTF-8 in the file), and the menu with its check marks and a click that converts the file. Smoke (`smoke-documents.ps1 -Scenario encoding`, `TOMBIDE_STUDIO=new`, PrintWindow renders that were looked at): a TRNG project whose `Script.txt` is a Windows-1252 file with `cafe` (acute e), u umlaut and a euro sign and no BOM opens in the real TombIDE showing the letters correctly and "Windows-1252" in the status bar; after typing one character and saving through the close prompt, the file is 868 bytes against 867, every byte identical but the inserted one (0xE9, 0xFC and 0x80 included) and the process exits with code 0. Ctrl+S is not wired yet (core commands item), so the script saves through the prompt; `-SaveWith ctrl-s` is there for later. The script now removes the draft folders it created. | agent (owner delegated) |
| 2026-11-23 | T47f, parity 1d, 2.5, phase 5 | Tab behaviour (phase 5 item 25). `TabCommands` (documents slice, scoped, startup step; the state is raised on every change of the layout) registers `tab.closeOthers`, `tab.closeToTheRight`, `tab.closeSaved`, `tab.pin`, `tab.unpin`, `tab.recent` (Ctrl+Tab), `tab.leastRecent` (Ctrl+Shift+Tab) and `tab.openContainingFolder`; `FileCommands` registers the three file commands that the tab menu needs, `file.save`, `file.close` and `file.closeAll`, with no menu placement yet (the core commands item places them in the File menu in the order it wants, because the menu order is the order of the first registration, and adds the keys). The commands act on the active tab: the tab menu makes the pressed tab the active one first (`StudioDock` takes a `tabMenu` function that the factory builds over `WorkbenchSurfaceEmitter.CreateContextMenu`, the library's `ContextMenuOf` hook, which fills the menu when it opens), so the menu, the palette and a key all do the same thing. Closing goes through `EditorTabCloser` and the question of `DocumentCloseConfirmation` (one question per document with unsaved text, the last tab of a document only); a declined question stops the rule at that tab and is not an error; the close commands are `Interactive` because they may ask, so the agent bridge never offers them. Decisions: the rules spare the pinned tabs, and Close All (the tab menu and `file.closeAll`) also spares them (`includePinned` stays false), because pinning is the user's way to keep a tab and the library's own rules behave so; the commands are unavailable with a reason where they cannot do anything (no other tab in the group, no tab to the right, pinned already, not pinned, no file); Save is available only while the document has unsaved text (WinForms enabled its Save item only for a changed document) and is the save of the user (`SaveUntilDoneAsync`: unencodable question, retry), announced as `DocumentSaveOrigin.User`; Ctrl+Tab and Ctrl+Shift+Tab are in the global tier, step 1 and step -1 of `EditorLayout.ActivateRecent`, so Ctrl+Tab alternates between the two tabs used last (a switcher that cycles while Ctrl is held would need a window of its own and is not release 1). Open Containing Folder goes through `IFileShell` (Explorer with the file selected; a seam so tests start nothing, and the studio never uses `TombIDE.Shared.SharedMethods`, T27). The tab menu keeps the WinForms entries Save, Close and Open Containing Folder and adds Close Others, Close to the Right, Close Saved, Close All, Pin and Unpin. Pinned tabs were already kept in `tabs.json` by the session and stand first in their group (the library's rule); the item adds the commands and the test that they survive a restart. New strings: `Commands.file.*`, `Commands.tab.*`, `Categories.file` and `.tab`, `Tabs.*`, `Files.NothingToSave`. Tests (`TabTests`, 9): Close Others leaves the active and the pinned tabs, Close to the Right, Close Saved leaves the tab with unsaved text without asking, a close rule asks about an unsaved document and Cancel keeps the tab and then No drops it, a pinned tab stands first, survives a restart and Close All leaves it and Unpin works, Ctrl+Tab alternates and Ctrl+Shift+Tab reaches the least recent with the keys declared in the global tier, every entry of the tab menu is a command of the studio with a title, Save follows the unsaved state and saves, and Open Containing Folder reaches the shell with the path. Smoke (`smoke-documents.ps1 -Scenario tabs`, `TOMBIDE_STUDIO=new`, PrintWindow renders that were looked at): two tabs restored from a `tabs.json` written before the start (`Script.txt` pinned, `English.txt` active); Ctrl+Tab in the real TombIDE (inside the WinForms host) switches to `Script.txt` (the pin icon shows on its tab) and the next Ctrl+Tab back; a right click on a tab header opens the menu with the nine entries, Save and Pin Tab grey for a saved, pinned tab; the process exits with code 0 and `tabs.json` keeps the pin. | agent (owner delegated) |
| 2026-11-23 | T47a, phase 5 | Correction to the encodings row, found by the status bar in the tab smoke ("UTF-8" for the ASCII `Script.txt` of a TRNG project): strict UTF-8 first takes a file with nothing but ASCII for UTF-8, so the first accented letter typed into it would have been saved as two bytes, which the game reads as two wrong characters. The phase 0 decision says an all-ASCII script file is Windows-1252, so `DocumentSession.OpenOptionsFor(path)` opens a script file of the game (the profile gives it to the ClassicScript or GameFlow language, `NewFileFormatPolicy.IsGameScript`) whose bytes are all ASCII with `NoBomEncodings = [Windows1252]`; a file with a byte-order mark or any other byte goes through the usual detection (strict UTF-8 first, so a UTF-8 file with accents stays UTF-8), and a file outside the script folder is unchanged. The check reads the file once more (script files are small); a file that cannot be read now fails to open with its own reason. Tests: an ASCII script file is Windows-1252 and a typed accent is saved as one byte, an ASCII file outside the script folder is UTF-8, a UTF-8 file with accents in the script folder stays UTF-8. | agent (owner delegated) |
| 2026-11-23 | T47f, T19, parity 6, 2.5, phase 5 | Documents recycle bin (phase 5 item 26). `RecycleBinDocumentFileSystem` is a `DocumentFileSystemDecorator` written fresh (the old WPF `RecycleBinWorkspaceFileSystem` is not a reference) over `LocalDocumentFileSystem`, and the `DocumentSession` builds its store over it, so every delete of the studio goes to the Windows recycle bin and is recoverable: the delete of the explorer (phase 7), the delete of a workspace edit (`DeleteFile`), the folder delete. `DeleteAsync` first checks the stamp against the one the store read (the library says an override must, or the trash move loses the store's conflict guarantee) and answers `ExternalFileConflict` for a file that changed since; `DeleteDirectoryAsync` moves the folder with its content. The shell call blocks, so it runs on a pool thread, and a failure (a file in use, no right, the user cancelling a system dialog) is a `DeleteFailed` result with the code and the message and the file as it was, never an exception, as the interface expects. The shell sits behind `IRecycleBin` (a seam, so the tests never touch the recycle bin of the person who runs them): `WindowsRecycleBin` uses `Microsoft.VisualBasic.FileIO` with `RecycleOption.SendToRecycleBin`, the API WinForms used (`FileSystem.DeleteFile` and `DeleteDirectory`), with `UIOption.OnlyErrorDialogs` and `UICancelOption.ThrowException`; WinForms passed `AllDialogs`, which adds the system progress dialog on top of the studio's own "move it into the recycle bin?" question (explorer item, phase 7), so only errors use the system dialog. Tests (`RecycleBinTests`, 7): a file is moved and not erased (the fake bin keeps it with its text), a changed file is not deleted, a folder is moved with its content, a failing bin is a result and the file stays, the store of the studio deletes a document file through the bin and the folder through the bin, and one test over the real recycle bin that runs only when `TOMBIDE_TEST_REAL_RECYCLE_BIN=1` (it leaves a small file in the recycle bin of whoever runs it, so it is inconclusive otherwise); it was run once here and passes: the item count of the real bin (`SHQueryRecycleBin`, 24-byte structure) rises by one and the file is gone from its folder (a `studio-recycle-bin-test.txt` of 9 bytes is in the recycle bin of this machine). | agent (owner delegated) |
| 2026-11-23 | T47f, T30, parity 12, 2.5, phase 5 | Legacy session backups (phase 5 item 27). `LegacyBackupRestore` is a startup step of the documents slice, so it runs before the session of the project is restored and the main script opens after the question when no tab is restored, as WinForms opened its first file after `CheckPreviousSession`. It looks for `*.backup` under the script folder (recursively; `.tide` is skipped; an unreadable folder is logged and means none) and, when there are any, asks once with the old text ("Looks like your previous Scripting Studio session was unsuccessfully closed. Would you like to restore the unsaved files?", caption "Restore session?", Yes or No; a closed box is No). The original of `X.txt.backup` is `X.txt` (the name without its last extension, as WinForms computed it). Yes opens each original (not activated) and replaces its text with the text of the backup, decoded as the files are (strict UTF-8, then Windows-1252), so the tab stays dirty and its draft keeps the text from then on; the file is not written. A backup whose original no longer exists is skipped and logged (restoring it would bring a deleted file back on the next save), and one that cannot be read is logged. Whatever the answer, every backup is then sent to the recycle bin (`IRecycleBin`): WinForms deleted them on No and left them on Yes, where the old editor removed them itself when the text was saved or unchanged again; the new studio never writes a `.backup` file (drafts replace them), so a backup left in place would ask again at every start, and the prompt is meant to be offered once. The bin and not a plain delete, so even the answer No loses nothing for good; a failure to move one is logged. Tests (`LegacyBackupTests`, 5): Yes restores the text of two files as dirty tabs without writing them and sends both backups to the bin, No opens nothing of them and drops the backups, the question comes before the main script opens (no tab is open when it is asked, the script opens after), no backup means no question, and a backup of a deleted file is skipped and dropped. The harness got a `beforeSteps` callback for a test that watches the order of the steps. | agent (owner delegated) |
| 2026-11-23 | T47f, T47b, T47e, parity 1a, 2, phase 5 | Core commands (phase 5 item 28). Menus follow WinForms: File (New File, Open File, Save, Save As, Save All, Close, Close All, Exit), Edit (Undo, Redo, Cut, Copy, Paste, Find, Replace, Select All, Expand Selection, Shrink Selection, Go to Type Definition, Go to Implementation), Document (Trim Ending Whitespace), Options (Text Editor Settings), View (Toolbar, Zoom In, Zoom Out, Reset Zoom, then one checkable entry per pane). Keys are declared up front by `CoreKeyBindings` (an `IKeyBindingContributor`): the File keys (Ctrl+N, Ctrl+O, Ctrl+S, Ctrl+Shift+S for save all, Ctrl+W, Ctrl+Shift+W) are in the global tier, so they work from every pane; the Edit keys (Ctrl+Z, Ctrl+Y and Ctrl+Shift+Z, Ctrl+X, Ctrl+C, Ctrl+V, Ctrl+A, Ctrl+F, Ctrl+H, Shift+Alt+Right and Left for expand and shrink, Ctrl+F12 and Ctrl+Shift+F12 for the language jumps, zoom with Ctrl+=, Ctrl+- and Ctrl+0) are in the editor tier, so in a text box of a pane they stay with the control. Save As, Exit, trim, options and the pane toggles have no default key (Alt+F4 is the window's own). Go to line IS `palette.line` (Ctrl+G), find and replace open the find bar of the editor (the replace box for Ctrl+H), and no command of the studio claims a chord of the palette. Cut, copy, paste and select all run the routed `ApplicationCommands` on the focused control, so a text box of a pane is served as well as the editor; undo and redo go through the history of the document (`UndoHistory`, one step for an edit over several files) and their availability follows `history.Changed`, not the AvalonEdit stack. The language jumps and the selection ranges are available only when the language of the active document offers the feature (`view.Features`, which `ScriptEditorView` now exposes), and say why otherwise. Trim ending whitespace works in every language, as one undo step. Save As uses the Windows save dialog (`IFileDialogs`, replaceable in tests), refuses a destination that exists (the file is open or not) with a message, and the tab, the history and the language binding follow the new file through `AttachedDocumentChanged` whoever caused the rename. New File asks for a name with a validating prompt (initial name `untitled` plus the extension of the first language of the profile), refuses an existing or invalid name, creates the file with the header comment of its language and opens it. Close All spares the pinned tabs. `options.open` is registered and unavailable with the reason "The options window comes with the settings." until phase 8 (the menu entry exists, as the shortcut catalog needs it). No toolbar buttons were added: the toolbar has no icons for them yet (phase 6). Pane toggles are `PaneCommands`, `view.pane.<id>`, checked while the pane is visible. Tests: `CoreCommandsTests` (16: menus, new file, open, save as, save all, exit, undo and redo, clipboard, find and replace, trim, zoom, pane toggles, language commands, options) and `KeyCatalogTests` (2: the keys of every contributor, with the palette, build one catalog on Windows, Linux and macOS profiles and name no unknown command; the studio factory resolves). | agent (owner delegated) |
| 2026-11-23 | T47f, parity 1d, 2, phase 5 | Plain-text documents (phase 5 item 29). No new code: a `.txt` file opens in a tab as plain text (no language features), is edited with the history of its document, is saved by the user, autosave or automation under one rule of encoding and line ends, and a dirty one asks before the tab closes (Yes saves, No drops, Cancel keeps the tab) and before TombIDE exits (the exit participant answers the host without blocking the UI thread). Those behaviours were built and tested by the items above (`DocumentsCoreTests`, `DocumentCloseConfirmationTests`, `ExitTests`, `EncodingTests`); this row records that the item is covered by them and by the real TombIDE smoke runs (exit with Cancel and Yes, edit then close then save prompt, kill then draft restored dirty). | agent (owner delegated) |
| 2026-11-23 | T47f, T30, phase 5 | Tests of the documents phase (phase 5 item 30). The list of the item maps to existing suites, and the missing one was added: open (`DocumentsCoreTests`, `CoreCommandsTests`), save (`DocumentsCoreTests`, `EncodingTests`), close and the dirty prompt (`DocumentCloseConfirmationTests`, `ExitTests`, `TabTests`), external change (`ReloadTests`), layout restore (`SessionTests` for the tabs, the caret and the pinned state, and `LayoutTests` for the layout in force), and shortcut from any pane (`ShortcutTests`, 3). The shortcut tests dispatch real `KeyPress` values through the studio `WorkbenchKeyBindings` while no editor has the focus (the state when a pane of the side bar has it): Ctrl+S saves the active document, Ctrl+W asks about the unsaved text and closes the tab, and Ctrl+Z (editor tier) is not handled, so the control keeps it. A positive editor-focused case is not tested here because the focus of a hidden window cannot be set reliably; the routing of the editor tier is covered by the `TombLib.Workbench.Tests` key tests. | agent (owner delegated) |
| 2026-11-23 | T44, T18, T15, 2.6, phase 5 | Packages move to `1.0.0-preview.63` (`NickelonyVersion` in `Directory.Build.props`, `ExternalResources.md`; LanguageServer-ck branch `tombide/codekit-gaps`, `26e6a1d75..bd81a6ff4`, REVIEW_FINDINGS C8 and C9: the two gaps that the host reported, now fixed upstream). C8: `EditorLayout.OpenBeside(uri, beside, kind, tag, activate, isPreview)` opens a preview tab into a new group beside another group. `ReferenceGroupService` first lookup uses it (the `KeepOpen` loop and the `Open` plus `MoveToNewGroup` pair are gone; later lookups still use `Open(group: existing, isPreview: true)`); the layout re-entrancy guard stays because `OpenBeside` publishes one change that the normaliser must not see half done; `layout.Activate(codeTab)` after the split is gone too (`activate: false` keeps the active group). Test change: `ALookupNeverReplacesACodeTab` now asserts that the code tab is still a preview tab (before, it asserted that it had been kept), which is the stronger statement. C9: `DockedPanel.AnchorId` and `Relation` (`Below`, `Above`, `Left`, `Right`, `TabbedWith`). `StudioLayoutPresets` no longer builds an AvalonDock layout model by hand: each built-in layout is a list of `PanePlacement` (edge and size, or an anchor and a relation) and the stored text is what a presenter writes for those placements (`CreatePanelsAsync`: a dock that is never shown, over an empty `EditorLayout`, a `DocumentViewCoordinator` over an empty store and a closer that nothing calls; the coordinator is disposed asynchronously, `NamedLayoutStore` takes the `IUiDispatcher` for it). `StudioPaneCatalog` takes its first placement from the Default list, so a dock with no saved state and the seeded Default text are one arrangement from one source. Arrangement: Default = explorer on the right (320), outline tabbed with it, Script Catalog below it, problems at the bottom (220) with output, find in files and references tabbed with it; Classic = outline left (250), explorer right (250), Script Catalog at the bottom (200) with output, find in files, problems and references tabbed with it. Nothing remains hand-built: the relations express every arrangement of both layouts, and the editor area is the presenter's own. One structural difference, harmless: the right column of Default is now a `LayoutPanel` (vertical) of two panes where the hand-built text used a `LayoutAnchorablePaneGroup`; both are orientable groups with equal shares, and `TheDefaultLayoutHasNoLeftColumnAndSplitsTheRightColumn` reads the orientable interface. New tests: every pane is placed once and after its anchor in both layouts; the dock's first placement is the Default relations. Counts after the bump (Debug x64): TombIDE.ScriptingStudio.Tests 242 (+1 skipped) | agent (owner delegated) |
| 2026-11-23 | T23, T1, T27, T30, 2.5, 6, phase 5 | Deletion of the old WPF studio (last item of phase 5). Deleted: `TombIDE/TombIDE.ScriptingStudio` (the old project, 254 tracked files), `TombLib/TombLib.Scripting.UI` (156), `Tests/TombEditor.Tests/ScriptingStudio` (55 files, 347 tests) and the tests of the legacy UI in `Tests/TombLib.Tests` (46 files deleted, 304 tests fewer in all; `ImmutableCatalogTests`, `DependencyLayeringTests` and `ScriptingPathLayoutTests` lost only the tests of deleted code; `TextSourceTests` stays and `TombLib.Tests` takes `Nickelony.CodeKit.Editor.Wpf` directly, which it had through the legacy UI). Language libraries stay (phase 6 and later need them); nothing of the new code referenced what went. The solution has no entry for the deleted projects. `TombIDE` always registers `AddScriptingStudio()`; `StudioSwitch` (`TOMBIDE_STUDIO`), `LegacyScriptingStudioHostFactory` and `LegacyScriptingRequests` are deleted, and `GameProjectScriptingSource.Ide` (which only the old adapter read) is private. The `IDE.ScriptEditor_*` events and the `Messaging.Scripting` messages stay in `TombIDE.Shared`: nothing subscribes now, and their removal belongs to the `TombIDE.Shared` breakup (T27); `IDE` falls back to its event path, as it did with the switch set. Choice: rename now, not in phase 10: `TombIDE.ScriptingStudio.Next` became `TombIDE/TombIDE.ScriptingStudio` (folder, csproj, solution entry with the same GUID, `AssemblyName` back to the default; the root namespace was already final, so no source file changed) and the composition root `AddScriptingStudioNext` is `AddScriptingStudio` (class `ScriptingStudioServiceCollectionExtensions`), because carrying a `.Next` name through six phases would make every later path wrong. The test project keeps `TombIDE.ScriptingStudio.Tests`. `TombEditor.Tests` lost its studio reference and its Nickelony package references (only the old tests used them) and keeps the Tomb Editor tests (103). `WpfTestApplication` (the process-wide WPF application of the tests) moved from the deleted folder into `TombLib.Scripting.Wpf.Tests`, where it is used; the language libraries lost their `InternalsVisibleTo` for the legacy UI. Architecture tests: `ScriptingAssemblies` has `Studio` instead of `LegacyUi` and `LegacyStudio` and no `Exempt` list (the studio stays forbidden for Layer A); `LegacyAssemblies` is `OutputAssemblies` and takes its output folder from the editor host; the rules `EveryScriptingProject_IsClassified` and `LayerAProjectsThatExist` lost the exemption, the legacy-UI metadata test became an editor-host metadata test, the surface rules no longer load the legacy UI, `LegacyStudio_IsFoundByTheRules` became `Studio_AdapterFilesAreFoundByTheRules` (the profile catalog is a file the project-model rule must find); the host rules say "the studio" where they said "the legacy UI or the studio", and the identifier list of legacy editor types and the three rules and two checks built on it (`NeverUseWhatCodeKitCoversNow` for the host and its tests, the list-names-real-types check, the no-duplicate check, the scanner check) are removed with the types, because a type that no project declares cannot be used and the list would only block the future name of a new class; `StudioArchitectureTests` scans `TombIDE/TombIDE.ScriptingStudio` only. Plan texts: the 0.1 tests bullet, the resume point and phase 10 rename item. Counts (Debug x64): TombLib.Tests 225 (was 529), TombLib.Scripting.Tests 1273 (+1 skipped, was 1285), TombEditor.Tests 103 (was 450), TombLib.Scripting.Wpf.Tests 346 (+2), TombLib.Workbench.Tests 208 (+1), TombIDE.ScriptingStudio.Tests 242 (+1 skipped, was 240), WadTool.Tests 7, SoundTool.Tests 13 | agent (owner delegated) |
| 2026-11-23 | T23, T40, T46, 2.6, phase 5 exit | Phase 5 exit, verified in the real TombIDE (Debug x64 build of the deletion commit; the Release x64 build is clean too and its output holds `Configs\Languages` and `Configs\Themes` only, so nothing depended on the content of the legacy UI). Method: the smoke scripts of `../tomb-gate4-work/scripts` with the switch removed from them (`smoke-studio.ps1` and `smoke-documents.ps1` take `-Engine TRNG|TEN` now, `smoke-ten.ps1` reads `TombIDELog.txt`, the README note is updated), PrintWindow shots that were looked at, `Configs` restored, only own processes killed. TRNG: `smoke.ps1` (project opens, Script tab, `Script.txt` open, no error in `TombIDELog.txt`, exit code 0); `explore-menu.ps1` shot of the Default arrangement (menu row File, Edit, Document, Options, View, toolbar row with the back and forward buttons, `Script.txt` tab, explorer and outline tabs, Script Catalog, bottom group of problems, compiler output, find in files and references, each with its empty-state text, status bar with Row/Column, 0 errors 0 warnings, Windows-1252, Zoom and Reset); `smoke-documents.ps1 -Scenario exit` (typing marks the tab dirty, closing TombIDE shows the three-button save prompt, Escape keeps it open with the file unchanged, closing again and Enter saves `zzz` into `Script.txt` and exits with code 0); `-Scenario tabs` (two restored tabs, Ctrl+Tab switches, `tabs.json` written back). TEN: the same exit scenario on a TEN project (`Gameflow.lua`, status bar UTF-8): the prompt, Cancel, then Yes saves and exits with code 0; the View menu (Toolbar, Zoom, the seven panes, Layout) opened by mouse with `explore-menu.ps1`, View > Layout lists Default (checked), Classic, Reset Layout, Save Layout As and Delete Layout (disabled), a real click on Classic rearranges the dock (outline left, explorer right, one bottom group starting with the Script Catalog), `.tide\state\layout.json` says `Classic`, and a second start of the same project comes back in Classic with `Gameflow.lua` open and the caret at row 1 column 4. Not covered by the scripts: the UI Automation tree of the ElementHost (the studio menus are driven by mouse, as the earlier smoke runs did) and the DPI checklist (owner). Counts: see the deletion row | agent (owner delegated) |
| 2026-11-23 | T17, T33, T35, 2.2, 2.5, phase 6 | `IStudioLanguageModule` and `StudioModuleContext` (phase 6 item 1). One module for each language, a scoped service in Layer D (`Languages/`): `LanguageId`, `Language` (the `IScriptLanguage` of this project, built with the hosts only the studio has, so the studio no longer builds the languages itself), `Register(StudioModuleContext)` for what the bindings of one language share (commands, the settings page, custom editors; once, when the first binding activates) and `Activate(ActiveBinding)` for what belongs to one binding (its features, a server state segment, the first analysis; once for each binding). Both return the registration as an `IDisposable`, undone last in, first out. The context carries the workspace (folders, no game version, no profile id: a module cannot branch on the engine, T33), the bindings of the language, `CommandHost`, `ISettingsRegistry`, `StatusBarService` and the scope's `IServiceProvider`; the services that depend on the documents are resolved from the provider when needed, never in a module constructor, because the documents depend on the module registry (a cycle the container would reject). `ActiveBinding` is one served binding of the profile: its `BindingKey`, module, language, typed options (parsed by the language), the `LanguageBindingContext`, and the feature set, created on first `GetFeatures()` on the UI thread and disposed with the binding (T35: nothing starts before something asks). Two bindings of one language have separate feature sets. A module is not an engine: nothing in `Languages/` names a game | agent (owner delegated) |
| 2026-11-23 | T17, T30, T34, T46, 2.2, 2.7, phase 6 | `ScriptEngineProfileCatalog` (phase 6 item 2; the phase 5 catalog already mapped `TRVersion.Game` to the six bundled profiles and replaced the interim profile selector, so the item adds the override and the test seam). The project-level override is read from `<root>\.tide\settings.json`, key `engine.bindings`, an object with `remove` (binding identities as `BindingKey.ToString()` writes them: `lua`, `classicScript:Scripts`) and `add` (entries shaped like a language of a profile file); an added binding goes after the profile's own, so it never takes a file from them (T37 first match). It is not a setting (it is structure, needed before any module exists), so the settings service leaves the key alone and keeps it when it writes (the store keeps unknown keys). Added entries are validated by the real `ScriptEngineProfileReader` (a one-binding profile carries each entry through it, so root folders, include globs and the language's own options are checked exactly as in a profile file); a broken file, a non-object, a bad entry or a name the profile does not have is logged once through the catalog's logger and ignored, and the profile applies as it is. The file is read when the workspace is created (`GetProfile(game, projectRoot)`), so an edit takes effect at the next project open. The test-only ClassicScript + Lua profile and a two-Lua-bindings profile are JSON in the test project (`TestProfiles`) and reach the studio through a catalog the test builds with a selector (`selectProfileId`), so nothing ships them and `CreateBundled` never contains them (a test pins it). The old global "Enable Lua documents" setting is not migrated (T30) | agent (owner delegated) |
| 2026-11-23 | T17, T35, T37, 2.2, 2.5, phase 6 | Module activation and the document registry (phase 6 item 3). `LanguageBindingRegistry` (scoped) builds an `ActiveBinding` for each binding of the profile whose language has a module, parses its options with the language (issues are logged and the language's defaults run), and answers `FindBinding(path)` through `ScriptEngineProfileMatcher`: the first binding in profile order whose include matches and whose exclude does not owns the file, a file in `.tide` or outside every root owns none, and a binding whose language has no module still owns what it matches, so the file opens as plain text instead of falling to a later binding (decision: a language without a module is inactive, which is the state of GameFlow, TRX and Lua until their modules arrive; the alternative, serving them from the host-less built-in list, would have started language servers without the module that supplies their path and state). Two modules of one language are refused at construction. `LanguageActivationStep` (a startup step; registered by `AddStudioLanguageModules` after the documents slice so the menus keep the order File, Edit, Document, Options) groups the bindings by module, calls `Register` once with all bindings of the language and `Activate` for each, and disposes everything last in, first out with the scope; a module that throws is logged and left out and the others still activate. `DocumentSession.OpenAsync` takes language and features from `FindBinding`; a rename that moves the file into another binding re-attaches the view with the new language and features (`ScriptEditorView.Attach(uri, features, language)`). To break the cycle documents -> registry -> modules -> documents, `DocumentAccess` (scoped) is the small seam the session attaches itself to: it is the `IDocumentSnapshotSource` of the bindings (editor text first, then the store, then the disk decoded as the store does) and gives the modules `GetOpenBuffers()` (the unsaved text of the open editors, UI thread) | agent (owner delegated) |
| 2026-11-23 | T13, T17, T47e, 2.2, phase 6, phase 5 review #6 | ClassicScript module (phase 6 item 4) and ordered startup steps (phase 5 review #6). Module: `ClassicScriptModule` builds `ClassicScriptLanguage` with `ClassicScriptLanguageHost(dispatcher, DocumentAccess.GetOpenBuffers)` and the translated labels (the `TODO(phase 5, "language labels")` is gone). `Register` (once): the settings page (`ClassicScriptSettings`: `sectionSeparators` on, `build.onSave` off until the NG_Scripter.NET parity sign-off as T13 says, the temporary `build.useNgCenter` and `build.useNewIncludeMethod`), the commands, and the section separators. `Activate` (each binding): for the TRNG dialect the `NgScripterDiagnosticsSource` is told of every change that can alter the result (any editor change through `AttachedDocumentChanged`, any save, any file changed on disk through `ClassicScriptFilesListener`, which replaces the Documents-slice `LanguageFilesNotifier` that walked the open views) and runs once at open (the warm-up), so the project problems exist before a file is opened; the TR4 dialect has the regex provider and nothing to wire. `ClassicScriptLanguage.CreateFeatures` now returns `ClassicScriptFeatureSet` (features plus the public `IndexService`), the one thing a host command needs that no provider slot covers. Commands: `classicScript.typeFirstAvailableId` (Document menu; no default key, F1 is the palette), `classicScript.newInclude` (Ctrl+F5; creates the file through `NewFileService`, then writes `\r\n#INCLUDE "relative"` at the caret of the editor that asked) and `classicScript.openManual` (Help menu). Decisions: Reindent Code and open link are generic, not ClassicScript commands: `document.reindent` is available when the language has a formatting provider and `edit.openLink` (F5) when it has a document link provider, both in `EditCommands`, so Lua (reindent, require links) gets them without code (a feature exists when its provider does, T33); the editor context menu entries of WinForms are not built (the surface has no context-menu placement for editor commands yet, phase 8). The file-name completion of `#INCLUDE "` is `ClassicScriptIncludeCompletionProvider` in the language library (UI-free: the request carries the document path), a wrapper that answers that line (the `.txt` files below the folder of the document, relative with backslashes, the document and `.tide` left out, the typed path replaced, trigger character `"`) and hands every other request to the provider of the language; the plan said "a provider slot of this module", and a wrapper in Layer A reaches the same slot with no WPF. Section separators: `SectionSeparatorRenderer` over the document symbols (sections and levels), refreshed after the text settles, per view through the new `DocumentSession.ViewOpened/ViewClosing` events, switched live by the setting. The string table editor is not built yet (the MVVM rewrite is its own item below): language files open in the text editor, which is WinForms' "View Code". Review #6: `IStudioStartupStep` and `IStudioStopStep` have an explicit `StudioStage` (`Load`, `Services`, `Commands`, `Window`, `Modules`, `Session`, `Drafts`); the host and the test harness sort with `StudioSteps.Order` (stable, so the registration order decides inside a stage, which is what orders the menus); modules activate after the window and before the session restore, so the menus a module creates (Help) come after the core menus and a restored tab opens with its language; `StepOrderTests` pins the resolved start and stop order | agent (owner delegated) |
| 2026-11-23 | T43, T38, phase 5 review #7 | Setting notifications on the UI thread, once at the source. `SettingsService` takes an optional `post` hook (`Action<Action>`): the change batch found by a write or a reload is raised through it, in order, so `SettingChanged` and every `Subscribe` handler run where the application says; without the hook (Tomb Editor, the neutral tests) they run on the thread that made the change, which the XML docs now say. The studio passes a hook over `IUiDispatcher` that runs the batch directly when it is already on the UI thread and posts it otherwise, so no subscriber marshals by hand and `ViewCommands` may call `host.RaiseStateChanged` from its handler. The hand-marshalling in `DocumentAutosaveService` and `WorkbenchViewModel` stays (harmless, and removing it is not needed for correctness). Test: a value written on a pool thread notifies its subscriber and the event once, on the UI thread (`SettingsThreadTests`) | agent (owner delegated) |
| 2026-11-23 | T15, T17, 2.5, phase 5 review #8 | Panes are open to modules. `IStudioPaneRegistry` (public, on `StudioModuleContext.Panes`) takes a `StudioPaneDefinition` (id, localized title, content factory, side, size); `StudioPaneHost` adds the pane to the live dock (the modules activate after the window is built; a pane registered before the dock waits for `PaneCommands`, which attaches it), registers a `view.pane.<id>` View menu command that shows and hides it and is checked while visible, and on disposal hides the pane and removes the command (the docking library cannot remove a panel). Ids of the studio's seven panes and duplicates are refused. A module pane is placed by side only, never by anchor, because CodeKit preview.64 has not fixed finding B1 yet (placing beside an anchor that sits in a user-docked group deletes both panels); the saved arrangement of a layout that predates the pane does not name it, so it keeps the side it was added on. `IStudioPaneContributor` (the content of the seven fixed panes, phase 7) is public now too. Module pane commands declare no default key (they are created when the module activates, after the key catalog is fixed) | agent (owner delegated) |
| 2026-11-23 | T17, 2.2, 2.5, phase 5 review #5 | Editor seam in the documents core. A tab's tag is an `IStudioEditor` (editor id, element, document, `TextView`, `HasPendingEdits`); the text editor is `TextStudioEditor` over `ScriptEditorView` (id `text`), a custom editor is anything a module's `IStudioEditorFactory` makes. `StudioEditorRegistry` (scoped; `StudioModuleContext.Editors`) maps a `CustomEditorContribution.EditorId` to its factory. `DocumentSession.OpenAsync(path, ..., editorId, ...)` picks the editor: the id asked for (Open With, a restored tab) first, else the first default contribution of the language of the file whose pattern and content check match and that has a factory, else the text editor; a factory that returns `null` (cannot show the file) falls back to the text editor, and a contribution whose module is not loaded does too. `ViewOf` still answers the text view (null for another editor), so the Edit commands, the status bar position and navigation to a range are simply unavailable for a custom editor; the document-level consumers go through the neutral side: the modified-document listing counts every `IStudioEditor` tab, `tabs.json` lists every tab with its `EditorId` (a custom editor saves no caret, its tab comes back as the same editor), the restore passes the id to `OpenAsync`, and a closed tab disposes its editor (a text editor through the recorder and the view, as before). The file format is additive (`TabState.EditorId` optional, version unchanged). Rebinding when a module activates after the restore does not arise: the `Modules` stage runs before `Session`, so a restored tab opens with its language and editor; a rename that changes the owner re-attaches the text view as before (a custom editor does not follow a rename to another language yet). One open limit for the string table step: `Layout.FindTab(uri)` finds a document's existing tab in a group whatever its editor, so "Open With" the text editor next to a string table in the same group needs a tab identity that includes the editor id | agent (owner delegated) |
| 2026-11-23 | T13, T24, T36, D3, D8, 2.2, phase 6, phase 7 (Problems, Output) | Builders, the Build command, build on save, and the Problems and Output cores (phase 6 items 5 and 7, the "Build (T24)" item, and the pulled-forward Problems list and Output). Builders: the Layer A `ScriptBuilderRegistry` already created the five builders; the studio creates it per project with a settings function over `ClassicScriptSettings.UseNgCenter` and `UseNewIncludeMethod`, so the compiler follows the setting at the moment a build starts and there is no engine picker (T12). `BuildService` (scoped) runs the builders of the profile in profile order, stops at the first failure (a later builder may need its output), merges the problems into the one `Build` list of `ProblemsService` and the lines into `OutputService`, cancels a run in progress when a newer one starts, never shows a dialog and never takes the focus; a failed run shows the output pane without activating it. The Build command (`build.run`, F9, a Build menu after Options, a Main toolbar button) saves the modified documents first as WinForms did (these saves are part of the build, so `IsSavingForBuild` keeps them from starting a build on save), and is unavailable with the reason when the profile has no builder (TEN, TRX). Build on save (`BuildOnSaveService`, stage Modules): only a user save builds (`DocumentSaveOrigin.User`; autosave and automation never do, T36); whether it builds is the `<language>.build.onSave` setting of the language that owns the saved file (found by id in the settings registry, so the service names no language; ClassicScript declares it, default off until the parity sign-off), the builders are the ones whose triggers match the saved file, and a triggered builder that cannot build on save (NG_Center, the external compilers) turns the whole save into no build (D8); saves in a burst are coalesced by a 150 ms timer so Save All builds once. The plan says "setting per language"; it is per language by id convention, with capability decided by the builder. Problems: `ProblemsService` owns one CodeKit `ProblemTracker`; every binding whose feature set has a diagnostics source or a workspace diagnostics source feeds it generically (per-document diagnostics get their line from the text of the open document, the closed files come from the workspace diagnostics, so an error in an unopened include is listed, T47c), the ClassicScript module adds its project problems (no line) as a separate source, the build is the `Build` source, and the counts of the status bar follow the tracker. The list is a sortable virtualized `DataGrid` over `ProblemsViewModel` (severity, description, source, file relative to the script folder, row); Enter or a double-click goes to the place through the navigation service. Output: `OutputService` keeps up to 20,000 lines with the first file link of each (`OutputLinkScanner`), `OutputViewModel` and a virtualized list with clear, copy, word wrap, auto-scroll and a double-click that opens the link. Not done yet from the phase 7 items: the Problems filters, scope selector and persistence, grouping by file, and theme-resource colours for the output (the severity colours are fixed), the per-document diagnostics of the TR4 regex provider (no source events) | agent (owner delegated) |
| 2026-11-23 | T33, T34, 2.2, 2.7, phase 6 | Engine script integrations for TR4 and TRNG (phase 6 item 6, partly; the item stays unticked until the other engines have theirs). `TombLib.Scripting.Engines/Integration`: `ClassicScriptIntegration` (TR4) and `TrngScriptIntegration : ClassicScriptIntegration, ITrngScriptIntegration` (the plugin entry and the NG string), created by `ScriptIntegrationRegistry` by id (`tr4`, `trng`, `BuiltInIds`); the profile files name them (`"integration"`) and `ScriptEngineProfileReader` now checks the integration id against the registry (the check the phase 2 row deferred). They read through the injected `IDocumentSnapshotSource` (open buffer first, else disk) and return one `WorkspaceEdit` with the changes of both files, built with the existing writers: register = the `[Level]` block appended to `Script.txt` (text identical to the old `ScriptGenerator`, pinned by a golden test) plus the level name in the language file (the first `EMPTY STRING SLOT`, else an `[ExtraNG]` string, as the writer always did); rename = the script entry and the string. A file the engine does not have is left out of the edit instead of failing the request. `ScriptWorkspace` gets the init properties `MainScriptFile` and `DefaultLanguageFile` (the 2.7 contract rows already exist in the host source), which the factory fills, so an integration names no path of its own. The studio registers one `IScriptIntegrationFactory` per built-in id over `DocumentAccess`, so the router of phase 5 finds it. The "NG string on the last line is not found" quirk that the phase 2 writer kept stays as it was (TODO in `ClassicScriptLanguageFileWriter`): fixing it changes the writer's behaviour and the TRNG integration tests do not need it. Not done: GameFlow (TR2/TR3), TEN (`Gameflow.lua`, `Strings.lua`, the new level file), TRX and the test-only ClassicScript + Lua integration, the golden files for those generators, and ProjectMaster's own use of the new path (it still translates through the legacy events until the old `ScriptGenerator` is retired). Tests: `ClassicScriptIntegrationTests` (7: golden block, register over two files in one edit, status through the snapshot source, rename, a missing file, plugin and NG string, the registry), `LevelRequestTests` in the studio (an open script is edited in its tab and stays unsaved, the closed language file is written, one undo step brings the open script back; rename) | agent (owner delegated) |
| 2026-11-23 | T18, T29, T33, T46, D4, T45, phase 7 (Script Catalog core, Explorer tree) | Script Catalog core and the Explorer tree, pulled forward for the TRNG milestone. Script Catalog: `ScriptCatalogSourceRegistry.Create(CatalogSource, LanguageBindingContext?)` (Layer A, next to the built-in ids) gives the reader of a profile's source; `ScriptCatalogViewModel` loads the categories of every source of the profile once on the thread pool (the ClassicScript binding supplies its reference data context), wraps each row in a record with a lower-case search key of every value and the description (no `DataView.RowFilter`, so `[`, `]` and quotes are plain text), searches after a 200 ms pause, keeps the search text and clears the selected row on a category change, and cycles the category (`MoveCategory`, Ctrl+PageUp/PageDown and the wheel over the closed drop-down in the view). The grid never gets a long-text column (`CatalogCategory.GridColumns`). The view is a category drop-down with counts, a search box, a read-only virtualized `DataGrid` and a footer; columns are built by the view from the metadata of the selected catalog (they differ per catalog), which is the one piece of code-behind beyond forwarding. Not done: the current-cell model, the Description toggle, "Open as table", column hiding by priority, copy and the descriptions in the reference group (the later phase 7 items), so the "Script Catalog core" item is ticked and the view item is not; the plugin-mnemonics merge is tested in Layer A (`NgReferenceCatalogSource`), the studio tests cover loading, search and columns. Explorer: `ExplorerViewModel` is a `TreeListController` over a `FileTreeSource` of the script folder with an entry filter from the language bindings: Show All Files off lists only files a binding owns (and every folder), on lists everything below the script root with the unowned files dimmed, `.tide` is hidden in both modes (the shared T46 exclusion, also when the script folder is the project folder), the filter box uses the library filter, Enter or a double-click opens the file through the document session, and the watcher keeps the folders current; the view hosts the library `TreeListView` with a refresh, a collapse-all and the Show All Files toggle. Icons are the library glyph hook for now (folder and file symbols), not the file icons of D4. Not done (so the Explorer items stay unticked): required files marked and confirmed, file operations, drag and drop, the clipboard, problem badges, reveal active file and the persisted expansion | agent (owner delegated) |
| 2026-11-23 | T13, T45, phase 6 TRNG usable milestone | TRNG usable milestone check on the synthetic corpus (no owner TRNG projects; the owner's acceptance of the synthetic corpus is pending and the item is not ticked). Real TombIDE (Debug x64 build of the branch), a TRNG project made from the shipped preset: `Script.txt` opens highlighted with its section separators and no error on a clean script; the Explorer lists `English.txt` and `Script.txt`; the Script Catalog lists 1,043 mnemonic constants (the first of its categories); the Problems list shows the NG_Scripter.NET diagnostics (`Objects.h` and plugin warnings, the language file's tag warnings, a typed error with its row) and, for a script with an error, the analysis-stopped note; the toolbar Build button (the F9 key is the same command) writes `Engine\Script.dat` (213 bytes) and the status bar says "Build succeeded", a script with an error says "Build failed" and the same error appears from the `Build` source. (The in-app F9 and a mouse click in the editor were disturbed by a parallel session typing into the foreground window during two of five runs, so the key itself is covered by the tests and the toolbar button by the screenshot; the duplicate rows that the analysis and the build both report are folded into one row in the list, while the status bar counts still add both.) Timings, T13 harness rerun at the branch pin (NG_Scripter.NET `6cbffc5`, library built Release through the tomb-gate4 project references, clean path under `tomb-gate4-work`, 20 warm runs): `GetDiagnosticsAsync` cold / warm median / p95 ms: small 84 / 4.6 / 6.7, corpus 89 / 6.2 / 8.1, large (8,358 lines) 126 / 36.8 / 49.0; `Analyze` warm median: 4.5 / 6.0 / 29.7; `Compile` warm median / p95: 10.7 / 20.8, 11.9 / 28.5, 30.3 / 47.1. They match the phase 0 spike (5.2 / 5.8 / 28.6 diagnostics, 10.6 / 9.5 / 27.7 compile) within the noise of a machine with two other sessions running (the large diagnostics run is 8 ms slower). Determinism for the byte comparison: two runs with `DeterministicSeed` 12345 write byte-identical `Script.dat` on all three (217, 1,811 and 60,037 bytes). The byte comparison with `NG_Center.exe` itself could not be repeated: started non-interactively from a scratch copy of `TIDE/NGC` as `NGCompiler` calls it, NG_Center did not finish within 180 s on `small` (the spike ran it in 2.4-57 s from an interactive session), so the spike's result stands (equal-length pairs differ only inside the padding window of NG_Scripter.NET's own run-to-run variance; language files identical; no divergence from `PARITY-DECISIONS.md` in the output bytes) and the rerun is left to the owner's real projects | agent (owner delegated) |
| 2026-11-23 | T19, phase 10 | Owner rule: WinForms parity is the default, not a ceiling. Match what WinForms does by default, but when there is an objective way to make a feature significantly better (fewer steps, no data loss, accessibility, consistency with the rest of the studio or with VS Code conventions, performance), do the better thing and record it in the decision log as a deliberate deviation (what WinForms did, what the studio does, why it is better), so the phase 10 parity pass treats it as intended. Keep the muscle memory of users (default shortcuts, menu locations) unless the gain is clear. Rows of that kind start with "Deviation:" | owner |
| 2026-11-23 | T44, T15, 2.6, phase 6 | Packages move to `1.0.0-preview.64` (`NickelonyVersion`, `ExternalResources.md`; LanguageServer-ck `bd81a6ff4..7aa4e949a`: anchor placement inside pane groups fixed (B1), side-only panels no longer join anchored panes (B4), message box access keys, completion selection without dispatcher pumping; no public API change). The restriction of the "Panes are open to modules" row is lifted: `StudioPaneDefinition` has `AnchorId` and `Relation` (default `Below`), `StudioPaneHost` passes them to `DockedPanel`. A pane whose anchor is not in the layout (never added, or a module that is not active) stands on its side, which is the docking library's rule, so a module need not know the arrangement; the saved arrangement of a layout that already names the pane still wins. A pane without an anchor joins the other side-only panes of its edge as a tab (B4). Tests (`ModulePaneTests`): a pane placed below the problems pane after the user wrapped that pane in a pane group keeps every pane of the studio in the layout and gets a pane of its own; an unknown anchor falls back to the side. Counts after the bump: TombIDE.ScriptingStudio.Tests 297 (+1 skipped) | agent (owner delegated) |
| 2026-11-23 | T40, T36, T46, T47a, 2.5, phase 5 | Phase 5 review (`ad8df8be0..d6a38a920`, part A of the host side): 20 findings. Fixed on `fix/phase5-review` in `20e174a68` (1, 2, 11, 16), `1db33e9bc` (3), `68d72e28d` (4), `43415e8bb` (9, 10, 13), `d058c1210` (14), `55e5736ad` (15, 17, 18 except the resume point, 19, 20) and this commit (the log). #5-#8 belong to the phase 6 work (documents editor seam, startup and stop stages, `ISettings` threading, public pane registration); part B (LanguageServer) is upstream. Not fixed: #12 (`DocumentSession.OpenOptionsFor` reads a game script twice, the second read races the store's read: it lives in the open path that phase 6 reworks for #5, so the fix, deciding the Windows-1252 default from the bytes the store read through a format hook, goes with it); the explorer deletes of phase 7 still need the no-recycle-bin rule of #4 (`IRecycleBin.CanRecycle` exists now); `TheRealRecycleBin_TakesTheFile` stays opt-in. Tests: studio 270 passed, 1 skipped (+28), `TombLib.Scripting.Tests` 1275 passed, 1 skipped (+2), the other six projects unchanged. Smoke in the real TombIDE built from the fix worktree (TRNG project, PrintWindow, Configs restored): Back to Start Window ends the process with exit code 0 and a new process shows the start window; Exit TombIDE ends with code 0 and starts nothing; changing the levels folder and answering Yes restarts into the same project with the new path saved (`tomb4.trproj` holds it), and the new process creates its first window after the old process exited (old exit 08:17:40.641, first window 08:17:41.731) | agent (owner delegated) |
| 2026-11-23 | T40, 2.5, phase 5 | Close and restart of the main form (review #1, #2, #11). Cause of #1: the side bar sets `DialogResult.OK`, the first close is always cancelled, and WinForms resets the result of a modal form when a close is cancelled, so the deferred `Close()` ended the dialog with Cancel and `FormStart` exited. `AsyncCloseGate` (extracted from `FormMain`, so a test shows a real modal dialog) keeps the result of the first close and sets it again once the question was agreed and the studio stopped; `ConfirmAsync`, `StopAsync` and `Finish(result)` are public to the form so the restart uses the same stop. Restart after a path change (#2): question, stop (session, drafts, scope), paths changed, dialog ends with `DialogResult.Retry`, `FormStart` keeps the start info, and `Main` starts the new process after `Run` returned (windows, studio, log gone); the new process starts with `--wait-for-exit <pid>` and waits (30 s at most) for the old one to exit before it opens anything. The path change moved after the stop on purpose: the stop steps save the session under the paths the studio worked with. The executable of the restart is `Application.ExecutablePath` (the old code used `Assembly.GetExecutingAssembly().Location`, which is the dll in .NET 8). Windows shutdown or task manager close with nothing unsaved closes at once (`IScriptingStudioHost.HasUnsavedWork` over `IStudioUnsavedWorkSource`, a separate interface so `IStudioCloseParticipant` keeps one member); with unsaved work it is refused, as before. Deliberate deviation from WinForms (owner rule 2026-11-23): WinForms closed synchronously and its restart skipped the studio's shutdown work; we stop the studio properly and never start the new process while the old one holds the files. Tests: `MainFormCloseTests` (twelve; the forms are created on the STA thread that shows them, because a control made on the test thread installs a WinForms synchronization context there and hangs every later async test) | agent (owner delegated) |
| 2026-11-23 | T36, T47f, 2.5, phase 5 | Save conflict question (review #3). A save that finds the file changed by another program (Decide later in the external-change prompt, or a change the watcher missed) used to offer only Retry, which met the same stamp forever. `SaveUntilDoneAsync` (Save, Save All, the tab close, the exit, the encoding service) asks instead: Overwrite file, Reload from disk, Save As... and Cancel; Cancel is the default and the answer of a closed box. Deliberate deviation from WinForms (owner rule 2026-11-23): WinForms wrote the file without a word, which silently lost the other program's change and had no way to keep both; we keep Overwrite as one click (the WinForms outcome, so the muscle memory is there), add Reload and Save As so neither text is lost unless the user says so, and never offer a retry that cannot succeed. The choices carry the stamp the save observed (`DocumentSaveResult.ObservedStamp`, `DocumentSession.ResolveConflictAsync` over `ResolveExternalConflictAsync`), so a file that changed again is a new conflict and is never overwritten; a cancelled or failed Save As asks again, so the user is never trapped; Retry stays for real write failures (a read-only file). Reload is announced as `TextDropped`, so its draft goes; Overwrite is a save of the user. The Save As flow moved from `FileCommands` into `DocumentCloseConfirmation.SaveAsAnotherFileAsync` and the command uses it | agent (owner delegated) |
| 2026-11-23 | T47f, 2.5, phase 5 | Legacy backups (review #4). After Yes only the backups that were restored, or whose original file is gone, are binned; a backup whose original failed to open or whose read threw stays (it may be the only copy; the question comes back at the next start, which is the price of never losing it). `IRecycleBin.CanRecycle(path)` is false on a network share or a non-fixed drive, where `FileSystem.DeleteFile(..., OnlyErrorDialogs, SendToRecycleBin)` would erase without a question; those backups are deleted only after a Yes to a risky question that lists them, and No leaves them. `OperationCanceledException` from a cancelled shell dialog no longer aborts the startup step. Deliberate deviation from WinForms: it deleted backups on No, permanently and unasked, and never kept one whose restore failed. The same rule applies to the explorer deletes of phase 7 | agent (owner delegated) |
| 2026-11-23 | T36, T46, phase 5, phase 9 | Review #9, #10, #13. `DocumentSession.ApplyEditAsync(saveOpenCleanDocuments)`, passed by `DocumentEditSink` only (the silent actions of ProjectMaster), saves as an Automation save the documents a tab showed without unsaved text before the edit, after a completed replacement; an editor that did not publish its typing counts as unsaved (a test caught the version that read only the store: it saved the user's typing). This is the WinForms finishing rule (parity inventory 10), so phase 9 only tests it per request; the edit of a code action or a rename the user asked for in the editor keeps the file unsaved, because the user who sees the tab decides (WinForms had no editor-side edits of this kind). `ProjectStateService.IsAllowed` refuses a network path only when neither the project root nor the script folder is on a network share, so a project on a UNC path restores its tabs, session and drafts (WinForms had no restore). `_lastPass` of `DocumentReloadService` is volatile | agent (owner delegated) |
| 2026-11-23 | T3, phase 5 | Review #14, #15, #17, #19, #20. `TRXIncompleteJson5ResilienceTests` is back in `Tests/TombLib.Scripting.Tests/TRX` against the live services (completion service, hover service, `TrxTextAnalyzer`, `CompletionManager`): every caret offset of twelve unfinished JSON5 fragments, also with a quote typed first; it found nothing. `IDE.CanClose()` is `[Obsolete]` and not deleted, because the dead `IdeScriptingLifecycleService` still calls it and phase 9 removes both. `LuaIndentationStrategy` and the three types only it used are deleted (the Lua indentation rules are in `language-configuration.json`). The fixed `Task.Delay` of negative assertions are signals now (`QuestionsWaitingForTheMainWindow`, `LastPass`, `RestoredDraftQuestionsOpen` and the autosaver's `LastPass`, all internal and for the tests). The four `!` of product code and the stray CR of `TombIDE.csproj` are gone; the stale plan text is reworded (scope, history of the old studio and its stopgap, the log file, the `.Next` names, phase 6 item 2) | agent (owner delegated) |
| 2026-11-23 | T23, phase 5 review, phase 6 | Merge of `fix/phase5-review` (7 commits `20e174a68..6ad19c58f`: the close, switch and restart flow, the save-conflict dialog, the legacy backups, nits) into the long-lived branch. Conflicts: the decision-log rows and the profile-catalog checklist item of the plan (both kept: the checklist item stays ticked), `ScriptEngineProfileCatalog.CreateBundled` (the `??` throw of the review plus the reader and logger arguments of the override). One test changed because the merged rule contradicts it: the fixer's review #9 makes a silent request (ProjectMaster, the script requests) save an open document that had no unsaved text, as WinForms did, so `LevelRequestTests` now expects the registered open script to be saved and not modified (the undo step still brings the text back in the buffer, unsaved). Finding #12 (the Windows-1252 default of `OpenOptionsFor`) was left to the open path rework of the string table step | agent (owner delegated) |
| 2026-11-23 | T41, T33, T34, phase 6 (TRX module) | Owner: TRX level registration (T41 changes from "a later feature" to a phase 6 TRX module item; parity-floor deviation, WinForms had no TRX engine). `RegisterLevelAsync` of the TRX integration really adds the level to the TRX gameflow file. Hard rule: the file is never reserialized; comments, custom spacing and indentation survive, and the result is one `WorkspaceEdit` with a single positional insert while every other byte stays. The levels array and its last regular level element are found with the tolerant JSON5 tooling of the TRX language (its tokenizer), not a JSON parser plus a writer; the entry goes after the last regular level, a comma is added only when the previous element has none (an existing trailing-comma style is kept), the indentation, property order, spacing and line endings of the neighbouring element are copied, and the fields are the minimal set the neighbours and the TRX template use. When the array or its last element is not found unambiguously, or the file does not parse there, nothing changes, a warning is logged (NLog) and the user is told the level was not added to the script; nothing is guessed. `RenameLevelAsync` keeps the title-only rename. Implementation and tests: the TRX module step | owner |
| 2026-11-23 | T47e, 1.5, phase 6 (ClassicScript) | Owner: TR4 mnemonics are low priority. `ClassicScriptMnemonicCatalogService.CreateSnapshot` always used `NgDialect.Trng`, so TR4 completion, hover and highlighting offered TRNG constants that plain TR4 script cannot use. Done only if small (the dialect of the binding reaches the service, and TR4 gets the mnemonic set of `ClassicScriptLanguageService(NgDialect.Tr4)`), with a test; otherwise deferred and recorded here | owner |
| 2026-11-23 | T47e, 1.5, phase 6 (ClassicScript) | Owner: slot indices are decided and done. `NgReferenceCatalogSource` lists the `Objects.h` of the project with the stock list as the fallback, as the compiler (`ObjectsHCatalog`) does; the open question of the plan about Moveable and Static slot indices is answered by that | owner |
| 2026-11-23 | T17, T19, T36, T47f, parity 11, 2.2, 2.5, phase 6 | String table editor (phase 6 item "String-table editor rewritten as MVVM"). Design (owner direction 2026-11-23): the grid is a second CodeKit view of the document, not a loader of its own. `StringTableDocumentView` derives from `DocumentTextViewBase` (publish delay zero, the "buffer" is a string) and attaches through `IDocumentViewCoordinator.AttachViewAsync`, the same call `ScriptEditorView.OpenAsync` makes; the coordinator refreshes it with the store text, hands it the delete lease, merges an overtaken publication, so one dirty state, one save, one reload and conflict path and one language-server mirror serve the grid and the text view, and both can be open side by side. `ClassicScriptStringTableWriter` is not used to save. A cell commit is a minimal text edit: `ClassicScriptStringTableText` (language library, UI-free, over the existing parser, which stays the validator) finds the span of each row and makes `SetValue`, `AddRow` and `RemoveLastRow` edits that replace only that span (the content of the row up to its comment; the line of a new ExtraNG row `id: NULL`, id after the last; the line with its preceding line ending for a removal), so comments, blank lines, spacing and the line endings of the file stay; the new text is published at once through `ApplyRequested` of the base (each commit, never held back as pending edits, so the text view follows live and a delete, rename or reload is never blocked). Edits normalize as before (empty, blank or `[`-leading becomes `NULL`; `;` and line breaks are escaped). `RefreshAsync` (the base calls `ReplaceText`) parses the text again and `StringTableViewModel` updates the rows in place (same section names: every row object stays, so the selection, the scroll position and an edit in progress stay; other sections: built again around the selected one). A text that is no string table (a parser diagnostic) makes the grid read-only with the message "fix it in the code view" and a View Code button, and nothing writes the file. Undo: no stack of its own. `StringTableHistory` joins the line of recorders of the document history (`DocumentHistoryTracker.Join`) with a lease; while it holds the recording it records each text change (its own, and the ones another view published, which the store refreshes it with) as a text entry, never while an undo or redo runs (`Tracker.RunningEntry`), and while a text view holds the recording that view records and the grid stays quiet, so a change is recorded once. `edit.undo` and `edit.redo` go to `DocumentHistoryTracker.UndoAsync` for an editor without a text view (new `DocumentSession.ActiveEditor`; Save, Save As and the encoding status read the active editor too), and Ctrl+Z in either view undoes the same edit. Cut, copy and paste of a whole cell are routed commands handled by the grid (cut empties the cell, which becomes `NULL`); while a cell is in edit mode (`IStudioEditor.IsTextInputActive`) undo, redo and the clipboard commands of the studio are unavailable so the box of the cell keeps its own keys. Scoped shortcuts are key bindings of the grid control (Ctrl+Left and Ctrl+Right between the section tabs, Delete clears the string, Ctrl+Delete removes the last ExtraNG string), the grid is an `EditorKeyScope` editor; Enter commits a cell, Ctrl+Enter or Shift+Enter put a line break in it; Ctrl+wheel zooms 25% to 400% in steps of 15; tabs per section as WinForms; rows virtualize (`EnableRowVirtualization`, recycling; a test realizes under 200 of 5000 rows). Tabs: `DocumentSession.OpenAsync` with an explicit `editorId` that differs from the editor of the tab the group already holds for the file opens the requested editor in a group beside it (`EditorLayout.OpenBeside`, right) or finds it where it is open already, never refuses; `View Code` (button, Document menu `classicScript.viewCode`) opens the text editor that way and `View as String Table` (`classicScript.openStringTable`) the other way; `tabs.json` lists and restores one tab per file and editor (the dedupe key is the file and the editor id), each with its `EditorId`. Deliberate deviations from WinForms (owner rule of 2026-11-23): Deviation: WinForms had one view at a time ("View Code" toggled and the editor reloaded the file); the studio shows both at once and live. Deviation: WinForms regenerated the whole file with a three-line header and dropped every comment on save; the studio edits only the changed span, so nothing in the file is lost. Deviation: removing the last ExtraNG string asked "cannot be undone"; the removal is one undo step of the document, so there is no question, and an unavailable removal (not an ExtraNG section) is a disabled command and not a "not allowed" box. Deviation: the string colours LightSalmon and grey were fixed dark colours; `NULL` strings use the muted text brush of the theme and the others the text brush. Deviation: a malformed file opens read-only with its reason instead of silently dropping the rows the old reader did not understand (and writing the file without them on save). Not done here: the status bar fields "Row: n" and "Selected: n" of the table (the status contributors read the text view; phase 7 status work), Content Explorer mirroring of the selected section, zoom commands on the View menu keys for the table (the wheel works), the Row/column sort and resize remain off as in WinForms. Review #12 of phase 5 (the Windows-1252 default of `OpenOptionsFor` reads a game script twice) is not fixed: the store has no hook that chooses the encoding from the bytes it read, so it needs a CodeKit option (a selector from the detected bytes to the candidate encodings in `DocumentOpenOptions`); recorded as an upstream gap. Tests: `ClassicScriptStringTableTextTests` (12: running ids and hex, minimal edits keep comments and line endings, NULL normalization, add and remove at the end of the file with and without a final line ending, an invalid text has no edits, a 2000-row table), `StringTableEditorTests` (13: opens as a table, an edit of the grid is the minimal edit in the text view and the reverse, one undo across both views and redo, the grid alone records and `edit.undo` undoes to the clean state, save from either view, an unparsable file stays read-only and unmodified and follows the fix made in the code view, add and remove as undoable edits, clear and the section keys, View Code opens beside and asking again finds the tabs, both tabs restored with their editor ids, closing the table leaves the text view with its change, virtualization and scoped keys). Smoke in the real TombIDE (TRNG preset, tabs.json with a table tab and a code tab): the table and the code open side by side in two groups (PrintWindow). The studio count is 338 passed (+1 skipped) | agent (owner delegated) |
| 2026-11-23 | T47e, T33, 1.5, parity 1b and 1c, phase 6 (ClassicScript leftovers) | ClassicScript leftovers of the first phase 6 step. (1) Editor context menu: `EditorContextMenus` (`Editing/`, scoped) gives every text editor the context menu of the workbench surface (`WorkbenchSurfaceEmitter.CreateContextMenu`, so the entries are command ids and title, key and availability come from the commands, as in the menus and the palette; the entries are asked each time the menu opens, so a file that moved to another language shows the entries of the new one). The entries are those of WinForms (parity 1c): Cut, Copy, Paste, a separator, Comment out and Uncomment selected lines (script languages only, not plain text), a separator, Toggle Bookmark, then the groups that modules add through `IStudioEditorMenus.Add(language, commandIds)` (public, on `StudioModuleContext.EditorMenus`): the ClassicScript module adds "Type First Available ID" and "New File at Caret Position" in their own group. A right-click with no selection moves the caret under the mouse, as WinForms did. New core commands that the menu needs: `document.commentLines` and `document.uncommentLines` (Document menu, no default key, as in WinForms), `edit.toggleBookmark` (Document menu, Ctrl+B as in WinForms); the other bookmark commands (previous, next, clear) and Convert Tabs/Spaces stay for the settings and commands work of phase 8. (2) "Add level" is not a user command of the module: registering a level is the script request path that phase 5 built (`IScriptingStudioRequests.RegisterLevelAsync` through the engine integration, used by ProjectMaster, which owns the level data: the ambient sound id depends on the game version, and a module must not know the game, T33); a prompt-driven command would need those values, so a user-facing command is left to phase 7 (ProjectMaster level actions inside the studio). (3) Owner item B, TR4 mnemonics, done (it was small): `ClassicScriptMnemonicCatalogService` takes the dialect of the binding (the language passes `options.Dialect`), builds its snapshot from the language service of that dialect, and a dialect whose service has no mnemonic catalog has no constants; the snapshots are cached per dialect, so completion, hover and the index service of a TR4 binding no longer offer the constants of NG_Scripter's constants file (test: `ADD_BLOOD` is a constant of the TRNG dialect and none of TR4). Tests: `EditorContextMenuTests` (4: the ClassicScript entries, the plain text entries, comment and bookmark commands on the caret line, the comment commands unavailable in plain text), the mnemonic test above | agent (owner delegated) |
| 2026-11-23 | T17, T33, T47e, 2.2, 2.5, parity 1a, phase 6 (GameFlow module) | GameFlow module (phase 6 item "GameFlow module"). `GameFlowModule` (`Languages/GameFlow/`) builds `GameFlowLanguage` (no host: no server, no project-wide analysis), so the bindings of the TR2 and TR3 profiles now activate and a `Script.txt` of such a project opens with completion, hover, definitions, diagnostics, folding and document symbols (before this a language without a module opened as plain text). `Register` (once): the settings page `GameFlowSettings` (`gameFlow.build.pauseCompiler`, the "Show Logs After Build" of WinForms, which tied the pause of the compiler window to it; the build settings function of the studio reads it through the new `getPauseGameFlowCompiler` argument of `ScriptBuilderRegistry`), and the two Help commands of the module, `gameFlow.openManual` (TRGameflow.pdf) and `gameFlow.openExtraCommandsManual` ("tomb3 Extra Commands", TRGameflow extra commands.pdf, listed for TR2 as well, as WinForms did, because the module does not know the game); both go through `IFileShell` and a manual that is not installed shows a message (Deviation: WinForms did nothing, silently). No build on save: the compilers are external programs in their own console and D8 forbids a save starting them, so the module declares no `gameFlow.build.onSave` and `BuildOnSaveService` finds none. Build: nothing module specific, the Build command runs the builder that the profile names (`gameFlow2`, `gameFlow3`); the version gate (a TR3 engine from product version 2.0.0.0 uses the version 2 compiler, `GameFlowBuilder.UsesVersion2Compiler` and `DecideProductVersion`, tested in the library suite since phase 2) stays in the builder, which reads the executable, so the module and the profile know no version; a missing compiler is a failed build with a problem in the list, never an exception or a dialog (test). Document symbols (the item under TRX module in the plan, done for GameFlow here): `GameFlowDocumentSymbolProvider` lists each block section from its header to its `END:` (a level is a Module named by its text after `LEVEL:`, comments removed; any other block a Section named by its keyword; a block with no `END:` runs to the next block or the end of the text), so the editor pins the header of the block that holds the first visible line, the breadcrumbs name it and the Outline pane lists it; folding and symbols read the same blocks. `StudioHarness.StartAsync` takes the game of the project (`gameVersion`). Tests: `GameFlowModuleTests` (5: TR2 and TR3 open with the GameFlow features, settings and commands and no build on save, the manuals open through the shell or say so, the build of the profile fails without a compiler as a problem), `GameFlowDocumentSymbolProviderTests` (4). Smoke in the real TombIDE (TR3 preset): the script opens with the GameFlow colours and F9 builds without a dialog (PrintWindow) | agent (owner delegated) |
| 2026-11-23 | T17, T26, T33, T41, T47e, 2.2, 2.7, parity 5, phase 6 (TRX module) | TRX module (phase 6 items "TRX module", its two sub-items, and the sub-item "TRX engineVersion"; the TRX engine integration of the profile). Module: `TrxModule` (`Languages/Trx/`) builds `TrxLanguage` (no host, no server), so the `*.json5` files of a TR1X, TR2X or TR3X project open with schema completion, hover, definitions, folding and document symbols (before this a language without a module opened as plain text). Settings: `trx.autoAddCommas` (on by default, as WinForms). AutoAddCommas: `TrxAutoAddCommas` replaces the pairs of the configuration of each TRX view through `ScriptEditingBehaviors.Apply` (`{}` becomes `{},` and `[]` becomes `[],`, the caret stays between the brackets), keeps the configuration the view had to give it back when the setting goes off, and follows the setting live on the open views (test: `{` gives `{},` and `{}` with the setting off, `[` gives `[],` after it is on again). engineVersion: a module can now complete the options of its bindings with what only the project knows (`IStudioLanguageModule.AdjustOptions(binding, workspace)`, a default interface method that returns the options of the profile, called by `LanguageBindingRegistry` before the language parses them); the contract of the host got `IScriptingStudioProjectSource.EngineVersion` (contract table 2.7; the TombIDE adapter reads `IGameProject.GetCurrentEngineVersion()` and answers null for 0.0 or a file that cannot be read) and `ScriptWorkspace.EngineVersion` (a number, never the identity of the engine, so T33 holds), and the TRX module puts it in the options as `engineVersion` unless the profile names one (the profile wins); a project without a known version has no removed-keyword provider, as before (tests: version 4.8 reports a removed keyword through the studio, 4.7 reports none, an unknown version has no provider). Document symbols: `TrxDocumentSymbolProvider` lists the level objects of the `levels` array (name: the `"title"` value, else the `// Level N: Name` comment above, else the file name of the `"path"`, else "Level N"; range from the naming comment, or the brace, to the closing brace; selection range at the naming text, so the pinned header is that line); both providers are tested through the real sticky scroll of the editor host (`ScriptEditorLanguageSymbolTests`: a long TRX file and a long GameFlow script pin their level while the first visible line is inside it). The scanner that finds the array is the tolerant `TrxTokenizer` (comments, single quotes, bare keys, trailing commas) and `TrxLevelsLocator` (one object, the key `levels` once at the top level, an array that closes and holds objects only; else a failure with its reason). Level registration (owner decision of 2026-11-23, T41, row above): `TrxScriptIntegration` (id `trx`, named by the TRX profile, `ScriptIntegrationRegistry.Trx`) and `TrxScriptWriter.RegisterLevelScript` make one `WorkspaceEdit` with a single insert (tests assert one document, one text edit, an empty range, and the length of the result). The new entry is a copy of the last level object of the array, so it has the fields, the order, the spacing and the indentation of the neighbour; the value of `path` becomes the data file name with the extension the neighbour uses, the value of `title` the level name when the object has one, and the comment `// Level N: Name` above the neighbour is repeated with the next number and the name (the form of the TRX template, from which `GetLevelStatusAsync` also finds a level by its comment); the insert goes after the comma of the last object and the rest of its line when it has a comma (the new entry then ends with a comma: the trailing-comma style is kept), or right after the object with the comma that the previous entry needs in the same insert when it has none; the line endings are those of the file, tabs and spaces come with the neighbour, comments inside and after the array stay. An empty array gets the shape of the engine template (`path`, `lara_outfit` as `tr<engine>_classic`, the three-step sequence) from the `engine` number of the file, and a file with neither a neighbour nor an engine number changes nothing. Anything that is not unambiguous (not one object, no `levels` or several, a value that is no array, a level that is not an object, an array or object that does not close, an empty text) changes nothing: the writer says why, the integration logs a warning through the `ILogger` of the studio (NLog) and throws `InvalidOperationException("The level 'X' was not added to the script: <reason>")`, which the edit sink contract already hands to the caller so it can tell the user; nothing is guessed. Rename keeps the title-only edit (a `"title"` property on its own line, as before). Deviation (parity floor, T19): WinForms had no TRX generator and ignored the request; the studio registers the level. Corrected by the phase 6 review (#3): ProjectMaster already calls `IScriptingStudioRequests.RegisterLevelAsync` (`SectionLevelList`), and what kept the request from the integration was the version gate `GameVersionHelper.IsScriptGenerationSupported` (false for TR1X, TR2X and TR3X), which the review fix opened; the title-less template means a renamed TRX level is found by its title only; the schema says a regular level needs `path`, `sequence` and `lara_outfit`, which the template entry has (a copy of the last level, which this row first described, was replaced by the template entry in review #1). Tests: `TrxLevelRegistrationTests` (21: the template, no trailing comma, CRLF and LF, tabs, comments inside and after the array and after the last comma, the array that closes on the line of the comma, a title, an empty array, an empty array without an engine number, eight unambiguity failures, a nested `levels`, escaping, single quotes and bare keys), `TrxDocumentSymbolProviderTests` (7), `ScriptEditorLanguageSymbolTests` (2), `TrxModuleTests` (7: features, engine version in and out, comma closers on and off, registration in the open file as one undo step with every other byte the same, a broken file fails with the reason and the file stays, rename). `ScriptWorkspaceTests.EveryMemberOfTheContract_IsClassified` got the new member | agent (owner delegated) |
| 2026-11-23 | T17, T32, T35, T47c, 2.2, 2.5, phase 6 (Lua module) | Lua module (phase 6 item "Lua module"). `LuaModule` (`Languages/Lua/`) serves every Lua binding of a profile (TEN today, the always-on binding of TRX, and the two bindings of the test profiles); each binding owns one language server provider through its feature set, created by `LuaLanguage` with the library's `LuaServerSetup` (the binding root is the workspace folder, the server path comes from the resource locator, `ReportWorkspaceDiagnostics` is on), and the provider starts the server lazily (T35): creating the feature set, which happens when the first Lua document opens, starts it; nothing before does. A server that is not installed leaves the features unavailable (the library gives the provider no path), which is a state and a problem, never an error. The module calls no engine service and repeats no setting of the server (T32): the server reads the `.luarc.json` of the project, the stub folder of an engine is whatever that file says, and no TEN or TRX constant is in `Languages/Lua`. What the module adds: (1) the settings page `lua.server.enabled` (on by default; off, `StudioLuaLanguage` hands the binding a feature set with no provider, so the files keep grammar, folding and editing behaviours and no server starts; it is read when a feature set is created: the first use and every restart). The page is deliberately small, because the server is configured by the project file; the old global "Enable Lua documents" setting stays unmigrated (T30). (2) The restart command `lua.restartServer` (Options menu, palette; unavailable with the reason while no Lua server runs): `ActiveBinding.RecreateFeaturesAsync` ends the feature set (its provider disposes and stops the process) and creates it again, and `DocumentSession.RebindViews` gives the open Lua files the new providers (the plan said "recreates the feature set for the restart command"; the provider has `RestartServerAsync` too, but that needs the concrete provider type and cannot be tested with a fake, while recreation uses the same lifecycle that disposal and first use already have). The new server reads the `.luarc.json` and the setting again. (3) `LuaServerWatcher` for each binding, a status segment (`lua.server.<binding>`, right zone: "Lua (<folder>): not started, starting..., ready, server failed, server not found, server off", the folder tells two bindings apart) and one problem in the Problems list while the server is missing or failed to start (source "Lua server (<folder>)", with the failure code and reason of `StartupFailure`, and a warning in the NLog file), cleared when the server is ready or the features are disposed; the events of a provider come from its own threads and are posted to `IUiDispatcher`. (4) `LuaLibraryFiles`: a file under a folder of `workspace.library` of the `.luarc.json` of the binding opens read-only (`LuaProjectConfiguration` in the library reads the flat and the nested form of the key, with comments and trailing commas; a missing or unreadable file means no library, and the server reports its own problem). (5) Workspace diagnostics of files that are not open need no module code: the provider is the workspace diagnostics source of the feature set, so `ProblemsService` lists them (T47c, test with the fake provider). Not done here, and why: the `DocumentSynchronizer` of CodeKit is not wired, because the studio store holds no document that no tab shows (a document that loses its last tab is released) and the editor view already reports the open documents to the provider, while the server watches the files of its workspace itself; the Help item "Lua Basics..." of WinForms opens a TEN wiki page, which a module without an engine cannot own, so it waits for the profile docs links of phase 8 (Deviation: not listed meanwhile); a server that never answers is not timed out by the module (the provider owns restarts and limits). The test seam is `LuaServerOverride` (internal, registered by a test), and `LuaLanguage` has a public constructor over a provider factory now. Tests: `LuaModuleTests` (7, with the fake provider of the Lua library tests, linked into the studio test project, whose startup-failed and capabilities events are real events now: lazy start on the first Lua document and one server for two files of a binding with the binding root as workspace folder, the status text from starting to ready, a failed start is one problem with the reason and goes when the server is ready, restart recreates the feature set and rebinds the open file and disposes the old provider, the setting turns the server off, library files are read-only, the workspace diagnostics of a closed file reach the Problems list), `LuaProjectConfigurationTests` (9) | agent (owner delegated) |
| 2026-11-23 | T33, T34, T41, 2.2, 2.7, parity 10, phase 6 (engine script integrations, completed) | Engine script integrations for GameFlow (TR2, TR3), Tomb Engine and the test-only ClassicScript + Lua stand-in; with TR4, TRNG and TRX of the earlier rows every engine of the profile files has its integration (ids `tr2`, `tr3`, `ten` in `ScriptIntegrationRegistry`; the profile files name them; the studio registers one factory per built-in id). GameFlow (`GameFlowScriptIntegration`, one class for both engines, the picture is the only difference: TR2 `pix\mansion.pcx`, TR3 `pix\house.bmp`): register appends the `LEVEL:` block of the old generator to `Script.txt` and does not touch the language file, as WinForms did; rename changes the `LEVEL:` line only; the status follows the script entry for both flags (ProjectMaster reads the script flag only for these games). Tomb Engine (`TenScriptIntegration`): register is one `WorkspaceEdit` of the three things the old generator produced: the level definition appended to `Gameflow.lua`, the entry inserted into the strings table of `Strings.lua` (the table `TEN.Flow.SetStrings` names, through the Lua library's `TombEngineLanguageScriptService`; a file without such a table gets a logged warning and no entry, as before), and `Levels\<name>.lua` with the level function stubs as `CreateFile` plus a text edit, only when the file does not exist and the data file name is a plain file name (a name with a path creates no file: WinForms restricted generated files to the script root; both cases log a warning); rename replaces the quoted old name in `Strings.lua` only, status asks the Lua library for the language entry plus the `TEN.Flow.AddLevel` registration and checks the quoted name in the strings file (what ProjectMaster reads for this game). Choices that differ from the old generator, all deliberate: the wrapper line breaks around an appended block are `Environment.NewLine` (the convention of the ClassicScript integration; the old text wrapped CRLF blocks in a bare LF), and a level name with a quote or a backslash is escaped in the Lua string (the old text broke the table). Golden files (`Tests/TombLib.Scripting.Tests/Engines/Golden`): the blocks and files that the generator of the develop branch produces for `("My Level", "MyLevel", 5, horizon)`, compared byte for byte (TR2 and TR3 block, TEN flow block, language entry, level file with its one final line break); TR4 and TRNG have theirs since the first step, and TRX has none because the old generator never had output for it (its text is the copy of the neighbour, row above). Fixed on the way: `DocumentAccess.GetSnapshotAsync` is callable from any thread now (it reads the editors through `IUiDispatcher`), because an integration awaits with `ConfigureAwait(false)` and the third snapshot read of the Tomb Engine request ran on a pool thread and met the editor (the contract says the source reads open text first; the first two reads of the other integrations finish synchronously, which hid it). Test-only integration (`Tests/.../Infrastructure/ClassicScriptLuaIntegration`, id `testClassicScriptLua`, named by the stand-in profile, known only to the reader of the test profiles, never shipped): one request writes the level block into `Script.txt` and a `Levels[...]` line into `Levels.lua`, to show one request over two languages. Tests: `GameFlowAndTenIntegrationTests` (8, library), `EngineRequestTests` (3, through the router and the real documents: Tomb Engine register with the open script edited and one undo step, the closed strings file written and the level file created, rename, TR3 register with undo) | agent (owner delegated) |
| 2026-11-23 | T17, T26, T33, T35, T47c, 2.2, phase 6 (mixed-workspace suites, per-module tests) | Mixed-workspace suites. On the ClassicScript + Lua stand-in profile (`MixedWorkspaceTests`, 6): both kinds of file open with their own features (a Lua file is served by the Lua provider and a ClassicScript file by its own providers, the TRNG dialect keeps its project analysis), the Lua server starts with the first Lua document and not with the `.txt` files, the Build command runs the builders of the profile in order and a save runs only those whose triggers match and that can build on save (the second test profile `TestProfiles.TwoBuilders` has the ClassicScript builder for `.txt` and the GameFlow compiler for `.lua`: the first writes `Script.dat` and the GameFlow compiler, which a test project lacks, fails after it as the problem of the build, which shows the order; a save of a `.lua` file builds nothing, because the compiler of those files is an external program), one level request edits both languages and one undo of either document brings both back, both settings pages are described by the module registry, and the catalogs of the profile (the ten categories of the NG reference source) are all in the Script Catalog. On the TRX + Lua profile and on the test profile with two Lua bindings (`TrxAndLuaWorkspaceTests`, 4): a TRX project opens its `.json5` with the TRX features and its `.lua` files with the Lua provider, the server starts without a `.luarc.json` (no test assumes the stub layout of Tomb Engine for TRX), both settings pages exist and no ClassicScript page does, and two Lua bindings with different roots each get their own provider (whose workspace folder is the binding root), their own status segment and their own files (the registry resolves each file to its binding). Architecture rule (`ArchitectureSource`): no source of `Languages/Lua` names an engine or one of its constants (`TombEngine`, `TEN.`, `.API`, `Gameflow.lua`, `Strings.lua`, `gameflow.json5`, `TRX`, `TRVersion`, `GameVersion`, `Tomb1Main`), and no source of `Languages` reads a game version (T33). Per-module tests (the item "Tests per module"): registration (every module test class: settings, commands, editors, menus), build result mapping (`BuildTests`, `GameFlowModuleTests`, `MixedWorkspaceTests`), Lua start, stop and restart with the fake provider (`LuaModuleTests`), workspace diagnostics for an unopened file (`LuaModuleTests` with the fake provider; the TRNG temp project of T47c is `ProblemsAndOutputTests` since phase 6 step 1). Not covered, and why the item stays unticked: required-file confirmation, because the confirmation is part of the rename and delete of the Explorer (phase 7), which does not exist yet | agent (owner delegated) |
| 2026-11-23 | T23, T40, T47c, 2.5, phase 6 exit | Phase 6 exit, verified in the real TombIDE (Debug x64 build of this commit, PrintWindow screenshots, Configs restored, `smoke-modules.ps1` in `../tomb-gate4-work/scripts`, one project of each shape from the presets). TRNG: `English.txt` opens in the string table and `Script.txt` in the text editor (tabs.json restores both with their editor ids), the ClassicScript colours and the section separators show, the Problems list holds the project analysis (0 errors, 8 warnings, 1 message), and Build > Build Script writes `Script.dat` and `ENGLISH.dat` into the engine folder with no dialog (a first run sent F9 with `SendKeys` and built nothing: the keystroke did not reach the window, as the parallel fixer's input warning says; the menu item was driven through UI Automation instead, which is the reliable way). TR3 (GameFlow): the script opens with the GameFlow colours and the Build command runs the builder of the profile without a dialog. TEN: `Gameflow.lua` opens, the Lua server starts lazily and the status bar segment reads "Lua (Scripts): ready", the editor shows the semantic colours and a squiggle from the server, a `.luarc.json` with `workspace.library` opens the stub file read-only (unit test; the screenshot cannot show it), and the Problems list holds the workspace diagnostics of the whole script folder (0 errors, 3312 warnings in the preset, whose stubs the smoke project does not have: an undefined-global warning per use). TR2X (TRX): `gameflow.json5` opens with the JSON5 colours, the Lua segment reads "not started" until a Lua file opens. Bug found by this run and fixed before the exit: the language server reports its workspace diagnostics from a thread of its own, and `ProblemsService` read the open text and set the status counts there (52 `Workspace-diagnostics subscriber threw` warnings in the log, so the problems of closed Lua files never arrived: the module test had raised the event on the UI thread). `ProblemsService` posts the work of a diagnostics feed to `IUiDispatcher`, `DocumentAccess.TryGetOpenText` reads on the UI thread whichever thread asks, and the module test raises the event from a pool thread; the log has no such warning afterwards. Counts after the step (Debug x64, no run aborted): `TombLib.Tests` 225, `TombLib.Scripting.Tests` 1347 (+1 skipped), `TombEditor.Tests` 103, `TombLib.Scripting.Wpf.Tests` 348 (+2 skipped), `TombLib.Workbench.Tests` 208 (+1 skipped), `TombIDE.ScriptingStudio.Tests` 374 (+1 skipped), `WadTool.Tests` 7, `SoundTool.Tests` 13. Not ticked and why: the TRNG usable milestone item (owner acceptance of the synthetic corpus is pending, as the row above says) and the item "Tests per module" (the required-file confirmation belongs to the Explorer rename and delete of phase 7); the DPI checklist of phase 5 stays the owner's | agent (owner delegated) |
| 2026-11-23 | T29, T33, T46, D4, T3, phase 7 (Explorer) | Explorer toolbar, file operations, drag and drop, clipboard, extras; the "Tests per module" confirmation. Files in `Features/Explorer`. File operations: `ExplorerFileOperations` (scoped) builds one `FileOperationService` over a `DocumentWritableFileTreeFileSystem` (the document session as coordinator, so a renamed file keeps its tab and its history places, a delete closes tabs, a document with unsaved text refuses the delete: the library participant) whose `inner` is `RecycleBinFileTreeFileSystem` (the local disk with a delete that goes to `IRecycleBin`; the undo of a creation deletes the empty item for good). Messages: new `ControlStrings` (Localization/, the adapter of T3) fills a library record from `~TombIDE.Controls.<Record>.<Property>` by reflection over the `init` texts (a text the table lacks, or that the library refuses, keeps the English default; a test lists every text of `FileOperationMessages`, `DocumentFileOperationMessages` and `TreeListControllerOptions` against the table, 77+ keys generated from the library defaults). Delete: always asks (WinForms asked too; VS Code does); recycle-bin wording by default, and on a volume without a bin (`IRecycleBin.CanRecycle`, the phase 5 review #4 rule) the question says "permanently", defaults to No, and No leaves the files; a file the engine needs (`RequiredFiles` of the profile, also inside a deleted folder) is named in the question and defaults to No. Rename of a required file asks after the name was typed (`ExplorerEditPolicy`, a decorator over `FileTreePolicy`; a refusal keeps the edit box open), a drag that moves one asks (`FileTreePolicy.ConfirmMove`). Deviation: WinForms silently refused to rename or delete `script.txt` and `english.txt`; we ask and the user may go on (T33). Deviation: a plain move by drag and drop does not ask (the library sample asks, VS Code asks by default) because the explorer undoes it (Ctrl+Z in the tree, "Undo File Operation" in the menu); the question would be friction for an undoable action. A delete cannot be undone from the studio: the Windows recycle bin has no restore API for us (`IFileTrash` needs native code), so a delete is a barrier in the history and the recovery is the bin of Windows. Name conflicts of a move or copy ask once for all items (Keep both, Replace, Cancel). The hooks of the participant: a new file opens in a tab (a new folder does not), the bookmarks follow a rename or move (`IBookmarkStore.TryRename`, a folder carries the bookmarks of its files), the bookmarks of a deleted file or of every file of a deleted folder are cleared (listed before the delete moves them), and tabs of a deleted path close. The bookmarks were not persisted at all before (no `BookmarkStore` in the editor services): `IBookmarkStore` is now a `BookmarkWorkspaceStore` over the state store of `ProjectStateService` (`Store` is exposed), registered in the documents slice and given to the editors, so bookmarks persist per project in `.tide\state\bookmarks.json`. Toolbar (T29): the seven catalog commands (`explorer.newFile`, `newFolder`, `refresh`, `collapseAll`, `revealActiveFile`, `showAllFiles` as a toggle, `openContainingFolder`) placed in a toolbar named `Explorer` of the command surface plus rename, delete, cut, copy, paste, undo and redo for the context menu, all with titles and categories in the string table and in the palette; `StudioSurfaceHost` (scoped, filled by `WorkbenchFactory`) gives a pane the emitter, so the pane makes its toolbar and its context menu from the catalog (the buttons use `TombLib.Icons`). Reveal Active File turns Show All Files on when the current mode hides the file (VS Code clears its filter the same way); `.tide` is never revealed. Show All Files calls `FileTreeEntryFilter.Invalidate` (the library reloads every listed folder; `Source.Refresh()` read only the root, so open folders kept their old rows: a bug the first test found). Persistence: `explorer.json` (Show All Files and the open folders as workspace keys, restored shallow-first after the tree is read, written 400 ms after a change and by a stop step). Problem badges: `ExplorerProblemBadges` is the `ITreeListDecorationSource` over the tracker (errors, else warnings, propagating to the folders above, a tooltip with both counts). Gaps for upstream: `TreeListView` has `IconGlyphs` only, so D4 (real file icons) is a glyph for now; a `Func<string, object>` icon hook would let TombIDE use `TombLib.Icons` or shell icons (type `TreeListView`, member an icon factory, local workaround the folder and file glyphs). Tests (`ExplorerOperationsTests`, 17; `ControlStringsTests`, 3; the step-order tests list the new steps): delete to the bin and the tab closing, no-bin question (No leaves the files, default button), required-file question on delete and rename, required files below a folder, bookmarks follow a rename and are cleared on delete, undo and redo of create and rename, a created file opens, conflicts (one question, Keep both, Cancel), Show All Files keeps expansion and selection, persistence across a reopen, badges, the toolbar and the catalog, the tooltip of a required file. This closes the required-file confirmation that "Tests per module" waited for (item ticked in the phase 6 list). Studio tests 392 (+1 skipped) | agent (owner delegated) |
| 2026-11-23 | T33, T41, T47e, T20, 2.5, phase 6 review | Phase 6 review (`32c4cf9e3..b1d15468e`, an Opus review of the language modules; 28 findings: 1 blocker, 8 important, 19 nits, 4 of them in LanguageServer). Fixed in separate commits. #1 and #2 (`TrxScriptWriter`): the new level is the entry of the engine template for a regular level (`path` with the extension of the engine, `music_track` from the ambient sound id of the user, `lara_outfit`, the three-step `sequence`, empty `injections`), and the last level only teaches the form (indentation and line endings, the `path` or old `file` key, the folder and extension of its path, its outfit): its music, injections, ending, `type`, drops and comments never reach the new level (a test with a final level that has FMV, `total_stats` and injections); an empty array gets a path with an extension (`.phd` for engine 1, `.tr2` for 2 and 3), the bracket of a one-line array lands on its own line (still one insert), and a last level with no path key fails with a reason. Not done from the coordinator list: `title` and `type` are not emitted (the schema of a regular level has neither: a `title` would be invalid and a regular level has no `type`), so the rename keeps finding levels by an existing title only. #3: `IsScriptGenerationSupported` is true for every game but TR1 (TR1X, TR2X and TR3X; the three TRX presets all have the template entry, engine 1 with `.phd`), the level forms offer "Add level to gameflow.json5", the ambient sound defaults to the first music track of each template (57, 29, 34), and a missing `gameflow.json5` throws the same "was not added" reason as an ambiguous file (TRX only: TEN and GameFlow keep the empty edit, because a project may legitimately start without those files); the decision row of the TRX module is corrected. #4 and #5: `ProblemsService` keeps one feed per binding, disposes and removes it when the feature set is disposed (a restart), and names the source per binding (the language name, with the binding key when a language has more than one binding); entries of a feed carry their source; two tests fail on the old code. #6: `.gitattributes` marks the golden files `text eol=crlf` (index LF). #7: a string-table value that starts with white space and a bracket is stored as the null value. #8: plan text corrected (TRX item, Lua item, the TRX row, the resume point). #9 and #13: one path is looked up directly in `DocumentAccess` and the snapshot awaits the dispatcher. Nits fixed: #10 (the Lua watcher drops a callback of a provider that is not its own), #12 (build on save builds the union of the builders of every saved path of a burst), #17 (static callbacks, the TR4 integration takes the TR4 dialect), #20 (the null-forgiving operators of `StudioPaneHost` and the include completion, two braces, the indentation, using order, qualified types), #14 (a module that fails to activate takes what it registered with it, and a registration that fails to dispose no longer keeps the others registered; two tests), #26 (a direct command on a read-only table does nothing), #27 (spacing sentence in the XML docs). Not fixed, and why: #11 (the unguarded window of `RecreateFeaturesAsync`: low probability, needs a design of its own), #15 (library files guard in `ApplyEditAsync`: no path edits them today), #16 (cache of the string-table availability: not measured), #18 and #19 (test gaps: the build-on-save sleep, code-view-first and two-table undo cases, left for the phase 7 test pass), the localization part of #20 (hard-coded English in `BuildService` and the Problems source names, and the settings page keys missing from `TombIDE.json`: phase 8 owns the settings texts and the output texts move with the Output item), the parameter order of `DocumentSession.Edits` (#20), #21 (the relaunch arguments and the process-id reuse: harmless today), and the four LanguageServer findings #22 to #25 (not ours to edit; listed in the report). Counts after the fixes: `TombLib.Scripting.Tests` 1356 (+1 skipped) | agent (owner delegated) |
| 2026-11-23 | T21, T47g, T47f, phase 7 (Outline) | Outline. `Features/Results` is the shared results tree of T47g: `ResultNode` (key, label, children, tooltip, icon, badge, payload), `ResultTreeModel` (a `TreeListController` over a `DelegateTreeListSource`; `SetRoots` raises a reset and the controller keeps the expansion, selection and scroll by key; expand roots, expand all, collapse all, `Activated` for Enter and a double-click) and `ResultTreeView` (toolbar slot, filter box, the tree list; a click activates a row only when the pane asks for it, which is the one piece of interaction code). Find in Files, References and the grouping of Problems build on it. `OutlineViewModel` reads the symbols of the active editor through the `IDocumentSymbolProvider` of its language features, refreshes 400 ms after typing (a `LatestRequestGate` drops a stale answer), and keys a row by its place in the tree (kind, name, number among equal siblings), never by its offsets, which change with every typed character (T21 says identity by symbol range for the caret lookup, which uses the ranges; the expansion needed a key that survives typing). A language with a grouping (`IOutlineGrouper`; ClassicScript: Sections, Levels, Includes, Defines through the existing `ClassicScriptOutlineGroups`, empty groups hidden, a count badge on each group) shows its groups, opened when a document is shown the first time and left as the user set them after a refresh; the other languages show the tree the provider gives (GameFlow blocks, TRX level objects, Lua through the server). A click or Enter goes to the symbol through the navigation service (so the history records it); an arrow key only selects; the selection follows the caret (150 ms after it rests, the innermost symbol that holds it, without navigating). Commands `outline.expandAll` and `outline.collapseAll` are in the catalog with a toolbar named `Outline`. Empty state: a text over the tree while the active document has no symbol. Tests (`OutlineTests`, 8): the groups and the left-out empty ones, a selection that never navigates and an activation that does, the caret that is followed without moving it, the expansion and selection after a refresh that moved every offset, the filter that keeps the groups above a match, the empty state, the two commands, and the pane with its toolbar and filter | agent (owner delegated) |
| 2026-11-23 | T3, T4, T47f, phase 7 (Search, in-file) | In-file search. The `FindBar` was already in `ScriptEditorView` (phase 3) with Ctrl+F and Ctrl+H as catalog commands (phase 5); this item gives it the studio's texts and keys. `DocumentSession` fills `view.FindBar.Labels` from `ControlStrings` (the `FindBarLabels` record, 40 keys under `~TombIDE.Controls.FindBarLabels.*`, generated from the library defaults and checked by the same table test as the file-operation texts) and sets `HandlesEditorKeys` to false, so Ctrl+F, Ctrl+H, F3 and Shift+F3 are commands of the catalog (`edit.find`, `edit.replace`, `edit.findNext`, `edit.findPrevious`) that the user can rebind and the palette lists. F3 with the bar closed opens it (there is nothing to repeat yet), else it selects the next match; Shift+F3 the previous one. The two new commands are in the Edit menu after Replace (WinForms had no Find Next entry; VS Code, Visual Studio and every editor do: a deviation that adds, never takes away). Tests (`FindTests`, 3, and the menu and table tests): a text of the table reaches the bar and the bar leaves its keys to the catalog, the four keys in the key catalog, and F3 opening the bar and stepping through the matches both ways | agent (owner delegated) |
| 2026-11-23 | T46, T47g, T3, phase 7 (Search, find in files; replace in files) | Find in Files and Replace in Files. `FindInFilesViewModel` (scoped, `Features/FindInFiles`) searches the script folder with `FileSearchOperations.StartSearch` (a pool thread; the results are read on the UI thread, shown every 25 files and at the end, a newer search cancels the one that runs) over the options of the find bar (match case, whole word, regex), include globs (empty: all) and exclude globs that start as `.tide, .API` (T46: the state folder and the Lua stubs; `.git` and the git-ignored files stay out through the library default); the text of an open document with unsaved changes is searched as the editor holds it (`DocumentAccess.GetOpenBuffers`, copied on the UI thread before the pool thread starts). Results are `ResultNode`s of the shared tree: a file row with the number of its matches as a badge and a row for each match ("12: the line"); Enter or a double-click goes to the match through the navigation service. The text of a bad pattern or an empty search says why and clears the list (a list of an earlier search would no longer answer the boxes). Replace All (Ctrl+Shift+H opens the pane with the replace row, Ctrl+Shift+F without; the keys of Visual Studio Code, both commands in the Edit menu and the palette) searches again, refuses a search that stopped at its limit (the files it did not reach would keep their text), asks with the counts and the two texts (default button No) and applies one workspace edit over every file through `DocumentSession.ApplyEditAsync`, so it is one undo step across the documents (a test: one undo restores the open and the written file); the files no tab shows are written, the open ones stay unsaved for the user to look at (VS Code does the same, and a replacement the user did not read should not reach the disk through an open tab). No preview in release 1 (T47g). The default exclude text is the one place the `.tide` and `.API` names appear in the pane; the box is editable, so a user can search them on purpose. Gap for upstream: a result row cannot draw the match in bold or colour (`TreeListRow.MatchRanges` is only the filter's); local workaround: the preview text of the row without the highlight, and the editor selects the match when a row is opened. Tests (`FindInFilesTests`, 7): the grouping, counts and default excludes, the options and include globs and a broken pattern, the unsaved text of an open document, navigation to a match, the confirmation (No leaves every file, Yes writes the closed one, leaves the open one unsaved, one undo restores both), the two commands seeding the box from the selection and asking for the focus, and the empty search | agent (owner delegated) |
| 2026-11-23 | T20, T46, T10, phase 7 (Problems filters; Problems persistence and status bar link) | Problems filters, persistence and the status bar link. `ProblemsViewModel` filters like the Error List of Visual Studio: a scope (Current document, Open documents, Entire project; the default is the whole project, so the list shows every problem until the user narrows it), toggles for Errors, Warnings and Messages (information and hints) that carry the number of problems of their kind, a source selector (the sources the tracker holds, the language or the build) and a text search over the description, the source and the file. The counts follow the scope and ignore the toggles (a switched-off kind still says how many it holds); the rows are the scope under the toggles, the source and the text. A change of the tracker refreshes once for a burst; a change of the tabs or the active document only runs the filter again (not the read of the tracker), and only for the two scopes that follow them. `Rows` is replaced as one list for each refresh (a 10k-row list costs one binding reset, not 10k collection events). Group by file is a toggle whose grouping is the collection view of the grid (`VirtualizingPanel.IsVirtualizingWhenGrouping`, a header with the file and its count; the one piece of code behind that follows the model). The choices (scope, the three toggles, source, text, grouping) are kept per project in `.tide\state\problems.json` (written 400 ms after a change and by a stop step, restored when the model is created; a file of another version or an unknown scope is ignored). The Summary text is gone (the toggles carry the counts); the status bar keeps its two counts as one text of two links (`Run` elements with the hand cursor): a click on the errors or the warnings runs `ProblemsViewModel.ShowOnly`, which sets the scope to the whole project (the count is of the project), turns the other kinds off and shows the pane; the commands `problems.showErrors` and `problems.showWarnings` do the same from the palette and can take keys. Known limit: the Entire project scope lists what the feeds report (the Lua workspace diagnostics of every file, the TRNG project analysis and the build); a language with no project-wide analysis (TR4 regex diagnostics, GameFlow) reports only the files that are open, as before. Tests (`ProblemsFilterTests`, 7): all eight toggle combinations, the counts under the scope and under the toggles, the scope that follows the active document and the open tabs with an error in an unopened include (in the project, not in the open documents), the source and the text, persistence across a reopen, the two counts of the status bar and the commands, and the grouping by file | agent (owner delegated) |
| 2026-11-23 | T20, T3, phase 7 (Output) | Output: the item is closed. The pulled-forward core (virtualized list, `OutputLinkScanner` links, copy, clear, word wrap, auto-scroll lock) was already in; what the item still named was the severity colours from theme resources. The error and warning lines now take `EditorResourceKeys.DiagnosticsRendererErrorBrush` and `DiagnosticsRendererWarningBrush` (the squiggle colours of the editor theme) as dynamic resources, so a theme that sets them recolours the pane and a change of theme repaints the lines without rebuilding them; `NickelonyThemeBridge.xaml` carries a default for each key (the two colours the pane used before) for a theme that sets none, and the theme applier writes at the application level and wins. Tests (`OutputViewTests`): the colours of an error and a warning line are the application brushes, a plain line keeps the text colour, and a changed brush is followed | agent (owner delegated) |
| 2026-11-23 | T47g, T47b, phase 7 (References) | References: Find All References and Rename Symbol. `ReferencesViewModel` (scoped, `Features/References`) asks the language features of the active editor (`ScriptEditorView.FindReferencesAsync`, the `IReferenceProvider`; Lua through its server) and fills the shared results tree: a row for each file with the number of its references and a row for each place with the text of its line (read from the open text or the file, once for each file); Enter or a double-click goes there through the navigation service, and the pane shows a status line ("3 references to 'name' in 2 files") and an empty state. Rename (F2) asks the provider whether the name can be renamed (a language that cannot says so in a box, not in silence), asks for the new name with a prompt that starts with the name the language gave and refuses an empty name and the same name, gets the edits and applies them as one workspace edit (one undo step across the files: a test). The plan wanted a confirmation with the file and edit counts for every rename; deviation: the confirmation (place and file counts, default Yes) is asked only when the edit reaches a file other than the active document, because an edit that stays in the document is one Undo from gone and a second box after the name prompt for every local rename is friction without protection (VS Code applies a rename at once). No preview in release 1 (T47g). Keys: Shift+F12 and F2 in the editor scope, as in Visual Studio Code (F2 in the Explorer tree stays the tree's own rename); both commands are in the Edit menu and the palette, and are unavailable, with the reason, while the active document has no language that offers them (a plain text file). Gap: only Lua has a reference and rename provider today; ClassicScript, GameFlow and TRX answer none, so the commands are unavailable there rather than guessing from text. Tests (`ReferencesTests`, 4, on a fake language server): the grouped list with the line of each place and the jump, a name with no reference and the availability of the commands in a plain text file, a rename across two files (the two prompts, the validation, the result in both documents, one undo), and a rename inside the active document (one prompt, a cancelled prompt changes nothing) | agent (owner delegated) |
| 2026-11-23 | T18, phase 7 (Column priority hiding) | Column priority hiding is a generic DarkUI.WPF behaviour, so Tomb Editor can use it. `DataGridColumnPriority` (attached: `IsEnabled` on the `DataGrid`, `Priority` and `PreferredWidth` on a column, read-only `HiddenColumns`) measures the shown columns against the grid width when the grid is resized or its columns change, through `ColumnPriorityFitter.Fit`, a pure function over the priorities and the widths: the columns are kept in the order of their priority number (a tie by position), the columns with priority 0 are never hidden whatever the width, and a column that was hidden comes back only when it fits with a margin of 24 DIP to spare, so a grid near a threshold does not flicker while it is resized (a column goes at once, comes back with the margin). The grid gets a row details template when it has none, shown for the selected row only while a column is hidden (`VisibleWhenSelected`; `Collapsed` when nothing is hidden, so a wide pane has no details), listing the hidden columns as "header: value" lines; the value is read through the column's own clipboard content, so it is the text of the cell; `HiddenColumnValue` carries the hidden column so a view can make a details value the current column (the Script Catalog does, for Ctrl+C). Deviation from the plan text: a details value is a wrapping text line, not a `DataGridCell`, because a details row is not part of the cell grid; the current-cell model is the view's (see the Script Catalog view row). Tests: the fitter (order, the identity at any width, the margin with a sequence around the threshold) and a grid at 300 and at 700 DIP (hidden columns, details values, no details when wide) | agent (owner delegated) |
| 2026-11-23 | T18, T22, T47d, T10, phase 7 (Script Catalog view; Copy; Open as table; Reference descriptions; the prototype item) | The Script Catalog view and its copy, table and description features. (1) The prototype item is superseded and closed: the data core (T45) had already loaded all ten categories on the real reference, and the pane was built on it directly instead of as a throwaway; the traps that a prototype was meant to surface were found while building, and the design absorbed them: long texts never go in a cell (the grid has no long-text column; they are read in the reference split, which lists them first as "Header: value" lines before the prose); star-sized wrapping columns instead of fixed widths, so no value is clipped at any width; the identity is not always the first column of a catalog (the mnemonic catalog lists the decimal value first), so the identity is found by its kind, never by its position; a number column holds negative values and hexadecimal text (`$0001`, `0x1F`), so the sort key of a number cell folds the sign into an unsigned 20-digit text (a plain `D20` of a negative number sorted wrongly, found by a test). (2) View: the category `ComboBox` with counts, the search box with a label that names the category, the Description toggle and "Open as table" buttons (Segoe MDL2 glyphs), one virtualized read-only grid, a footer with the count on the left and the hint on the right. The search is split on spaces and underscores and every part must be found in any column (the long fields too); an empty result says so and lists the other categories that have matches as buttons, and the category never switches by itself; Up and Down in the box move the selection, Esc clears, Enter opens the description. Sorting is by header click through a `SortKeys[i]` path (numbers as numbers, text lower case). (3) Current column and copy: `SelectionUnit` stays `FullRow` (the row is the unit that opens a description) and the view reads `CurrentCell.Column` to know the column, which is also set by a click on a hidden-column value in the row details; this is the "current cell" of the plan without a cell selection, and a deviation from `SelectionUnit="Cell"`, because a cell selection makes a row selection, the keyboard and the double-click awkward on a grid whose rows are the unit of everything else. Ctrl+C copies the raw value of the current column (it starts as the catalog's copy column; the footer names it), Ctrl+Shift+C the row tab separated, the row menu has one "Copy header" item per column including the long fields, "Copy row" and "Open description"; a macro is displayed with a zero-width space after each underscore, and every copy uses the raw value. The grid does not copy with its own command (`ClipboardCopyMode="None"`). The clipboard is `ITextClipboard` (the tests do not touch the clipboard of the user). (4) Open as table: `CatalogTableView` is a read-only, sortable grid of the whole category, long texts included, with the same copy keys and menu, in the reference split as `reference:<catalog>/table`; a second request shows the same tab. (5) Descriptions: `ReferenceDescriptionService` shows a row in the reference split (the preview tab is reused) through `IReferenceDescriptionRenderer`; the plain-text renderer is the read-only studio editor control (wrapped, selectable, with the find bar), so the text has the font and the colours of the code. The Description toggle opens the split and follows the selection while it is on; Enter, a double-click on a row and "Open description" always open it. A row with no description shows "No description found for the X flag." inline in the tab (never a message box, never an empty tab); a lookup of a hexadecimal or decimal value that the language cannot place shows the WinForms texts. F12 in the editor (`edit.lookUpInCatalog`, available where the language has a hover provider) asks the hover provider of the language: a value that the language placed in a flag opens the flag (the first line of the hover is the flag), a command, a constant or an OCB opens its own entry, a header has none; the place of the caret joins the navigation history. F12 was bound to Go to Implementation by the phase 5 key table, which used the primary modifier (Ctrl+F12, as in VS Code), so no key moved: Go to Implementation stays Ctrl+F12 and the lookup takes plain F12. Not done yet: the "Open in Script Catalog" link of the hover card. The hover renders Markdown with openable hyperlink schemes (the related places of a diagnostic already use one), so the link needs a hook in `ScriptEditorServices` (TombLib.Scripting.Wpf) that the studio fills with the lookup; it is left as an open item of this slice, and the hover text still says "Press F12". Tests: the copies (every column, the raw macro, the row, nothing without a selection), the row menu, the grid key bindings, the toggle following the selection, the description in the split with the long fields first and the reused tab, the inline missing text, the table tab and its copy, the numeric sort, the split search and the empty result links, Up and Down, the narrow and the wide pane, the keyword of a hover, F12 on a command and a second lookup reusing the tab, and the command and its key | agent (owner delegated) |
| 2026-11-23 | T47d, T7, phase 7 (Palette modes) | Palette modes. `StudioPaletteModes` (scoped startup step in the commands stage) offers the modes that depend on the project through `PaletteHost.AddMode` and takes them away with the studio (the host is a process singleton, the studio is per project, so the handles are disposed with the scope; the files provider walks and watches the script folder, so `LazyFileQuickPickProvider` makes it on the first use of the mode, not when the studio starts, and disposes it with the studio). Files (`Ctrl+P`): the library `FileQuickPickProvider` over the script folder with the entry filter of the Explorer (`ExplorerViewModel.EntryFilter`), so the state folder `.tide` and the files that no language owns are not offered, and a file typed with `:line:column` (counted from one) opens there through the navigation service; the open tabs and the recent files group come from the library. `@` and `@:`: `DocumentSymbolQuickPickProvider` over the document symbols of the active editor (two providers, because a provider serves one row). `:`: `GoToLineQuickPickProvider` over the active editor. `edt `: `OpenEditorsQuickPickProvider` over the open editor tabs (reference tabs are not files and are not listed), activating through the navigation service. `#`: `WorkspaceSymbolQuickPickProvider` over the workspace symbol provider of every binding: Lua answers by its server; a language with document symbols and no server (ClassicScript, GameFlow, TRX) gets `OutlineWorkspaceSymbolProvider`, which reads the files the binding owns (the text of an open editor, else the disk, cached by text and time stamp) through the outline of the language, flattens the symbols with their container names and converts the offsets to line and column. `%`: `ScriptCatalogQuickPickProvider`, every row of every category listed by identity with the category as the description and the copy column as the trailing text, loading the catalogs on first use; picking a row shows its description in the reference split. The `?` list of modes stays the library's. Texts: the files placeholder and empty text, the unsaved marker and the Script Catalog mode's name, placeholder and empty text are studio strings (`~TombIDE.Palette.*`); the other library providers keep the English defaults of the library for their names, placeholders and empty texts (not localized yet: a T3 gap, listed in the report). The studio project takes the package `Nickelony.Toolkit.QuickPick.Files`. Tests: every row of the table is available and its command is not dimmed, the prefix of each library provider equals the table (the drift guard of the phase 4 row, now for the CodeKit providers too), the files mode lists the script files and never the state folder or a hidden file, a file with a line and a column opens there, the open editors list, the outline workspace symbols with positions and an unsaved edit winning over the disk, the Script Catalog mode lists every row with its own key and picking one opens the description, and the palette opens in every mode | agent (owner delegated) |
| 2026-11-23 | T10, T20, phase 7 (Status bar segments) | Status bar segments: the item is closed. Every slice and module registers its segments through `IStatusBarContributor` or `StatusBarService.Register` (phase 5); nothing in the bar is a placeholder any more. What each registers: the editor slice the position, the selection, the problem counts (two links that limit the Problems list, from the Problems item) and the argument hint, and the zoom; the documents slice the encoding with its menu; the builders the build state (collapsed before the first build); the Lua module one server state item for each Lua binding (`lua.server.<binding>`, which follows starting, ready, failed, missing and off) and removes it with the binding. New in this item: `LanguageStatusContributor` shows the language of the active editor (`IScriptLanguage.DisplayName`: ClassicScript, Lua, GameFlow, TRX or Plain Text), in the right zone before the encoding, and collapses when no editor is active, so a reference tab or an empty window shows none. Decision: no other per-language item is added (no dialect item for ClassicScript, no engine item): the engine is the project's, shown by the window title and the Project settings, and a second language name next to the first would only repeat it. Tests: the zones and their order, and the language item follows the active document (the script, a plain text file, no editor) | agent (owner delegated) |
| 2026-11-23 | T10, T47e, phase 7 (Argument hint box) | Argument hint box: the item is closed. The box (phase 5: fed by the active editor's signature help, Consolas bold, left-aligned, no wrap, the argument of the caret underlined, nothing underlined outside an argument, sliding so that the current and the next argument stay in view) was already in; what this item adds and decides. (1) Colours: the box takes `EditorSurfaceBackground` and `EditorSurfaceForeground` of the editor theme as dynamic resources, so the hint reads like the code and follows a change of the theme (the theme applier writes these keys at the application level; before a theme is applied the bar's own colours show). (2) Measurement: `ArgumentHintBox.ComputeSlideOffset(hint, width, pixelsPerDip, fontSize)` and `MeasureText` are pure and take the pixel density, so the slide is tested at 100% (1.0) and 150% (1.5) without a window; the box passes its own density and font size. (3) Index across the line: the argument index is the ClassicScript command service's (`GetArgumentIndexAtOffset`), now tested for commas in a trailing comment (not counted, the caret inside the comment is past the last argument), continuation lines (`>` joins the lines; the first argument of the second line is the next index), and a caret before the equals sign (not an argument). The language does not treat quotes specially: a comma inside quotes would split an argument, as the line service always did; the compiler's own rule for quoted commas was not checked, so a text argument with a comma is a possible difference (listed as an owner question with the default "keep the WinForms behaviour"). (4) The real long signature: `GlobalTrigger=` has seven arguments and a label wider than a status bar zone; for the caret in each argument, at both densities, the start of the current argument stays in view and the end of the next one is in view unless the current argument would leave (the rule of `ComputeSlide`), and the text starts at the first argument when the caret is in the first. (5) Empty, not hidden: with no hint the box shows no text and stays visible, so the bar does not jump. GameFlow and TRX have no signature help yet, so their documents show an empty box; Lua shows the hint of its server where the server answers signature help. Tests: the slide at two densities over the real GlobalTrigger signature, the theme colours and their change, the empty box stays, and the index tests in the language suite | agent (owner delegated) |
| 2026-11-23 | T15, T20, phase 7 (Empty states; virtualization with 10k rows) | Empty states for every pane, and virtualization verified. Every pane of the T15 set now has the view of its slice (the seven `IStudioPaneContributor`s), so the phase 5 placeholder is never shown; `PlaceholderPaneView` and its "not available yet" texts stay as the fallback for a pane that has no contributor (a module that does not supply one), which is why the layout test now asks the registered contributors instead of a hard-coded list. Empty states: Outline ("The active document has no outline."), Problems ("No problems."), Script Catalog (no catalog for the engine; and the empty search result with links), References ("Press Shift+F12 on a name..."), Find in Files ("Type what to find and press Enter.", shown until the first search, a search with no result says so in its status line) were already in or are bound now (the Find in Files text existed in the view model and was never shown; this item binds it); new in this item: Explorer ("The script folder has no files to list.", or "No file matches the filter." while a filter hides everything; it shows only after the first read of the folder, so it does not flash while the tree loads) and Output ("The output of a build appears here.", gone with the first line, back after Clear). A test builds the view of every pane in an empty project and checks that the visible text is its empty text, so a new pane without one fails. Virtualization with ten thousand rows (tests, not a timing claim: each asserts fewer than 200 realized containers and a generous time limit, 30 s): the Output list (10,000 lines, a seventh of them errors), the Problems grid (10,000 problems from one source, whole-project scope) and the Script Catalog grid (one synthetic category of 10,000 rows, with the search narrowing them at once). The Find in Files and References trees are the shared tree list control, which asks the controller for the rows in view only; the test lists 10,000 results in it and checks that the view does not build an element for each, which is a weaker check than a count of containers. Not measured: the first paint of a 10,000-row Problems grid in a real window on the owner's machine (the smoke recipe measures it) | agent (owner delegated) |
| 2026-11-23 | T15, T18, T20, T47d, T10, phase 7 exit | Phase 7 exit, verified in the real TombIDE (Debug x64 build of the commit before this row, PrintWindow screenshots, Configs restored, `p7-exit-smoke.ps1` and `smoke-phase7b.ps1` in `../tomb-gate4-work/scripts`, one generated TRNG project and one TEN project; screenshots in `../tomb-gate4-work/smoke-run/p7-*`). Default layout, TRNG: the Explorer lists `English.txt` and `Script.txt` with the problem badge on the script, the Outline lists the sections and the levels, the Script Catalog shows "Mnemonic Constants (1043)" with the search box, the Description and Open as table buttons, the grid (two columns at the width of the right column, the third hidden) and the footer with the copy hint, the Problems list holds the error, the warning and the message of the analysis with its filters, Compiler Output shows "The output of a build appears here.", Find in Files shows its boxes and "Type what to find and press Enter.", References shows "Press Shift+F12 on a name to list its references.", and the status bar shows the position, the problem counts, the argument hint of `Legend=` with the argument underlined, the language, the encoding and the zoom. Classic layout, TRNG: the Outline on the left, the Explorer on the right, and the bottom group of Script Catalog, Compiler Output, Find in Files, Problems and References, where the Script Catalog is wide and shows all three columns. Default and Classic layouts, TEN: the Explorer lists the folders and the Lua files with badges, the Outline lists the Lua symbols of the server, Problems holds 3,311 warnings (a virtualized list), the status bar reads "Lua (Scripts): ready" and "Lua", and the Script Catalog shows the empty state "The engine of this project has no Script Catalog." (the TEN profile has no catalog source). Edit > Look Up in Script Catalog with the caret on `Legend=` opened its description in the reference split beside the code (plain text, the syntax line first); the table button opened the whole category in the split with all three columns. Bugs the run found and fixed before this row: (1) a table or a description made the real dock activate the reference tab, so the status bar lost its editor and the Edit menu could not look anything up; the studio now activates the tab that was active once the dock has settled (the unit tests had checked the active tab before the dock built the pane); (2) the theme bridge defaults that followed the palette could not be frozen, and the theme applier restores the previous value of a key when a studio is disposed, which a brush owned by one thread refuses from another (the Explorer and module tests failed whenever they were disposed off the UI thread); the two defaults are literal again and the bridge test names them as its only exception. What the run could not check: key input (the keystrokes of `SendKeys` do not reach the studio window, as the phase 6 exit found, so Ctrl+C, Ctrl+Shift+C, F12, the palette prefixes and Ctrl+Shift+F are covered by unit tests and the menu items were driven through UI Automation instead), drag and drop, the delete dialogs, a TR2X project (the phase 6 exit ran one), and the first paint time of 10,000 rows on the owner's machine. Counts after the phase (Debug x64, no run aborted): `TombLib.Tests` 225, `TombLib.Scripting.Tests` 1359 (+1 skipped), `TombEditor.Tests` 103, `TombLib.Scripting.Wpf.Tests` 348 (+2 skipped), `TombLib.Workbench.Tests` 208 (+1 skipped), `TombIDE.ScriptingStudio.Tests` 479 (+1 skipped), `WadTool.Tests` 7, `SoundTool.Tests` 13. Timing: the Studio suite has timing-sensitive tests that failed once each in some full runs of this step and passed alone (`Ten_RegisteringALevel_EditsTheOpenFlowScript_...`, whose failure message now names the reason, the undo step of `ReplaceAll_...`, the draft test whose project-folder check was too broad and is fixed); the last full run was clean. Open after the phase: the "Open in Script Catalog" link of the hover card (needs a hook in `ScriptEditorServices`), the phase 6 review nits listed in the "Phase 6 review" row, the owner questions below, and the owner's own items (the DPI checklist of phase 5, the docking pass, the acceptance of the TRNG corpus). Owner questions, with the defaults used: the quoted comma in a ClassicScript argument (default: the WinForms rule, a comma always splits); a destructive delete of a file the engine needs (default: ask, No is the default button); whether the Script Catalog lists the hexadecimal value before the macro as the data does (default: the order of the catalog data); the palette texts of the CodeKit providers are English until the library takes texts (default: English) | agent (owner delegated) |
| 2026-11-23 | T35, phase 6 review | Phase 6 review, the rest (a second step after the phase 7 exit, finishing the findings that the row above left open.) #11 (`ActiveBinding.RecreateFeaturesAsync`): while the old backends stop, `GetFeatures` returns a set with no providers instead of starting a second server (the caller rebinds its views when the restart ends), a second restart in the window does nothing, and a binding that is disposed meanwhile creates no new set (`ObjectDisposedException` no longer reaches the command); a test holds the old provider's dispose. #15 (library files): `DocumentSession.AddReadOnlyPolicy` keeps a file read-only for everyone: the Lua module registers the library folders of its `.luarc.json`, the editors of those files are read-only and `ApplyEditAsync` refuses (changing nothing, not even the other files of the edit) every workspace edit that changes, creates, renames or deletes one; a library folder outside the binding root counts too (its files open with no binding); the folders are cached with the stamp (time and length) of the `.luarc.json` instead of being parsed on every open; two tests. #16: `classicScript.openStringTable` keeps its answer for the version of the document text (and the path), so a state query no longer copies and classifies the whole document each time; a test follows the text through a change and back. #18 and #19: `tabs.json` keeps the editor of the active tab (`ActiveEditorId`, optional, so an older file reads as before), so a file open as a table and as code comes back with the tab that was active; the build-on-save test no longer sleeps to prove that nothing happens: `BuildOnSaveService.HasPending` is asserted (true after a user save, false after an autosave); new tests for the code view opened before the table (one undo step), a read-only table that kept its rows (the commit of a cell writes nothing) and two language files (two tables, two histories); the last bullet of #19 (`TrxLevelRegistrationTests` pinning #1 and #2a) was fixed with #1. Not changed: the view model subscription of `StringTableEditorView` (view and view model share one lifetime). #20 (rest): the build output texts ("Building...", "Not saved:", the result lines, a missing builder) and the Problems source names ("Build", "<language> (project)", "<language> server (<folder>)", with the display name of the language, so the coming rename needs no change here) are string table entries; the 18 texts of the nine declared settings are in `TombIDE.json` under `Settings` and a test checks every `All` list of settings against the table and the English text of the descriptor, so a new setting that forgets its keys fails; `DocumentSession.ApplyEditAsync` takes the cancellation token last. #21: the relaunch passes its arguments as an argument list (a project folder with a trailing backslash no longer breaks the command line), and the switch carries the start time of the old process (`--wait-for-exit <id>@<ticks>`), so a process that got the same id later is not waited for. | agent (owner delegated) |
| 2026-11-23 |  | Phase 7 review (an Opus review of `b1d15468e..55e4bb326`, `review-phase7.md`: 1 blocker, 10 important, 11 nits; fixed in separate commits, in the order of the coordinator.) #1 (TR1X reachability): a TR1X project reports the game version `TR1`, and TombIDE has no project of the original Tomb Raider 1, so `GameVersionHelper.IsTrxProject` decides by the project type (`TR1XGameProject`) or the TRX game versions, the script option is offered for every TRX project, TR1 and TR1X start their music at track 57, both level forms use the one predicate, and the gate test builds the real project types (`TR1XGameProject`, `TR2XGameProject`, `TR3XGameProject`, the TR2 and TR3 ones, TR4, TRNG, TEN) instead of a proxy with a version no project reports. #2 (`strings.json5`): the TR1, TR2X and TR3X presets keep the level titles in `cfg/trN/strings.json5` (`{"levels": [{"title": ...}]}`), matched to the levels of `gameflow.json5` by position; registration is now one workspace edit over both files (the game flow insert and `{"title": "<name>"}` at the end of the titles, with the same comma and bracket rules, one undo step), it refuses the whole registration with a reason when the counts differ (a title on the wrong level is worse than none), a folder without `strings.json5` (an older engine) keeps the game flow edit alone, and a rename and the level status look in both files. What was not verified: whether the engine refuses unequal counts (no game data here to start it); the edit keeps them equal, which is the safe reading. CORRECTION (phase 8): the add-level smoke of the phase 7 review ran with the box "Add level to gameflow.json5" turned OFF, because its script clicked the box and the box is ticked by default, so it proved nothing about registration; the real runs, with the box left as it is, are in the row "Phase 8 exit". #3 (cut and paste of a required file): `PasteAsync` reads the system clipboard and, when it holds a cut (this explorer's or another application's), asks the move question of the required files before it pastes; No leaves the files and the cut on the clipboard. The drop of a drag already asked through `FileTreePolicy.ConfirmMove`; both ask through `ExplorerFileOperations.ConfirmMoveAsync`, which a test covers (a real drop needs the control; the library calls the hook before it moves anything). Tests: cut and paste of `Script.txt` with No and then Yes, copy and cut of ordinary files ask nothing. #4 (closed game scripts): the applier opens closed files with one set of options, so `ApplyEditAsync` first opens the closed game scripts that an edit names with `OpenOptionsFor` (an ASCII file is Windows-1252, T47a), and releases them when the apply is done; a closed ASCII `English.txt` that gets an accent is written as the single byte `0xE9` (test). #6 (the root cause of both flaky tests): `ApplyEditAsync` now ends only after `SettleViewsAsync` (two rounds of the lowest dispatcher priority, which run after every refresh of the open views that the coordinator posted), before its undo group closes and before the clean documents are saved; a save that answers HeldBack is retried once after the views settled; the polling loop of the Replace All test is gone and the test asserts the undo entry at once. Stress with a busy loop on every core (22): 12 runs of the Replace All test alone passed; 4 runs of the group of the timing tests (Ten registering, Replace All, Open as table, drafts, the encoding test) were made and one of them failed in the Replace All test (its message was not captured and the failure did not come back in the 12 single runs): not explained, and stated as such; the full studio suite passed afterwards. #5 and #10 (Replace All): the closed files are read first, then one step with no await reads the editor text of the open documents and plans every edit, so no typing, reload or server edit can come between a text and its edits; when the planned count differs from the one the user confirmed nothing is applied and the status says so (a new text `ReplaceChanged`); the command cancels a running search, sets `IsSearching`, logs and reports an exception like `FindAsync`. #7 (F12): the lookup is available only where a catalog of the engine serves the language of the document (`Profile.Catalogs`), so it is off in Lua, GameFlow and TRX files however good their hover is, with its own reason; the lookup uses the symbol of the hover (`HoverInformation.SymbolName`, which the ClassicScript hover now sets to the flag for a value placed in a flag), not the English text of the hover. Owner question 1 (a comma splits): `Name=` and `Legend=` take the rest of the line as one text, so the argument index of both is 0 whatever the commas (tests). #8: `EditorThemeService` marshals the restore of the application resources to the UI thread through the injected dispatcher when the studio is disposed from another thread (the literal brush defaults of the earlier fix stay; making them follow the palette again is a later nicety). #9: the correction of the focus after a reference opens uses the injected dispatcher at the lowest priority instead of `Application.Current`, and the table test records the activations of the layout and flushes the dispatcher twice before it asserts, so it fails when the correction is missing (it asserts that the reference tab was active at some point). Hover card link (the open item of phase 7): `ScriptEditorServices` gets two hooks, `CreateHoverLink` (document and hover to an optional `ScriptHoverLink`) and `OpenHoverLinkAsync`; the hover card adds the link under the text of the language and the Markdown renderer hands a click on it to the host. The Script Catalog service fills them through `DocumentSession.HoverLinkFactory` and `HoverLinkOpener`: a symbol of a language that a catalog serves gets "Open in Script Catalog" (the scheme `tide-catalog`), a header or a directive (it has a definition) and a hover with no symbol get none, and the click opens the description in the reference split and joins the navigation history like F12. Tests: the studio test (the link, the three refusals, the opened tab) and the Wpf test of the hover content. #11a (reference descriptions): the hover-card link, the other open part of the item, is the row before this one's last sentence; #11b: tests for the wheel over the closed category box, `MoveCategory` wrap and the width of the category names in a 300 DIP pane (Ctrl+PageUp and Ctrl+PageDown read the real keyboard state, so the key itself is covered by the view model call); #11c: the drag-and-drop move question is the one hook that a test calls, the clipboard has its tests; #11d: the output texts are localized (phase 6 review #20). #13: `DocumentAccess.TryGetOpenText` is for the UI thread (it verifies), `TryGetOpenTextAsync` serves the other threads, and the outline workspace symbols use it and decode closed files like the documents do; a module whose `Register` or `Activate` throws halfway disposes what it added (`DisposableList.Create`). #14 `LazyFileQuickPickProvider` uses `Lazy`. #15 `DataGridColumnPriority` keeps and removes its column handler and shows the hidden columns again when turned off. #16 the clipboard copy retries and logs when another process holds the clipboard. #17: see #13. #18: the `!` of the references tree and the literal zero-width space are gone. #19: the vacuous waits of the Lua test, the shared read of the draft test; not changed: the 200 ms wait of the Outline test (a negative assertion on a timer of the library). Owner question 4 (palette texts): the four library option records of the palette modes are filled by `ControlStrings.Fill` (the texts are in the string table, the default of the container separator as a JSON escape), so the question is withdrawn. Not fixed: #12 (the small forms of the TRX insert), #21 (F3 is decided by the key audit of phase 8, see the key rows), #22 (a copy that replaces a file of an open document: an upstream gap, Replace in the conflict dialog is permanent like in Explorer). | agent (owner delegated) |
| 2026-11-23 | T16, T43, phase 8 | Phase 8 settings (phase 8, the shared options shell.) `TombLib.Workbench.Wpf/Options`: `OptionsViewModel` (pages from the first part of the category of each descriptor, groups from the rest, a control kind from the type and the editor hint, search over title, description and id, the modified marker, reset per setting and per page, drafts that Apply writes once and that remove the entry of a value that went back to its default, Cancel that drops them, a live `GetEffectiveValue` and `DraftChanged` for previews, a hand edit of a file shown in every setting without a draft, availability rules a switch can follow, custom pages in the same list), `OptionsWindow` (the look of the options window of Tomb Editor: DarkUI window, sidebar page list, group boxes, Apply / OK / Cancel, resizable, the size handed to the host) and `OptionControlSelector`. Decisions: two scopes as in VS Code, a user file and the project file (`.tide\settings.json`), the project scope lists only the settings that allow it and shows what it inherits; `ISettings` gained the untyped `GetValue`, `GetStoredValue`, `SetValueAsync` and `HasProjectScope` that a generic window needs; the texts of the window are `OptionsLabels` (English defaults, the application fills them); page titles and group headers come from `~TombIDE.Settings.Page.<name>` and `Group.<category>` with the category as the fallback. Tomb Editor behaviour is untouched (it keeps its window until phase 11). Tests (12): generated pages and controls, search, drafts and Apply, one write per setting, Cancel, resets, a refused value, a hand edit, the project scope, pages left out, a dependent switch, and the real window with a check box and a group box. Phase 8 settings, the studio on the shell: `EditorSettings` (20 declared settings of the editor with ranges, defaults of `ScriptEditorSettings` and the same ids in the files), `EditorSettingsService` (reads them, applies them to every open view when one changes, once for a burst, and hands them to a view that opens), `StudioSettings.EditorTheme` (empty is the default of the palette; the Options window hides it as a text box and has the page of themes instead), `EditorThemeService` on `ScriptThemeService` (the chosen theme, the themes folder `Themes` beside `ScriptingStudioSettings.json`, a chosen theme that is gone falls back to the default of the palette), `OptionsService` and `OptionsCommands` (`options.open` opens the window as a dialog owned by TombIDE), `EditorPreviewFactory` and `SettingsPreview` (real editors, read-only, with a short sample for each language), `KeyboardOptionsPage` (the list, the recording box, assign, take over, remove, reset, reset all, the preset of the classic keys, notes about the command that has the keys and its scope; changes are staged and written by Apply), `ISettings` and the page order. Decision: one set of editor settings for all languages instead of one for each (the old studio had four copies of the same fields); deviation from the old per-language fields, VS Code does the same. Deviation: the project scope is offered only for the settings that make sense to share (font, wrap and the other view and typing switches, the language switches), never for the undo steps, the hover delay and the theme. Not done in this step: the keyboard defaults audit and the F12 change (next rows). | agent (owner delegated) |
| 2026-11-23 | T44, phase 8 | Preview.65 adoption (adoption of preview.65.) `NickelonyVersion` moves from 1.0.0-preview.64 to 1.0.0-preview.65 (the local feed `../LanguageServer/artifacts/packages`), with a full restore and build and the 8 test projects: TombLib 225, Scripting 1368 (+1 skipped), TombEditor 103, Workbench 220 (+1), Wpf 349 (+2), Studio 495 (+1), WadTool 7, SoundTool 13, no run aborted. The item of the batch that TombIDE uses follows in its own commit: `TreeListView.IconFactory` (the Explorer icons of D4: the vector icons of `TombLib.Icons` by kind of file, only the cached frozen `ImageSource` of `IconSources` per kind, never an element, nothing built per redraw; the glyphs stay as the fallback). `DocumentOpenOptions.SelectNoBomEncodings` is deliberately not adopted yet (coordinator, after the review of preview.65): its delegate gets a context with the document uri and the bytes in preview.66, because a bytes-only rule cannot tell a game script from a `.lua` file; `OpenOptionsFor` and `IsGameScript(path)` keep the encoding rule of T47a until then (phase 6 review #12 stays open on it). Not adopted: `Toolkit.FuzzyMatching` (`NameSuggester`, `EditDistanceCalculator`): TombIDE has no edit-distance code of its own; the only ones in the repository are `TombLib.Levenshtein` and its three users in the Tomb Editor forms (a substring distance for a search box), which are not a clean swap and are Tomb Editor's. Explorer icons (D4, `IconFactory`): `ExplorerIcons` maps a row to an icon of `TombLib.Icons` by kind (folder; `.txt` text; `.lua` the TEN icon; `.json`, `.json5`, `.xml` data; images; archives; any other file the plain file icon) and returns the cached frozen image of `IconSources`, so the same kind gives the same instance; tests pin the kinds and the identity of the image. | agent (owner delegated) |
| 2026-11-23 | T19, T4, phase 8 | Key audit (owner rule of 2026-11-23: the industry standard wins over the keys of the classic TombIDE; a deliberate deviation for the phase 10 parity pass.) Audit of every default binding of the studio and of the host keys that share the keyboard. CHANGED (old key to new key, the standard): Go to Definition `edit.goToDefinition`, new, F12 (VS Code, Visual Studio), where the language has no definition at the caret and a catalog serves it F12 falls back to the Script Catalog entry, so F12 on a ClassicScript command still opens its description as in WinForms; Look Up in Script Catalog `edit.lookUpInCatalog` F12 to Ctrl+K Ctrl+I (the chord of VS Code for the information card of a symbol); Build `build.run` F9 to Ctrl+Shift+B and F7 (VS Code, Visual Studio; F9 is the breakpoint there); Toggle Bookmark `edit.toggleBookmark` Ctrl+B to Ctrl+K Ctrl+K (Visual Studio; Ctrl+B is the side bar in VS Code); Close All `file.closeAll` Ctrl+Shift+W to Ctrl+K Ctrl+W (VS Code; Ctrl+Shift+W closes the window there); host: open the project folder F3 to Shift+Alt+R (VS Code: reveal in the file explorer; F3 is Find Next). NEW where WinForms had no key: Comment Lines Ctrl+K Ctrl+C and Uncomment Lines Ctrl+K Ctrl+U (Visual Studio), Reindent Shift+Alt+F (VS Code, format document), Trim Trailing Whitespace Ctrl+K Ctrl+X (VS Code), Options Ctrl+Comma (VS Code, Visual Studio), Explorer Ctrl+Shift+E, Problems Ctrl+Shift+M, Output Ctrl+Shift+U (VS Code). UNCHANGED and standard: Ctrl+N, Ctrl+O, Ctrl+S, Ctrl+Shift+S (save all), Ctrl+W, Ctrl+Z, Ctrl+Y and Ctrl+Shift+Z, Ctrl+X, Ctrl+C, Ctrl+V, Ctrl+A, Ctrl+F, Ctrl+H, F3 and Shift+F3, Shift+Alt+Right and Left (expand and shrink the selection), Ctrl+F12 (implementation), Shift+F12 (references), F2 (rename), Ctrl+Shift+F and Ctrl+Shift+H (find and replace in files), Ctrl+P, Ctrl+G, Ctrl+Shift+O, Ctrl+T and Ctrl+Shift+P or F1 (the palette modes), Ctrl+Tab and Ctrl+Shift+Tab (recent tabs), Alt+Left and Alt+Right and the mouse buttons (navigation), Ctrl+Equals, Ctrl+Minus and Ctrl+0 (zoom). KEPT because the standard has no conflict in a tool with no debugger or run command: F5 (open the #INCLUDE link; F5 is start debugging in the standards), Ctrl+F5 (new include at the caret; start without debugging), F4 (launch the game, host), Ctrl+Shift+F12 (type definition, no default in the standards). F1 of the classic TombIDE (type the first available ID) is the palette (F1 of VS Code) and the command has no default key; it is in the editor context menu. The string table keys (Ctrl+Left and Ctrl+Right between the tabs of the table, Delete and Ctrl+Delete clear a string) are bindings of the table control, so the editor keeps word movement and delete. The preset "Classic TombIDE keys" on the page of the shortcuts (a button, staged like any change) gives F9, Ctrl+B, F12 for the lookup (and none for Go to Definition) and Ctrl+Shift+W back; the three that the host or the plain key table cannot offer (F3 in the host, the comment keys that had none) are not part of it. | agent (owner delegated) |
| 2026-11-23 | T16, T19, T47c, phase 8 | Phase 8 smoke fixes (the options smoke in the real TombIDE found three defects, fixed with their tests.) (1) The font family box of the Options window was empty: the DarkUI combo box template has no editable text part, so an editable box with a `Text` binding showed nothing; the box is a plain list now (`SelectedItem` on `TextValue`) over `OptionItemViewModel.FontChoices`, the installed fonts plus the stored value when it names a font that is not installed (a hand edit), so the list always shows the current value. (2) The shortcut list was a `ListView`, which DarkUI does not style (light rows with pale text); it is a `DataGrid` now, like the Problems list. (3) The commands of the palette modes (`palette.files`, `palette.commands`, ...) and the pane commands (`view.pane.*`) showed their ids on the shortcuts page: the string table has `Commands.palette.*` and `Categories.palette` (the same English texts as the defaults of the palette), and a pane command takes the title of its pane. Tests: `TheFontList_ShowsTheStoredFont_EvenWhenItIsNotInstalled`, `EveryRowOfTheKeyboardPage_HasATitle_NotTheIdOfTheCommand`. | agent (owner delegated) |
| 2026-11-23 | T16, T19, T43, T44, phase 8 exit | Phase 8 exit, verified in the real TombIDE (Debug x64 build of the commit before this row, PrintWindow screenshots, Configs restored, scripts `p8-options-smoke.ps1`, `p8-handedit-smoke.ps1`, `p8-keys-smoke.ps1`, `p8-addlevel-smoke.ps1` in `../tomb-gate4-work/scripts`, screenshots in `../tomb-gate4-work/smoke-run/p8-*`). Options window (Options menu, "Text Editor Settings..."): the pages Editor, Colour theme, Documents, Window, ClassicScript and Keyboard shortcuts for a TRNG project (a project with `.tide\settings.json` adds the project scope, which lists the settings that allow it); the Editor page shows the font, view and typing groups with the default under each setting, and the live preview of a ClassicScript sample under the list; the search "wrap" leaves the one page and the one setting; the colour theme page lists the themes by origin with a live preview; the ClassicScript page shows the compiler switch with the "used only while the old compiler is selected" note and the dimmed include option; the shortcuts page lists the commands with their titles. Exit criterion: a hand edit of the project file (`{ "editor.fontSize": 24, "editor.wordWrap": true }`) shows in the editor at once (the text is large) and in the window under "This project" (24, word wrap ticked, the reset marker on both, "Your value" under each); Apply, restart and the file round trip are covered by `OptionsTests` and `OptionsViewModelTests`. Keys in the real exe (real key events, not `SendKeys`): F3 in the editor opens the find bar (Find Next) and no folder window opens (the count of Explorer windows is the same before and after), so the host's F3 no longer collides (it was removed in the key audit, the project folder is Shift+Alt+R); Ctrl+F opens the find bar; Ctrl+Comma opens the Options window. Hover card: the card on `Legend` shows the syntax text, the link "Open in Script Catalog" and the diagnostic; a click on the link opens the description of `Legend=` in a split beside the code. The Explorer rows draw the new vector icons. TR1X and TR2X add-level (the box "Add level to gameflow.json5" ticked, which is its default, and never touched by the script: the screenshots before the input and before Create show it ticked): TR2X adds `// Level 2: Smoke Temple` with the template entry (`Smoke_Temple.tr2`, music 29, `tr2_classic`, the three sequence items, empty injections) after the last level of `gameflow.json5` and `{"title": "Smoke Temple"}` at the end of `levels` in `strings.json5`; TR1X (the TR1 preset, a project of the type TR1X) adds `Smoke_Temple.phd`, music 57, `tr1_classic` and the same title; a diff against the preset files shows nothing else changed in either file. What the first runs of this step got wrong: the script of the phase 7 review clicked that box, which turned the generation off, so the earlier TR2X add-level run proved nothing (corrected above), and the runs of this step that clicked or tabbed to it showed no registration for the same reason; it was the script, not the product. Counts (Debug x64, all eight projects run on the tree before the smoke fixes, no run aborted): `TombLib.Tests` 225, `TombLib.Scripting.Tests` 1369 (+1 skipped), `TombEditor.Tests` 103, `TombLib.Scripting.Wpf.Tests` 349 (+2 skipped), `TombLib.Workbench.Tests` 220 (+1 skipped; the smoke fixes add one test), `TombIDE.ScriptingStudio.Tests` 514 (+1 skipped; the smoke fixes add one test), `WadTool.Tests` 7, `SoundTool.Tests` 13. Owner questions, with the defaults used: one set of editor settings for every language (default: one set); the project scope only for settings a team shares (the editor look, the build switches), as declared per setting; the preset of the classic keys (default: offered, a button on the shortcuts page); F5 and Ctrl+F5 kept for the ClassicScript include commands, F1 is the palette, and "type first available id" has no key (default: as listed in the key audit row); F12 is Go to Definition with the catalog as the fallback (default: the standard key wins). Upstream gaps: `SelectNoBomEncodings` of `WorkspaceEditApplierOptions` has no uri in its delegate before preview.66, so the per-path Windows-1252 rule stays in `DocumentSession.OpenOptionsFor` (the phase 6 review #12 stays open until the coordinator sends preview.66); the library has no drop and drag test seam for the tree list; no copy-replace guard in the applier (phase 7 review #22); no "add without activating" option for dock items. | agent (owner delegated) |
| 2026-11-23 | T47a, T44, phase 6 review #12, phase 8 | Preview.66 adoption and the encoding selector (phase 6 review #12). `NickelonyVersion` moves from 1.0.0-preview.65 to 1.0.0-preview.66 (the local feed), with a full restore and build. The rule "an ASCII-only game script is Windows-1252" is now the `SelectNoBomEncodings` hook of the shared `DocumentOpenOptions` of the session (`DocumentSession.SelectNoBomEncodings`: `IsGameScript(context.DocumentUri.LocalPath)` and `Ascii.IsValid(context.Bytes.Span)` give `[Windows1252]`, everything else gives `null`, which keeps the defaults), so every part that opens a file with the shared options applies it: the tabs, the workspace edit applier, the draft restorer (it gets `OpenOptions`) and the history tracker (it now gets `openOptions: _openOptions`, which it uses to open a file again when an entry undoes its text). The shared options still list `[Utf8, Windows1252]` as `NoBomEncodings` beside the selector (the coordinator's note: a file the store saved as Windows-1252 must reload). The document keeps the selector, so a reload with no encoding and the adoption of a disk text run it again (a Script.txt that another program rewrote as UTF-8 with an accent reloads as UTF-8). Removed: the per-path special case of `OpenOptionsFor` (which now only sets the format of a new file), `IsAsciiFile` (a second read of the file) and the pre-open of the closed game scripts of an edit in `ApplyEditAsync` (`OpenClosedGameScriptsAsync`), which only existed because the applier had one set of options. Tests: `AnAsciiLuaFile_KeepsTheDefaultEncoding_NotWindows1252`, `AnAsciiGameScript_RewrittenAsUtf8OnDisk_ReloadsAsUtf8_BecauseTheSelectorRunsAgain`, and the existing `AnAsciiScriptFileOfTheGame_IsWindows1252_...`, `AClosedAsciiGameScript_ThatGetsAnAccent_IsWrittenAsWindows1252_NotAsUtf8` (the closed file of a Replace All) and the T47a suite still pass. Counts on preview.66 (Debug x64, all eight projects, no run aborted): `TombLib.Tests` 225, `TombLib.Scripting.Tests` 1369 (+1 skipped), `TombEditor.Tests` 103, `TombLib.Scripting.Wpf.Tests` 349 (+2 skipped), `TombLib.Workbench.Tests` 221 (+1 skipped), `TombIDE.ScriptingStudio.Tests` 517 (+1 skipped), `WadTool.Tests` 7, `SoundTool.Tests` 13. One full Studio run on the tree before this step had one failure that the immediate rerun did not reproduce (the output was cut and the test was not named; the three runs since were clean), so the timing-sensitive tests named in the phase 7 exit row remain the suspects. Explorer icons: the factory still returns a cached frozen `ImageSource` for each kind of file, never an element (an element shown on two rows loses its icon in WPF); the library now calls the factory only when the key, kind, expansion or icon key of a row changes. | agent (owner delegated) |
| 2026-11-23 | T31, T44, visual pass V1 | Package colours (visual pass step 1, root cause 1 of the UI audit.) A key of a Nickelony package that nothing maps resolves from the Light file that `Generic.xaml` of the package merges, which is why the hover, the signature help, the completion documentation and the code blocks were black on dark. Design: two layers in `NickelonyThemeBridge`. The first is the theme file of each package that matches the palette (`Dark.xaml` for Dark and Black, `Light.xaml` for Light and Classic, through the `DarkThemeUri` and `LightThemeUri` of each key holder: Editor, LanguageFeatures, Markdown, DocumentViews, the docking presenter, MessageBox, QuickPick, TreeList and DragAndDrop), merged under the bridge and swapped on `ThemeChanged` (one copy of each, a test counts them). The second is the bridge dictionary, which now also maps `MarkdownRenderer*` and `ChatTranscriptView*` to palette tokens (text `Color_Text`, muted `Color_Text_Muted`, link `Color_Text_Info`, border `Color_Border`, a code block `Color_Background_Alternative`, so the documentation matches the popup chrome of the bridge). A colour that the editor theme writes into the application resources still outranks both layers. Breadcrumbs, sticky scroll, the document links and the other editor-surface keys stay with the editor theme (T31) on purpose: until the colour map of preview.67 writes them they take the file of the package, whose Dark values equal the default dark theme (editor background `#1E1E1E`), so the breadcrumb continues the editor surface instead of being a palette strip; V11 removes nothing here. `Markdown.Wpf` and `DragAndDrop.Wpf` become direct references of `TombLib.Workbench.Wpf`. Tests (`ThemeBridgeCoverageTests`): every key that the bridge does not map takes the file of the palette on each of the four palettes, one copy of each file across palette swaps, the Markdown pairs read at 3:1 or more. Audit rows 1, 4, 5, 7, 8, 12. | owner request, visual pass |
| 2026-11-23 | T31, T44, visual pass V2 | A runtime change of the theme reaches the hosted tree (visual pass step 2, root cause 2 of the UI audit.) WPF tells the elements that read a `DynamicResource` about a change of `Application.Resources` only for the trees of `Application.Windows`; the root of an `ElementHost` is no window, so after a palette swap and after the editor theme wrote its colours the menus, the docks, the lists and the editor background kept the old palette while a popup that was made later was right. Design: `TombLib.WPF.Theming.HostedThemeRoots` (a helper that Tomb Editor can take for its own hosted views). A registered root gets the text brush of the palette as its inherited foreground (no window above it supplies one) and is refreshed by clearing an entry of a dictionary that it owns, which WPF treats as a catastrophic change of its resources, so every reference below it resolves again. The refresh is requested after a palette swap (`ThemeManager.ThemeChanged`) and by the code that writes the colours of an editor theme (`EditorThemeService`, after a palette swap, after a choice of another theme in Options and after a change of the themes folder), coalesced into one pass on the dispatcher, because the order of the handlers of `ThemeChanged` is not defined. `ScriptingStudioHost` registers the content of the studio when it arrives and unregisters it on stop. Tree lists draw the icon of a row when it comes into view, so `ThemedTreeIcons.Follow` (`TombLib.Workbench.Wpf`) sets the icon factory of a tree again after each palette change; the Explorer and the result trees use it. Tests (`HostedThemeRootsTests`): a root follows a palette swap, `RefreshAll` reaches a colour that is written into the application resources, the root gets the foreground of the palette, a burst of swaps leaves one marker dictionary. Verified in the real TombIDE by switching Dark to Light at runtime (menus, docks, lists, editor background, hover and icons follow). Audit rows 13, 14 and the empty-state rows 33 and 34 in part. | owner request, visual pass |
| 2026-11-23 | T19, T22, visual pass V3 | Local styles and fixed brushes (visual pass step 3, root cause 3 of the UI audit.) A `Style TargetType="TextBlock"` without `BasedOn` replaces the DarkUI style that sets the text brush, so the empty-state texts of Output, Find in Files, Explorer, Problems and Script Catalog and the dimmed texts of the Options window were black on dark: all of them are based on the implicit DarkUI style now (`BasedOn="{StaticResource {x:Type TextBlock}}"`). The Options page list no longer fixes its selection to `#5C5C5C`: it takes `Color_Selection_LostFocus`, which is the same grey on Dark and follows the other palettes. Back and forward are the chevrons `General/angle_left` and `General/angle_right` of the icon library (white glyphs that the icon source turns dark on the light palettes) instead of a fixed blue circle; `NavigationIcons` and its resolver are gone. The cells of the string table keep their keyed styles on purpose: they take the foreground of their row. Audit rows 33, 34, 47, 49, 51. | owner request, visual pass |
| 2026-11-23 | T31, T47f, visual pass V4 | The editor look of CodeKit, completely (visual pass step 4, root cause 4 of the UI audit.) `ScriptEditorView` calls `EditorGutter.Apply` (padded line numbers, the caret line number in a stronger colour, no dotted separator, a padded edge before the text) and sets `AllowScrollBelowDocument`. `MoveLineNumbersBehindBookmarks` took the margin that follows the line numbers for the dotted separator; with the gutter that margin can be a real one (the change bars), so only a margin that `DottedLineMargin.IsDottedLineMargin` names moves with the numbers. The gutter reshapes the list after the move. Test: no dotted line is left, the spacer is last, a toggle of the line numbers moves no other margin. Audit row 11. | owner request, visual pass |
| 2026-11-23 | T20, T47c, T47g, visual pass V5 | One icon source (visual pass step 5, root cause 5 of the UI audit.) Severities and symbol kinds had no icons anywhere. Design: `TombIDE.ScriptingStudio.Icons` draws a small set of vector icons itself (`StudioIcon`: error, warning, information, hint, and the kinds callable, variable, constant, type, module, keyword, snippet, text) on a 16 pixel grid, each in a palette token (`Color_Text_Error`, `Color_Text_Warning`, `Color_Text_Info`, `Color_Text`, `Color_Text_Muted`), so no colour is fixed; the glyph of a severity is cut out of its shape, so no second colour is needed. The library icons (`TombLib.Icons`) are white glyphs that the icon source inverts on the light palettes, which would turn a red error cyan, and they are fixed colours too, so the severities and kinds are not SVG files. `StudioIcons` keeps one frozen image per icon and palette (the cache is dropped on a palette change), `StudioIconImage` is the element for a view (it draws again on a palette change while it is in a window), `SymbolIcons` maps `CompletionItemKind`, `DocumentSymbolKind` and `DiagnosticSeverity`. Used by: completion (`ScriptEditorServices.CompletionImageFor`, which fills `CompletionItemAdapterHooks.ImageFor`; the 16 pixel image column of the popup is no longer empty), the Outline (kind of each symbol), References and Find in Files (the file icon of the Explorer for a file row, through `ResultIcons`), and the Problems pane and the status bar in the next two steps. Result rows are no longer marked read-only: the tree list draws a read-only row dimmed and in italic (audit row 29); the result trees have no rename, so nothing else changes. The expand-all and collapse-all buttons (Outline, Explorer) use two new line icons `General/expand-all` and `General/collapse-all` instead of the 4 px red triangle `Misc/node_open`; their raster buckets are added. Deferred: the Explorer problem badges stay numbers, because preview.66 has only the decoration kinds None and Dimmed; breadcrumb icons need a hook of the library (preview.67 may add it); the palette (QuickPick) rows and the menu icons are step 10. Audit rows 9, 24 (source), 29, 30, 32; 3 and 36 deferred. | owner request, visual pass |
| 2026-11-23 | T20, visual pass V6, improves on the spec | Problems pane (visual pass step 6; improves on the T20 spec.) The grid has an icon column for the severity (sorted by severity, the word in its tooltip), a Code column (`ProblemRow.Code` was never bound), the description (trimmed with its full text in a tooltip), the file, the row and the new column, and the source; the order puts what identifies a problem first and the source last. The text search covers the code too. The three filters are flat toggles with the severity icon and the count (the words go to the tooltip, `Errors: 2`), and the checked state is a tint with a thin accent border instead of a solid block; the same flat styles (`Workbench_FlatButton`, `Workbench_FlatToggleButton`, in `TombLib.Workbench.Wpf/Theming/FlatControls.xaml`, merged by the theme bridge on each palette swap because their brushes read palette tokens) are the status bar items of the next step. Deferred: the per-severity counts with icons in the header of a group, and the de-duplication of the same problem from two sources (audit row 28 in part). Audit rows 24 to 27. | owner request, visual pass |
| 2026-11-23 | T10, T20, visual pass V7 | Status bar in the style of VS Code (visual pass step 7.) One strip of 22 pixels, no dialog-style buttons: every item is a text item or a flat button of the same padding (8 px; `StatusBarItems`), the pointer shows a hover tint over the full height, the keyboard shows a thin accent border, and there are no borders between items. Left: the position, the selection, and the problems as two buttons with the severity icon and the count (a click opens the Problems list limited to that kind; the screen reader says "2 errors"). Centre: the argument hint is plain muted text in Consolas without weight and without a box (the box took the editor colours and its own border). Right: build state, server state, language, encoding (a flat button now), and the zoom, which shows only while it is not 100 % and goes back to 100 % on a click (the separate Reset button is gone; its tooltip says what the click does). Audit rows 40 to 44; the server state as an icon and the language as an icon are not done (they stay short text). | owner request, visual pass |
| 2026-11-23 | T19, T31, visual pass V8, V9 (the part that needs no new library) | Tool tabs, document tab hover, the find bar toggle and the 4.5:1 rule (visual pass steps 8 and 9, the part on preview.66; the document tab D, the stripe, the unfocused-group state, the strip inset and the flat find bar need the preview.67 template keys and stay open in the plan.) The selected text of a tool-window tab was `Color_Highlight` (3.40:1 on Dark, 2.69:1 on Black): selected is `Color_Text` now, and a tab that is not selected is `Color_Text` too (it was `Color_Text` at 60 % opacity over a tint, about 2:1 on Light and Classic), so a tab is told from its neighbour by its panel colour, not by a faint text. The hover of a document tab is `Color_Background_Control` instead of `Color_Background_High` (4.33:1 on Dark). The checked toggle of the find bar is the selection colour at the `Opacity_CheckedHighlight` of the palette (a tint; solid on Classic, which keeps its white text there), not a solid block, and the border of the find bar inputs is transparent at rest. Two palette tokens move so that text on them passes: `Color_Text_Info` of Dark `#6AA9E9` to `#72AFEB` (a link in a popup was 4.28:1) and `Color_Background_Low` of Classic `#646464` to `#7C7C7C` (black text on the status bar and the tab strip was 3.55:1); both are tokens of DarkUI, so Tomb Editor takes the same change. `TextContrastTests` holds body text, the hover documentation, the code block, the link, and the text of the tool and document tabs to 4.5:1 on all four palettes and writes the measured table; `EveryTextReadsOnItsBackgroundOnEveryTheme` keeps its 3:1 floor for the rest. Audit rows 17 (now), 22, 23. | owner request, visual pass |
| 2026-11-23 | T36, phase 8 review 27, 21, 22 | Finding 27 and two nits (phase 8 review.) `BuildTests.BuildOnSave_BuildsAfterAUserSave_...`: the assertion that failed twice under load kept only `Succeeded`, so the cause was unknown. It now carries `Outcome` and `Reason`. The cause was NOT reproduced: one full Studio run with 18 of 20 cores busy (24 minutes, 522 passed), six runs of the test alone under the same load and a run of the Building and Documents groups under load all passed, so the message is the instrument if it comes back. The most likely answer of the three non-success outcomes of `SaveAsync` is `HeldBack` (the editor publishes the user save and the new typing through the dispatcher, which load delays), so the test settles the views before the autosave and asks once more on `HeldBack`, as `ApplyEditAsync` does and as the autosave timer does on its next tick; a `Conflict` or an `Unencodable` would still fail with its reason. Nits 21 (the two CS8604 of `BuildService`: `?? string.Empty`) and 22 (the summaries of `StudioSettings`). Other failures under that load, not of the Studio tests that this finding names: `CtrlTab_VisitsTheTabsInTheOrderTheyWereUsed` and `AnAsciiScriptFileOfTheGame_IsWindows1252_...` once each in a partial run, and `Load_RightAfterTheViewWasCreated_ColoursTheFirstLine` (40 loads at up to 3 seconds each, so over its 30 second limit when the machine is busy); none failed alone. | review of phase 8 |
| 2026-11-23 | T47a, phase 8 review 13 | Finding 13 (phase 8 review.) A closed ASCII game script opens as Windows-1252 inside the applier, and a character that it cannot store (a replace of `a` by `ł` over `English.txt`) failed the commit and left the document tracked, unsaved and without a tab. Now every document of `FailedCommits` that the apply opened, or that has no editor, is discarded and released, so the file and the store are as they were; the edit still fails with the reason that the file could not be saved. The refusal before the apply (`FindUnencodable` on the new text) that the review also suggested is not added: the failure reason and the clean state are the same for the user, and the check would repeat the encoding rules of the library. Test: `AClosedAsciiGameScript_ThatGetsACharacterWindows1252CannotStore_...`. | review of phase 8 |
| 2026-11-23 | T19, T47f, phase 8 review 10 | Finding 10 (phase 8 review.) Go to Definition (`edit.goToDefinition`, F12) was declared and bound in the Script Catalog slice because of its fallback, so a composition without that slice had no Go to Definition even for Lua, whose definitions come from the server. It is a command of `EditCommands` and a binding of `CoreKeyBindings` now, beside Go to Type Definition and Go to Implementation. The catalog contributes the fallback through `IDefinitionFallback` (`CanServe`, `GoToAsync`), which `ReferenceDescriptionService` implements and `EditCommands` asks when the language has no definition at the caret; the command is available when the language serves definitions or a fallback can serve the document. The existing F12 test (the catalog opens the description of a command) and the menu test (the entry moves in front of Go to Type Definition) pass. Test gaps of the finding that are not closed: a ClassicScript directive that has a definition must go to it, and a Lua file with no definition must do nothing (no catalog serves Lua); both follow from the code path but are not pinned by a test yet. | review of phase 8 |
| 2026-11-23 | T19, phase 8 review 9 | Finding 9 (phase 8 review.) The side bar of the host said "Open project directory (F3)" while F3 is Find Next and the folder opens with Shift+Alt+R (`FormMain`): the tooltip says Shift+Alt+R. The move of the host key applies to every tab of TombIDE, not only the studio (Level Manager, Project Master), because `FormMain` handles it for the whole window; it is the owner rule of 2026-11-23 (the standard key wins), recorded here as the deviation from the WinForms baseline for the phase 10 parity pass. Shift+Alt+R in the real exe is verified with finding 8 (the keys smoke). | review of phase 8 |
| 2026-11-23 | T16, T30, T31, phase 8 review 1-5 and 7 | Options window findings (phase 8 review; fixed before phase 9 touches the window.) (1) `OptionsPageViewModel` is disposable and `OptionsViewModel.Dispose` (the window closes) disposes the content, the preview and the custom page, instead of the preview and the theme page disposing themselves on `Unloaded` and handing the same disposed instance back when the user returned to the page; test: unload the preview, change a draft, the preview follows. (2) A stored theme that the catalog has not (a file that is gone or does not read) stays a line of its own, "{0} (not available)", so the page is not changed and Apply does not erase the choice; the ids compare without case; test with a missing id. (3) The project scope writes any draft that the user made, even one that equals the value of the user, because a project file that holds the value is what shares it with the team; only a reset removes the entry (the model keeps the staged resets apart from the drafts); test with the user value `true` staged as `true` in the project file, then reset. (4) The user scope shows a second line under a setting that the project file overrides, "This project sets {0}, which applies here."; test. (5) The font list is built again when the shown value changes (scope switch, hand edit), and a stored name that differs from an installed one only in case is listed, because the selection matches exactly; test. (7) The theme page follows `EditorThemeService.Changed` (raised on the UI thread after a change of the themes folder), so a theme that is dropped while the window is open appears in the list at once, and the test drops one; the page is disposable so the subscription ends with the window. Finding 6 (the models create and cache `FrameworkElement`s) is NOT done: the lifetime defect that it caused (1) is fixed, but the page models still hold elements (`CreateContent`, the preview factory). The MVVM way is page models as data with `DataTemplate`s chosen by the window or its host and disposed with it; that touches the shell contract that Tomb Editor takes in phase 11, so it is left as the first item of phase 11 with this row as its reason, and the keyboard page buttons that forward `Click` to the model (the related nit) go with it. | review of phase 8 |
| 2026-11-23 | T15, T20, visual pass V10 (part) | Remaining audit items, the part that needs no library change (visual pass step 10, not yet ticked.) The filter boxes of the Explorer, the Problems list and the result trees show their tooltip text as a placeholder through the DarkUI `WatermarkService` (audit row 39); the Explorer toolbar uses the monochrome line icons `General/create_new` and the new `General/new-folder` (with its four raster buckets) instead of the colour icons `Misc/NewFile_6276` and `Misc/folder_Closed_16xLG`, which the light palettes inverted into dark blue blocks (row 37 in part: the Refresh, target, show-all and open icons were line icons already). Open: the gap between the icon and the name in a tree row and the Lua glyph (row 35, in the tree template), the match lines of References in the editor font with the match highlighted and the plural of "files" (row 31), the icons of the palette rows and of the menus (rows 45, 46), the frame of the Options preview (row 50; it goes with finding 6 of the phase 8 review), and the code highlighting of the hover (row 6, a highlighting catalog for the popup Markdown). | owner request, visual pass |
| 2026-11-23 | T44, visual pass V11 | Preview.67 adoption (pin.) `NickelonyVersion` moves from 1.0.0-preview.66 to 1.0.0-preview.67 (the local feed), full restore and build with 0 errors. Breaking change of the library: `FindBarLabels.ReplaceCaption`, `ReplaceAllCaption` and `SelectionScopeCaption` are gone (the buttons show icons); `ControlStrings` fills the labels by reflection over the keys of the string table, so the only change is that the three texts are removed from `TombIDE.json`. Tests, Studio 525 and Workbench 231, pass on 67. | owner request, visual pass |
| 2026-11-23 | T31, T44, owner choice D, visual pass V8, V9, V11 | Document tab D, the flat find bar, the breadcrumb icons and the colour map of preview.67 (owner choice D.) Tab: the keys of `EditorAvalonDockResourceKeys` are set in the bridge with palette tokens: accent thickness 2, accent `Color_Text_Info` (the one blue with 3:1 against the tab strip on all four palettes; the highlight colour of Black fails that), the accent of a group that is not active `Color_Selection_LostFocus` (dimmed on purpose, so it is not held to 3:1), a 6 px inset of the strip. The selected tab takes the surface of the editor it shows: preview.67 deliberately maps no `tab.*`, so `EditorTabSurface` writes the two selected colours from `EditorSurfaceBackground` and `EditorSurfaceForeground` after the theme was applied (a `ResourceLease` that puts the previous values back, counting only the keys of the dictionary itself because `Contains` also finds merged keys); the bridge values (`Color_Background_TextControl`, `Color_Text`) are the fallback while no theme is on. Text contrast of the document tab (TextContrastTests, 4.5:1): selected 6.64 / 15.31 / 21.00 / 21.00 on Dark / Black / Light / Classic. Find bar: the focused input border, the border of a checked toggle and the focused button border map to `Color_Highlight`, the checked background stays the translucent selection and the border at rest stays transparent; the visual pass 9 workaround is no longer needed (the tint stayed, now by design). Breadcrumb icons: `ScriptEditorServices.BreadcrumbIconFor` feeds `BreadcrumbBar.IconFactory` from the icons of visual pass 5. K1 of the review of preview.67 (the colour map writes the package default for every popup, breadcrumb-menu and Markdown key that the theme file does not name, application wide, which turned a hover light on a dark palette with a light editor theme): `PalettePopupColors` writes the palette mapping of those keys again after the map (`NickelonyThemeBridge.CreatePopupMapping`, a fresh copy because the brushes read palette tokens), part of the same lease, until preview.68 writes only the keys that a theme names; test with the light default theme on the Dark palette. K3: the chevron of a tree row is 11 (the row font of DarkUI) instead of the new default 14. K2 (a breadcrumb segment with an icon loses its automation name): no test of the studio reads that name; noted for preview.68. The bridge mappings that the map now covers are kept on purpose, because the palette is the source of truth for the chrome of a popup. Audit rows 3, 19, 20, 21 and 15 to 18 (the parts that were upstream): done with 67; 2, 10, 38 are fixed upstream in 67 and show in the probe. | owner request, visual pass |

## 4. UI proposal

Same chrome as today and as Tomb Editor's WPF build (T8-T12, T19): menu, toolbar, DarkUI AvalonDock panes,
DarkUI status bar. The mockup linked at the top (revision 5) shows the "Default" layout (interactive), the
"Classic" layout, the options window (v2, with v1 kept for comparison) and an annotated view of today; the
revision 6 Script Catalog in T18 overrides its catalog pane.
Visual changes are polish and consistency; the novelty is in behaviour.

- Menu: same structure as WinForms (File, Edit, Document, Options, View, Help; see the parity inventory),
  plus a Build menu and View > Layout; items, access keys and shortcut text come from the command catalog.
- Toolbar: stays, on by default (T8). Back / Forward first (T14), then the WinForms groups (file, undo/redo,
  clipboard, find, comment, bookmarks, reference, build; T24), DarkUI `ToolBar`
  style, icons from the
  existing studio resources or `TombLib.Icons`. A compact "Go to file or command" box at the right end opens
  the palette (Ctrl+P files, Ctrl+Shift+P commands). No engine or target picker (T12).
- Navigation history (T14): back and forward through caret locations with CodeKit
  `Nickelony.CodeKit.Editor.Navigation.NavigationHistory`. Entries are recorded on jumps (go to definition,
  Outline, Problems, search results, references, reference lookups, file open, large caret moves) and
  span documents (going back reopens or activates the file). Alt+Left / Alt+Right, mouse back/forward buttons,
  toolbar and Edit menu, all from one pair of commands whose enabled state follows the history.
- Docking: Tomb Editor's `DarkUIDockTheme` look (T9). Layouts "Default" and "Classic" (T15). No extra sidebar
  or activity rail. Panes can be moved, floated and auto-hidden; layout is saved per project.
- File Explorer: icon toolbar (New File, New Folder, Refresh, Collapse All, Reveal Active File, Show All
  Files, Open Containing Folder; T29) above the filter, file and folder icons, inline rename (F2), drag and
  drop, cut/copy/paste, undo for file operations, problem count badges on files, required files marked and
  confirmed before rename or delete (T33).
- Outline (T21): WinForms content and grouping, filter, click or Enter navigates.
- Editor: tabs with modified marker, breadcrumbs bar (file > section > command), inline find and replace bar
  at the top right of the editor (no floating window), folding chevrons, change markers in the gutter, hover
  cards with argument syntax and an "Open in Script Catalog" link.
- Reference split (T18): descriptions open in a reference group beside the code (right by default), never
  over it; plain text with preserved line breaks; reused for each lookup; closes with its last tab.
- Script Catalog (T18): one component in every dock shape: category ComboBox and search, then one DataGrid
  with the WinForms headers and short values only; a narrow pane hides low-priority columns and the selected
  row shows them underneath; long text and descriptions in the reference split beside the code; Ctrl+C copies
  the current cell, context menu copies any column; "Open as table" for big tables.
- Problems (T20): severity toggles with counts, scope, source, search, sort and group; Enter or double-click
  navigates. One list for every language, NG_Scripter.NET, the Lua server and the builders.
- Compiler Output: build log with clickable locations. Find in Files: search, replace and include globs above
  the grouped results, in one pane.
- Status bar (DarkUI `StatusBar`), three zones: left - Row/Column, Selected, error and warning counts (click
  opens filtered Problems); centre - the argument hint box (T10); right - last build state ("Built on save
  0.06 s ago"), language server state when relevant, encoding (click: Reopen or Save with encoding, T47a),
  Zoom with a labelled Reset button.
- Build on save (T13): when enabled (default on after the phase 10 NG_Scripter.NET parity sign-off), TRNG
  projects rebuild in-process on every save; the result goes to Problems and Compiler Output without
  stealing focus. F9 still builds on demand.
- Options (T16): Tomb Editor's Options look (sidebar page list, GroupBoxes, DarkUI controls, Reset page to
  defaults, Apply / OK / Cancel), streamlined with a search box, section headers (Editor, Languages,
  Workbench), live preview per language, a Keyboard shortcuts page (list, Press keys box, Assign / Remove /
  Reset, scope-aware conflict note) and an Agent bridge page.
  Designed from scratch to current best practice, with no compatibility with the old settings files (T30):
  every page, the search, the modified markers and the resets are generated from declared settings (T43).
- Keyboard: every command reachable from the palette; shortcuts work from any pane; menu shortcut text comes
  from the binding service; string-table shortcuts are scoped to the string table.
- Do not invent a new look (T11). Use DarkUI.WPF controls and styles as Tomb Editor does. Where a Nickelony
  control is used (palette, tree, find bar, completion popup), the theme bridge maps it to DarkUI tokens.
- Polish rules: DarkUI tokens only (no literal colours, sizes or margins in views), one shared search box
  style, empty states for every pane, virtualization on every list and tree, `CenterOwner` for dialogs,
  `InputGestureText` from the binding service, access keys on menus.

## 5. Phases

Each phase ends with: solution builds (Debug and Release x64), all tests pass (the current WPF studio's
tests only while they still exist and are not ignored, T23), the app starts (and, before the end of phase
5, still opens a project in the current WPF studio, T23), and the
checkboxes of that phase are ticked in the same commit. Each phase also lists its own exit criteria
("Exit:") where the generic gate is not enough. Commit per logical step; do not mix phases in one commit. Model guidance for delegated work: Sonnet for most implementation steps, Opus for phases 3, 5 and 6
design steps, Haiku for mechanical moves and renames.

### Phase 0 - Groundwork and spikes

- [x] Settle the uncommitted working-tree changes with the owner (see section 0), including the
      `DispatcherTaskWaiter` stopgap; commit the three planning documents, the staged
      `TombLib/TombLib.Scripting.Wpf/Themes/` folder and `ExternalResources.md` (section 0.1).
- [x] D12 decided by the owner (2026-11-20): option B with B-keep, recorded as T23. D7, D10 and D11 decided
      the same day (T13, T24).
- [x] Confirm with the owner that the long-lived branch (T23) is the current branch
      `Nickelony/Toolkit-preview.50`, or create the branch the owner names, before any phase 1 work. Confirm
      the defaults of D3, D4, D6 (and the T16 options-shell home) and D8; ask for D9. Record the answers in
      the decision log.
- [x] Set up the side-by-side WinForms worktree (section 0.1) and build it once.
- [x] Record a baseline: build both configurations, run all test projects, note counts and failures here.
      Baseline (2026-11-22, commit `7e4ac4fe9`, SDK 10.0.402, `dotnet restore` then `dotnet build "Tomb Editor.sln"
      -p:Platform=x64 --no-restore`): Debug 0 errors, 584 warnings; Release 0 errors, 584 warnings. Tests (Debug
      x64, `dotnet test <csproj> -p:Platform=x64 --no-build`): `Tests/TombLib.Tests` 1013 passed, 0 failed, 0
      skipped; `Tests/TombEditor.Tests` 424 passed, 0 failed, 0 skipped; `WadTool.Tests` 7 passed;
      `SoundTool.Tests` 13 passed. Total 1457 passed, no failures, no hangs. Not run: `Tests/TombLib.Scripting.Tests`
      (empty shell, not in the solution).
- [x] Versions (T39): replace the per-package `Nickelony*Version` properties in `Directory.Build.props` with
      one `NickelonyVersion` property and update every existing `PackageReference`. Packages this plan adds
      (all with `Version="$(NickelonyVersion)"`): `Toolkit.Commands`, `Commands.Surface`,
      `Commands.Surface.Wpf`, `Commands.Mcp`, `QuickPick`, `QuickPick.Wpf`, `QuickPick.Commands`,
      `QuickPick.Files`, `Settings`, `Settings.KeyBindings`, `Settings.QuickPick`, `TreeList`, `TreeList.Wpf`,
      `TreeList.Files`, `FileOperations`, `FileSearch`, `TextSearch`, `FileEnumeration`, `FuzzyMatching`,
      `DragAndDrop`, `DragAndDrop.Wpf`, `Tasks`, `Undo`, `Undo.Commands`, `Operations`, `MessageBox.Wpf`,
      `WorkspaceState`, `CodeKit.Documents.Views.Wpf`, `Documents.Views.Docking`,
      `Documents.Views.Docking.AvalonDock.Wpf`, `Documents.Views.FileOperations`, `CodeKit.Editor.Tasks`,
      `CodeKit.Editor.Commands`, `CodeKit.Themes`, `CodeKit.Text`, `CodeKit.TextMate` (D2),
      `Toolkit.FileWatching`, `Toolkit.AsyncCoordination`, `Toolkit.Windowing.Operations`, `Commands.Mcp.Lua`
      (only if used); `KeyBindings` and `KeyBindings.Wpf` are already referenced. D1 is decided (a): one
      `AvalonDockVersion` property (5.0.2) serves `Dirkster.AvalonDock`, `Dirkster.AvalonDock.Serializer.Xml`
      and `Dirkster.AvalonDock.Themes.VS2013`. NG_Scripter.NET needs no version property (project reference,
      T13). Bump the Nickelony preview version whenever a package is re-packed (the NuGet cache serves stale
      same-version packages).
      Done (2026-11-22): `Directory.Build.props` has one `NickelonyVersion` property (`1.0.0-preview.51`, now
      preview.56; the 15 per-package properties are gone) and all 9 projects that referenced Nickelony packages
      (`TombLib.Scripting.ClassicScript`, `.GameFlowScript`, `.Lua`, `.TRX`, `.UI`, `TombIDE.ScriptingStudio`,
      `Tests/TombLib.Tests`, `Tests/TombEditor.Tests`, `Tests/TombLib.Scripting.Tests`) use
      `Version="$(NickelonyVersion)"`. The repo has no central package management (no
      `Directory.Packages.props`), so the packages this plan adds are not declared yet; each phase adds its
      `PackageReference` with `Version="$(NickelonyVersion)"` to the project that first uses it. Every package
      in the list above (and `KeyBindings(.Wpf)`) exists as `1.0.0-preview.51` (now preview.56) in
      `../LanguageServer/artifacts/packages`; none is missing. Debug and Release x64 build with 0 errors, all
      tests still pass (1457).
      Done (2026-11-22, after D1): `Directory.Build.props` also has `AvalonDockVersion` (5.0.2), used for the
      three `Dirkster.AvalonDock*` references in `DarkUI.WPF.csproj` and the two in
      `TombIDE.ScriptingStudio.csproj`; no 5.0.2 literal is left in any csproj. Debug x64 builds with 0
      errors and all tests pass (1013 / 424 / 7 / 13).
- [x] Spike D1: branch, upgrade `Dirkster.AvalonDock` to 5.x in DarkUI.WPF, port `DarkUIDockTheme`, run the
      Tomb Editor docking rows of `WPF-PARITY-TEST-PLAN.md` (including TE-M14), and a start-up and theme smoke
      test of WadTool and SoundTool (they do not dock but load DarkUI.WPF themes). Test whether 5.x reads 4.x
      layout XML. Record effort and result; decide D1.
- [x] Execute D1. If (a): upgrade `Dirkster.AvalonDock` and `.Themes.VS2013` and add `.Serializer.Xml` 5.x in
      DarkUI.WPF and, while it still exists (T23), the current WPF studio (`TombIDE.ScriptingStudio.csproj`
      has a direct 4.74.1 reference); port
      `DarkUIDockTheme` (`DarkUI/DarkUI.WPF/AvalonDock/DarkUIDockTheme.cs` +
      `Styles/AvalonDock/Theme.xaml`) and `DarkUI/DarkUI.WPF/ClassicRoomEdit/ClassicColors.xaml` (merges VS2013
      theme resources); move `XmlLayoutSerializer` callers (`TombEditor/MainWindow.xaml.cs`,
      `ScriptingStudio/Shell/StudioAvalonDockHostView.xaml.cs`) to `AvalonDock.Serializer.Xml`; port Tomb
      Editor `NamedLayout` and old-studio layout restore, or migrate / reset 4.x XML; rerun TE-M14 and start
      WadTool and SoundTool in every theme. If (b): record the host-presenter design for phase 5.
      Result (2026-11-22, D1 = a, commit `514ba9a1d`): `Dirkster.AvalonDock`, `.Themes.VS2013` and
      `.Serializer.Xml` 5.0.2 (newest stable 5.x; matches the CodeKit adapter's `[5.0.2, 6.0.0)` nuspec range).
      Small: four files. Only the serializer namespaces moved (`AvalonDock.Core`, `AvalonDock.Serializer.Xml`);
      `DarkUIDockTheme`, `Theme.xaml` and `ClassicColors.xaml` need no port (the 92 VS2013 resource keys are
      identical in 5.0.2). 5.x reads 4.x layout XML through its legacy path and 4.x reads 5.x output, so no
      migration or reset. Debug and Release x64 build, 1457 tests pass; Tomb Editor screenshots are
      pixel-identical to 4.x in Dark, Black, Light and WinRoomEdit, including float, hide, pin, re-show and
      persistence across restart; WadTool, SoundTool and TombIDE start cleanly (Dark only;
      the other themes are in the owner pass below).
- [x] Owner manual pass after D1 (not automatable): drag-to-dock with the overlay targets, tab reorder and
      drag between panes, auto-hide flyouts, re-docking a floating window (double-click on its caption did
      nothing in 4.x either), Window > Layouts save / switch / reset, Window menu check states and Alt+T,
      floating panels on a second monitor and at 125 / 150 / 200 % DPI, hotkeys while a floating panel has
      focus, TE-M13 docking, floating toolbox positions on restart, the old studio's dock in a live project,
      WadTool and SoundTool in other themes.
      Done by the owner on 2026-11-22 (checklist and results: `../tomb-gate4-work/DOCKING-CHECKLIST.md`; WadTool and
      SoundTool do not dock and have no theme switch, they opened in the default theme). Passed: drag-to-dock, edge
      and centre targets, tab reorder and moves, auto-hide, floating and re-docking, Window menu ticks and Alt+T,
      layouts save / switch / default / delete, TE-M13, toolbox positions on restart, crisp Tomb Editor across
      monitors. Failed or partial, fixed in the item below: keyboard in floating windows (TombIDE and Tomb
      Editor), a floating window lost on restore, pane and flyout sizes, the auto-hide side tab style.
- [x] D1 pass follow-ups (owner pass 2026-11-22; phases 4 and 5 do not wait for them):
      - [x] TombIDE (current studio): no keystroke reaches a floating pane or document (editor, Find & Replace).
        Call `ElementHost.EnableModelessKeyboardInterop` for every AvalonDock floating window (mechanical T23
        fix; the new studio does it through `WorkbenchKeyRouter.AttachFloatingWindows`, one mechanism, section 7). Done: `StudioAvalonDockHostView`
        calls it through `DockFloatingWindows.Observe` (DarkUI.WPF), which also reports windows that a restored layout
        brings back (AvalonDock 5.0.2 raises `LayoutFloatingWindowControlCreated` only for a window the user drags out).
        Checked in the real TombIDE: typed text reaches a floating document and the search box of a restored floating pane.
      - [x] Tomb Editor: a focused floating toolbox keeps every key; typing in its fields works but no editor
        shortcut (Q/A, W/S, Alt+T, Ctrl+Z) reaches the editor. Unhandled key gestures of floating dock windows go
        to the main window's hotkey dispatch; text input in the toolbox keeps priority. Done: the cause was the
        `IsActive` gate of `MainWindow.HandleHotkey`; an active floating window of either docking manager now passes
        it, and the text-input check (`FocusedControlSupportsTextInput`) is unchanged. Checked: Alt+T from a focused
        floating Lighting toolbox toggles the Texturing panel.
      - [x] Floating window lost on restore (TombIDE File Explorer saved at 2926, 363, 265 x 1296 on a three-monitor,
        mixed-scale desktop; TombIDE also opened on another monitor): a restored floating window that does not
        intersect a monitor's work area moves onto the nearest one, in Tomb Editor and the studio; showing a pane
        whose floating window is off-screen brings it back. Done: `FloatingWindowRescuer` + pure
        `FloatingWindowPlacement` (DarkUI.WPF, unit-tested); both apps attach it, and re-run it when a pane is shown.
        Checked: windows saved at 7000, -3000 (TombIDE) and 9000, -4000 (Tomb Editor) came back on the nearest
        monitor. The main TombIDE window opening on another monitor is not part of this fix (WinForms form bounds).
      - [x] Sizes: TombIDE's default layout opens every side and bottom pane at its minimum size (nothing readable);
        auto-hide flyouts open too narrow and ignore the pane's minimum width (TombIDE and Tomb Editor). Done: the
        region sizes of `DefaultLayouts` sat on panes that AvalonDock collapses out of their groups, so the groups now
        carry them (250 wide sides, 200 / 220 high bottom); `StudioDockPane.MinimumSize`, `AutoHideWidth` / `Height`
        and `AutoHideMin*` per pane (`DockFlyoutSizing`), reapplied after a restore; Tomb Editor sizes flyouts from
        what each pane asked for while docked (at least 286 x 226).
      - [x] Auto-hide side tabs draw a black label on grey: restyle them in the DarkUI dock theme for every palette.
        Done in `Styles/AvalonDock/Theme.xaml` (own `DarkUIAutoHideTab*` brushes, default / hover / active).
      Owner re-checks the five points after the fix, and (phase 4 review #15, not ticked) the Tomb Editor four-theme check of the
      theme work: Tomb Editor with `UI_WpfTheme` Black, Light and Classic (menus, toolbars, numeric spinners, the dock buttons, the
      auto-hide side tabs and their flyouts), because phase 4 changed the Classic hover, the keyed button styles and the auto-hide side tab
      template on every palette, and only Dark was started with the real tools.
- [x] Old-studio project-open smoke test at HEAD (section 5 gate; review B1). Done 2026-11-22 at `a0c3013ae` (Debug
      x64, AvalonDock 5.0.2, preview.54). Setup: one TRNG and one TEN project were built in a scratch folder from the
      presets (`TRNG.zip` plus `TR4-TRNG Shared Files.zip`, `TEN.zip`, the launcher and a legacy `.trproj`, as the
      new-project wizard does) and opened with `TombIDE.exe <project>.trproj`; the Script tab was selected with one
      synthetic click after checking that the foreground window belonged to the TombIDE process; the Debug build
      output got a temporary `NLog.config`, because TombIDE writes no log file of its own (T42) and the studio and
      the Nickelony `ILogger` bridge log through NLog; the changed `Configs` files were backed up and restored.
      Result: TRNG opens, the studio loads in under 6 s, `Script.txt` opens as the main script, no dialog, the log
      holds only 13 warnings about editor configuration files that do not exist yet (defaults are used). Layout
      restore: the saved dock XML was edited between runs (bottom pane height 25 to 180); the next start showed 180
      and saved it again, so `XmlLayoutSerializer.Deserialize` with the serialization callback ran and not the
      silent default-layout fallback of `RestoreLayout`. TEN: the layout that 4.x wrote on 2026-11-20 (File Explorer
      and Document Outline tabbed, 424 wide; Lua Diagnostics at the bottom) restored under 5.0.2 and was saved back
      in 5.x form; LuaLS started, its diagnostics reached the pane, and no `lua-language-server.exe` was left after
      closing. Finding: closing the TEN project showed an unhandled exception dialog
      (`InvalidOperationException`, `ReferenceInfoView.ClosePermanently` calling `Window.Close` on a pool thread:
      `ScriptingStudioShell.StopCoreAsync` continues off the UI thread after the asynchronous Lua shutdown and then
      disposes the shell scope). That code was not touched in phase 0 (last changed before `3da400f81`), so it is
      older than D1 and the preview bumps; it was not run on the pre-phase-0 commit to prove it. Fixed as a T23
      mechanical fix: `ReferenceInfoView` and `FindAndReplaceView.ClosePermanently` marshal to their dispatcher.
      Rerun: TEN closes with exit code 0, no dialog, no leftover process. Not covered here (owner pass above): real
      mouse drags, layout save / switch / reset, other themes, DPI, TR4 and GameFlow projects. Screenshots and the
      logs are scratch only (not committed).
- [x] Spike: host `EditorAvalonDockPresenter` with two documents and two `DockedPanel`s in a throwaway WPF
      window inside the TombIDE process (ElementHost), with `DarkUIDockTheme`. Confirm it looks the same as
      Tomb Editor's docking (T9; compare screenshots side by side), and that floating windows, keyboard focus
      and layout capture/restore work through the ElementHost boundary.
      Result (2026-11-22, worktree branch `spike/ui-presenter-theme`, `bc29c51f4`): hosted the same way as
      `RootShellHost : ElementHost`. Works: Tomb Editor's look (captions, pin and close buttons, bottom tool
      tabs; document tabs about 4 px taller and the selected tab stays blue without focus), floating windows
      owned by the ElementHost HWND with re-dock, typing and command keys (Ctrl+Tab, Ctrl+F4, F5, Alt+F) in
      docked editors, layout capture and restore through `DockingLayoutStore` (groups, floating areas, tabs
      and hidden panels round-trip; a restore recreates tabs). Needs host code until upstream fixes land:
      `AttachWindow` must call `ElementHost.EnableModelessKeyboardInterop(window)` or a floating window gets
      no typed text (a WinForms loop does not pump WPF modeless windows); closing a floating window leaves an
      empty visible `LayoutDocumentFloatingWindowControl` (also in a plain WPF host; the host closes windows
      whose model has no documents); after a floating window closes, keyboard focus lands on the ElementHost
      root, so the host focuses the active editor; on shutdown `Dock.Dispose()` then
      `Root.DockAllFloatingWindows()`. Upstream (CodeKit, owner owns it): close the emptied floating window,
      restore focus to the active document, document the ElementHost interop call (or a hooks option), a
      library `Arrange(state)` that applies a saved `EditorLayoutState` without recreating tabs (today the
      sample-internal `SampleLayoutArranger`), a public `QuickPickRowModel` constructor. Not verified: real
      mouse drag and X click (another window covered the form), DPI above 100 % (TombIDE's manifest is
      DPI-unaware, so docks are bitmap-scaled, unlike Tomb Editor), QuickPick popup inside the ElementHost.
      Update (2026-11-22, preview.54): the upstream items are fixed. The ghost floating window is gone (CodeKit
      `168b9df34`), so the host no longer closes emptied floating windows. Focus returns to the active document
      (`5df40a22e`) through the new hook `EditorAvalonDockPresenterHooks.FocusTargetOf`: TombIDE sets it to the
      active editor's text area, and the host does not restore focus itself. The ElementHost keyboard interop stays
      a host duty (documented upstream, `68f6b499b`): `AttachWindow` calls
      `ElementHost.EnableModelessKeyboardInterop(window)` for each floating window. `EditorLayout.Arrange(
      EditorLayoutState)` (`cb0b2a079`) applies a saved layout without recreating tabs and replaces the sample
      arranger; `QuickPickRowModel` has a public constructor (`7ca09f425`). Not re-run in the ElementHost: the spike
      worktree `tomb-gate4-ui` still pins preview.51, and upstream tests the focus return only in plain WPF
      (`RestoreFocus` uses `Keyboard.Focus` on a delayed dispatcher call). Verify in phase 5, inside the
      ElementHost: the `FocusTargetOf` focus return, the ghost floating window cleanup, `EditorLayout.Arrange`,
      and the shutdown order (`Dock.Dispose()` then `Root.DockAllFloatingWindows()`). The spike logs also show
      that AvalonDock sets the Win32 owner of floating windows itself, so the host sets no owner.
      Update (2026-11-23, phase 4 review #3): the one mechanism for the interop and the key routing of floating windows is
      `WorkbenchKeyRouter.AttachFloatingWindows` over `DockFloatingWindows`, which also sees restored windows; the presenter's `AttachWindow`
      hook (which preview.62 also calls for restored windows) is left unset for those duties.
- [x] NG_Scripter.NET project reference (T13, D7 = b): add a `ProjectReference` from
      `TombLib.Scripting.ClassicScript` to `../NG_Scripter.NET/TRNGScriptCompiler/TRNGScriptCompiler.csproj`
      (and add the project to `Tomb Editor.sln` in a solution folder if the IDE needs it). Confirm it builds
      inside `Tomb Editor.sln` with tomb-gate4's SDK, both from `dotnet build` and from the MSBuild command in
      0.1. Check that NG_Scripter.NET's own `Directory.Build.props` / `.targets`, analyzers (Stanza),
      `global.json` (SDK 10.0.100), `LangVersion` 12, `net8.0;net10.0` multi-targeting and warnings-as-errors
      do not break or change the tomb-gate4 build (they apply to its project only when MSBuild imports them
      from its own folder; verify). Confirm `scripter_constants.txt` is copied next to `TombIDE.exe`. Record
      the NG_Scripter.NET commit the branch was verified against (pin by commit) and document in 0.1 that a
      sibling `../NG_Scripter.NET` checkout next to `../LanguageServer` is required. Do not change
      NG_Scripter.NET behaviour; any API addition goes upstream as its own change.
      Done (2026-11-22): the `ProjectReference` is in `TombLib.Scripting.ClassicScript.csproj`. Findings: (1)
      `LangVersion` 12, `Nullable`, `ImplicitUsings`, `TreatWarningsAsErrors`, `AnalysisMode`, the
      `net8.0;net10.0` multi-targeting and `GenerateDocumentationFile` apply to its project only; a `net8.0-windows`
      consumer builds the `net8.0` output (the `net10.0` targeting pack is needed only for restore, SDK 10.0.402
      has it); `global.json` is read only by `dotnet` runs started inside its folder, so it does not affect the
      tomb-gate4 SDK choice. (2) The Stanza analyzers did break the build: NG_Scripter.NET adds
      `..\Stanza` analyzers (ZA rules, pinned as errors in its `.editorconfig`) when that checkout exists, and the
      current `../Stanza` (HEAD `46c4653a`) reports 49 ZA errors against NG_Scripter.NET at `cfd92f0`, in the
      NG_Scripter.NET repository's own standalone `dotnet build` too (the two checkouts have drifted apart). A
      temporary `Directory.Build.rsp` switched them off; it is removed again because the drift was fixed
      upstream (NG_Scripter.NET `96dac79`: two retired `.editorconfig` keys renamed and blank lines added by
      Stanza's own code fixes, no behaviour change, its tests and `Run-Parity.ps1` pass), and tomb-gate4 builds
      with 0 errors without it. (3)
      `scripter_constants.txt` is copied to `Build (x64)\net8.0-windows\` and `BuildRelease (x64)\net8.0-windows\`
      next to `TombIDE.exe`, together with `TRNGScriptCompiler.dll` and its xml; `TombIDE.deps.json` lists it.
      (4) `Tomb Editor.sln` is not changed: the project builds through the reference (Debug and Release x64
      with `dotnet build`, and the 0.1 MSBuild Rebuild command), 0 errors, all tests pass (1457).
      Adding it to the solution would need a Platform mapping and builds it twice; do it only if the IDE needs
      it. Pinned: NG_Scripter.NET `develop` at `96dac79` (now `87587f8`, section 0.1; first verified at
      `cfd92f0`, "Codebase refactor"). Its working tree had two staged, uncommitted changes
      (`LanguageParserTests.cs`, `docs/differences/language-files.md`) that do not touch the library sources;
      they were not changed here.
- [x] Spike T13: run `CompilationHost.GetDiagnosticsAsync` and `TRNGCompiler.Compile` on two real TRNG
      projects (one large); record timings; compare outputs with NGC.exe using NG_Scripter.NET's own parity
      method (`Run-Parity.ps1`, `docs/TESTING.md`; set `TRNGCompilerOptions.DeterministicSeed`, because the
      security-block padding is random otherwise), not a raw byte diff; note any divergence against
      `docs/PARITY-DECISIONS.md`. Extended by T48: also measure a cached project environment (the constants file
      parse cost on its own, which the compiler repeats on every run: 80-105 ms per run in the synthetic probe,
      about 5 ms more per 1,000 lines; superseded, see the result: that cost was path casing resolution) and
      record the first-stopping-error behaviour of `ScriptParser` (VB6
      behaviour, it must not change for the compiler), so the language service knows what it must tolerate.
      Result (2026-11-22; NG_Scripter.NET `96dac79`; no real owner projects yet, so the TRNG preset, the
      seeded `Fixtures/Workspace` corpus and a generated 8,358-line project with 100 levels, includes, three
      Windows-1252 languages and plugin scripts): warm `GetDiagnosticsAsync` 5 / 6 / 29 ms median (p95 15 / 17
      / 43), `Compile` 11 / 10 / 28 ms; first call in a process 90-127 ms (JIT). NG_Center takes 2.4-6.4 s and
      57 s on the large project. One-character re-analysis of an unsaved buffer (`dirtyFiles`) 4 / 32 ms;
      cancellation returns 1-5 ms after the next request. The earlier 80-105 ms was `PathResolver` listing every
      ancestor folder (linear in their entry count; 16 listings per run under `%TEMP%`), fixed upstream; a
      cached environment would save only 4-8 ms. Parity: byte-identical to `NG_Center.exe` outside the random
      security-block padding on all three projects (language files too, accents included), `Run-Parity.ps1`
      51/51 on net8.0 and net10.0. Stopping errors (parse stage: unknown command, bad `#INCLUDE`, text before
      the first section) return exactly one diagnostic and hide every other error, hint and warning in every file;
      later-stage errors are collected across files. Some diagnostics have column and length 0 (map to the whole
      line) or no line or file. Consequences: diagnostics debounce 200 ms with the previous run cancelled and
      one warm-up analysis on project open; build on save with NG_Scripter.NET is instant enough; overlay text
      is decoded as Windows-1252 (Latin-1 breaks accented lookups); never point `ConstantsFilePath` at the
      stale copy in `TIDE/NGC` (45 lines older; VB6 reads an embedded resource). Stage A of T48 needs from
      NG_Scripter.NET: a public tolerant per-document parse that does not stop at the first error (spans,
      sections, defines, include graph, `Plugin=` lines), the environment as cached public read-only data, an
      "analysis stopped here" flag with stable diagnostic codes, and per-buffer analysis of language and include
      files. Compiler output bytes and stopping behaviour stay unchanged. These consequences are carried into the
      phase 2 items for `NgScripterDiagnosticsSource`, the options builder and the analysis adapters; the stage A
      needs are met in the language-service layer, not by changing the compiler.
- [x] Ask the owner D14 (T48): which directives the DOS `script.exe` (TR4) accepts and its line and argument
      rules, for the TR4 dialect checks of stage B. Record the answer in the log. Answer: old commands only;
      keep TR4 minimal (D14).
- [x] Encodings (T47a): check which encoding NG_Scripter.NET reads for `script.txt`, includes and language
      files, and which one the WinForms studio saved them in (the ClassicScript compilers use Windows-1252:
      `TombLib.Scripting.ClassicScript/Compilers/CompilerFileCopy.cs:20`, `NGCompiler.cs:151`), on files with
      accented letters; the same for GameFlow. Decide the format of new ClassicScript and GameFlow files (code
      page, byte-order mark, line terminators) and record it in the log. The current WPF studio decodes
      everything as UTF-8 and writes new files as UTF-8 without a BOM
      (`EditorDocumentController.Workspace.cs:299-300`); that is not the answer.
      Owner decision (2026-11-22): new ClassicScript and GameFlow files are Windows-1252, no BOM, CRLF; the
      NG_Center and TR4 copy steps decode each file with its detected encoding and keep writing Windows-1252;
      the BOM is removed from the TR4 and TRNG preset `Script.txt`. Windows-1252 is a hard requirement of the
      TRNG game (and TR4): compiled strings in any other encoding are not understood and may crash it, so
      nothing may ever write UTF-8 into compiled output. Consequences: the copy steps encode strictly and fail
      the build with file, line and character for any character Windows-1252 lacks (never `?`); in ClassicScript
      files such a character is an error diagnostic (NG_Scripter.NET reports it already, PD-30); saving one into
      a Windows-1252 file asks first and names the game requirement: Cancel (default) or keep the text by saving
      as UTF-8 with BOM, which the build then rejects until the character is removed.
      Finding (2026-11-22, agent).
      NG_Scripter.NET (`Kernel/Infrastructure/TextFileUtilities.cs`, `Kernel/Text/Vb6Ansi.cs`,
      `docs/differences/text-and-its-encoding.md`, PD-27, PD-30, PD-43, PD-44): every text input (`script.txt`,
      includes, language files, constants, plugin scripts, `Objects.h`, `@file` texts) is read as Windows-1252
      byte by byte, unless it starts with a Unicode byte-order mark (UTF-8, UTF-16, UTF-32), which it honours but
      reports as a warning on every analysis. A UTF-8 file without a mark that holds non-ASCII characters is read
      as Windows-1252 (each accented letter becomes two wrong characters) with a warning that names the fix. Output is always Windows-1252
      (`Script.dat`, language `.dat`), so a character Windows-1252 lacks is an error (PD-30). CRLF, LF and CR all end
      a line (PD-43, PD-44: robustness; VB6 `Line Input` ends a line at CR only, so a bare LF is a line ending
      for NG_Scripter.NET but not for NG_Center). The WinForms studio on `origin/develop` (checked with the
      AvalonEdit 6.1 DLL it ships, run in a scratch program on the same bytes): the editors (`TextEditorBase`) call
      AvalonEdit `Load`/`Save` with no encoding set, which decodes as UTF-8 (BOM detected), so a Windows-1252
      file with accented letters opens as U+FFFD and saves back as `EF BF BD`, destroying the letters (`61 0D 0A 43
      61 66 E9` in, `... 43 61 66 EF BF BD` out); a UTF-8 file round-trips byte-identical and keeps its BOM or lack
      of one; line endings are preserved. The ClassicScript string editor (`StringEditor.Load/Save`) uses
      `File.ReadAllLines`/`File.WriteAllText`: the same corruption for Windows-1252, and it strips a BOM. The
      NG_Center and TR4 compile steps (`NGCompiler.cs`, `TR4Compiler.cs`) copy `.txt` files with
      `File.ReadAllText` (UTF-8 with BOM detection) and write them as Windows-1252, so WinForms projects with
      accents work only when the files are UTF-8, and a Windows-1252 file loses its accents (`?`) in that copy.
      The GameFlow compilers (`gameflow.exe`, `TRGameFlow.exe`) get the files with `File.Copy` (bytes
      unchanged), so they read whatever is on disk as native ANSI; their sources are not available, so their
      tolerance for a BOM and for bare LF is not verified. Shipped templates (`TIDE/Templates/Presets/*.zip`):
      all text files are CRLF and pure ASCII; only `TR4` and `TRNG` `Script.txt` carry a UTF-8 BOM
      (so NG_Scripter.NET warns on every project made from the template); the others carry none.
      Recommended format for new ClassicScript (TR4, TRNG) and GameFlow (TR2, TR3) files: Windows-1252, no BOM,
      CRLF. Reasons: it is the native format of every compiler involved (NG_Center and the GameFlow tools read
      raw ANSI; NG_Scripter.NET reads it silently and writes Windows-1252 anyway), it is accepted by all of
      them, and it needs no conversion step. Existing files keep their detected
      format (T47a): strict UTF-8 first, then Windows-1252; a file with a BOM keeps it; an all-ASCII file is saved
      as Windows-1252 without a BOM. A character outside Windows-1252 is handled as the owner decision above says. Consequences to
      record for later phases: (1) the new studio fixes the WinForms corruption of Windows-1252 files by design
      (do not preserve it); (2) a UTF-8 file without a BOM (what the WinForms studio saved) is kept as is but
      NG_Scripter.NET warns about it, so the studio should offer "Save with encoding: Windows-1252" from that
      warning; (3) the NG_Center and TR4 copy steps decode with the detected encoding instead of
      `File.ReadAllText`, or they would turn a Windows-1252 file into `?`: decided above (owner, 2026-11-22),
      phase 2 item "Compile copy encoding"; (4) the BOM is removed from the TR4 and TRNG `Script.txt` presets:
      decided above and done in `389b2a5e6` (only `Script/Script.txt` changed in each zip; the zips were
      recompressed, so they are larger and their entry attributes are dropped, which the wizard's extraction
      does not use); (5) GameFlow BOM and bare LF tolerance should be tested with a real TR2 or TR3 project in
      phase 6.
- [x] Spike: theme bridge proof for QuickPick and TreeList on DarkUI Dark and Light. Evidence: the list of
      Nickelony resource keys mapped to DarkUI `Brush_*` keys, and side-by-side screenshots (scratch only, not
      committed) of each control next to a DarkUI control on both themes.
      Result (2026-11-22, same spike branch; `NickelonyThemeBridge.xaml` / `.cs`): every QuickPick, TreeList,
      MessageBox, FindBar, ChangeReviewPanel and presenter tab key maps to a DarkUI `Color_*` / `Opacity_*`
      token through `SolidColorBrush Color="{DynamicResource Color_X}"`, checked offscreen on Dark, Light,
      Black and Classic. Phase 4 findings: the bridge dictionary is reinstalled on every
      `ThemeManager.ThemeChanged` (a brush merged once is not re-evaluated when palettes swap);
      `Brush_Background_TextControl` differs per palette, so two keys need a code alias; DarkUI's implicit
      `TextBlock` style sets `Foreground` and breaks the inherited selected-row foreground (invisible selected
      text on Classic); Classic lacks `Color_Text_Warning`, `Color_Text_Highlight` and `Opacity_Icon`, and its
      `Color_HoveredHighlight` is transparent; DarkUI has no error, info, muted-text or link colour tokens
      (fixed `#E5484D`, `Color_Highlight` and opacity stand in). The 56 editor-surface keys stay with the
      VS Code theme (T31).
- [x] Spike: localization of Nickelony controls. List the user-visible texts in FindBar, QuickPick,
      MessageBox and the key-binding controls, and decide how `TombLib.WPF` strings reach them without
      `Toolkit.Localization` (T3). Record the decision.
      Result (2026-11-22): no library control references `Toolkit.Localization`; texts come from records with
      English defaults (`QuickPickControllerOptions`, `CommandQuickPickOptions`, `FileQuickPickOptions`,
      `OpenEditorsQuickPickOptions`, `GoToLineQuickPickOptions`, `DocumentSymbolQuickPickOptions`,
      `WorkspaceSymbolQuickPickOptions`, `MessageBoxLabels` through `MessageBoxWindow.DefaultOptions`,
      `MessageBoxPromptOptions`, `TreeListControllerOptions`, `DragOptions`, `HoverPresentationOptions`,
      `KeyDisplayProfile`), from host hooks (`CommandQuickPickHooks.GetTitle` / `GetCategory`,
      `EditorAvalonDockPresenterHooks.ContextMenuOf` / `TitleOf`, document failure `Code`s for host-built
      prompts), or are hard-coded. KeyBindings.Wpf has no controls (the shortcut editor is host-built).
      Decision: one studio-side adapter (`ControlStrings`, a singleton over `ILocalizationService` with
      absolute keys under `~TombIDE.Controls.`, reusing `Common.*` for OK / Cancel / Yes / No) fills those
      records and hooks; it listens to `Localizer.Instance.PropertyChanged` ("Item[]") and raises `Changed`
      so palette providers and explorer options are rebuilt (open message boxes keep their text). About 79
      strings need no upstream change. Hard-coded texts are fixed upstream (owner owns the libraries) with
      labels records in the libraries' own style: U1 `FindBarLabels` + `FindBar.Labels` (part names,
      counter texts, timeout and too-large messages, template words; key hints appended in code), U2
      `QuickPickControllerOptions.HelpModeName`, U3 `ChangeReviewLabels` + `ChangeReviewPanel.Labels`, U4
      `FileOperationMessages` (about 45 templates for `FileNamePolicy`, `FileOperationPlanner`, runner, undo
      entries, file systems and `FileTreePolicy`); about 165 strings in total after them.
      Done upstream in preview.53 (U1-U4): `FindBarLabels` / `FindBar.Labels`, `ChangeReviewLabels` /
      `ChangeReviewPanel.Labels`, `QuickPickControllerOptions.HelpModeName`, `FileOperationMessages` (passed to
      `LocalWritableFileTreeFileSystem`, `FileOperationService`, `FileOperationPlanner` and `FileNamePolicy`) and
      `DocumentFileOperationMessages` (passed to `DocumentWritableFileTreeFileSystem` and
      `DocumentFileOperationParticipant`); the file-operation members gained optional trailing parameters, so
      method-group conversions of `FileNamePolicy.Validate` / `GetUniqueName` to delegates need a lambda. `ControlStrings`
      fills all of them. Test: every key the
      adapter reads resolves to something other than its last segment (the `Localizer` miss fallback). Margin
      and popup automation names stay English unless the studio overrides them. Two limits of the preview.53
      records (review, 2026-11-22): (1) the file-operation messages are fixed at construction
      (`FileOperationService.Messages` is get-only and is copied into the planner, runner, undo entries and file
      systems), so a runtime language switch (`Localizer.LoadLanguage`) means rebuilding those services and
      loses the file-operation undo history; low impact while only English ships, and a `Func` provider is an
      upstream option later; (2) `DocumentWritableFileTreeFileSystem` defaults its `inner` file system to the
      English `LocalWritableFileTreeFileSystem.Instance`, so `ControlStrings` must pass
      `new LocalWritableFileTreeFileSystem(messages)` as `inner`, or the `IOException` text stays English.
- [x] Spike D2: open a 5k-line `script.txt` with a TextMate grammar and with regex rules; measure first paint
      and typing latency; decide D2.
      Result (2026-11-22, D2 decided: TextMate everywhere; worktree branch `spike/d2-highlighting`, commit
      `2517b5e73`, `Spikes/D2HighlightingBench/Results/summary.md` and `summary-trx.md`, not merged). Typing is
      under 1 ms per key (layout done, median) for every pipeline. ClassicScript: regex 31 ms first paint;
      generic TextMate 41 ms to a fully highlighted first paint, with a 20 ms flash of unhighlighted text at the
      top and about 50 ms when the caret is restored deep in the file; the full-list TextMate grammar (every
      command as a rule) takes 0.35 s for the deep restore, so it is not used. TRX JSON5: regex 17 ms, TextMate
      40 ms. Theming is identical for both pipelines (100% character match with vs15, dark_modern and
      light_modern). The flash is hidden by keeping the editor hidden (or on the previous frame) until the first
      viewport is tokenized. Caveat on the typing figure: "under 1 ms per key" is the time to layout done, where
      the typed letters are not yet coloured in the TextMate pipelines (fraction 0.00; regex 1.00); they are
      coloured in the first frame (1.00 and 0.99). Keystroke to final colours, pooled over runs, median / p95 /
      max: no highlighting 0.90 / 1.40 / 3.8, regex 0.96 / 1.55 / 5.3, full-list TextMate 15.9 / 36.3 / 341,
      generic TextMate 15.6 / 36.9 / 4876 ms (the render pass of the generic run peaked at 4879 ms, against
      85 ms without highlighting). The multi-second outlier is one stall in the pooled runs and is not
      explained; phase 3 checks it (see the highlighting item).
- [x] Delete leftover `Tests/TombLib.LanguageServer.Core.Tests` and `Tests/TombLib.LanguageServer.Lua.Tests`
      folders (untracked `bin`/`obj` only; confirm with `git ls-files` first). Done 2026-11-22: `git ls-files`
      listed nothing for either folder, only `bin`/`obj` files existed, nothing referenced them; folders removed.
- [x] Upstream prerequisites (T47g, T44): for each entry of that list, check its state in `../LanguageServer`
      (backlog ids, previews), and decide with the owner: fix it upstream before the phase that needs it, or
      trim the release-1 item named there. Record each answer in the decision log.
- [x] Update the decision log. Done 2026-11-22: every phase 0 decision has a row (D1, D2, D3, D4, D6, D8, D9,
      D14, T3, T9, T13, T23, T47a, T47g, T48, T39) and the closing row names the phase 0 close.

Exit: long-lived branch confirmed (T23), D1 decided and executed, D2 decided, D3/D4/D6/D8 confirmed, baseline
test counts recorded, NG_Scripter.NET builds as a project reference (through the reference; it is not a
solution project, which its item allows), and the old studio opens a project at HEAD (smoke test above).
Met on 2026-11-22. The owner manual docking pass (the unticked item above) stays open: it gates phases 4 and
5, which use the presenter, not phase 1.

### Phase 1 - TombLib.Scripting core and clean layering (no behaviour change)

- [x] Create `TombLib/TombLib.Scripting` (`<TargetFramework>net8.0</TargetFramework>`, no WPF, `Nullable`
      enabled, `EnforceCodeStyleInBuild` true, `GenerateDocumentationFile` true, tabs). Add to the solution;
      update the `TombLib/.editorconfig` comment listing the tab-indented `TombLib.Scripting*` projects.
      Done 2026-11-22: net8.0, in the solution under the TombLib folder, `TombLib/.editorconfig` comments list the
      tab-indented projects. References: `Nickelony.CodeKit.LanguageFeatures` (brings `CodeKit.Text`),
      `Toolkit.FileEnumeration`, `Toolkit.LocalPaths` and `Microsoft.Extensions.Logging.Abstractions` (for the logger
      of `LanguageBindingContext`; added to the Layer A list in 2.1).
- [x] Move the UI-free helpers from `TombLib.Scripting.UI` into it: `Extensions/StringExtensions`,
      `IO/ScriptDirectoryCopier`, the logic of `Editing/StockLevelNameWriter` (as a snapshot -> edit function),
      and any other type in `Extensions/` or `IO/` that references no WPF or AvalonEdit type (list them in
      the commit message). Fix namespaces in callers (`Tests/*`, and the current WPF studio with mechanical
      fixes, T23).
      Done 2026-11-22: moved `StringExtensions` (now `TombLib.Scripting.Extensions`) and `ScriptDirectoryCopier` (now
      `TombLib.Scripting.IO`); they were the only types in `Extensions/` and `IO/`. `StockLevelNameWriter` is now
      `TombLib.Scripting.Editing.StockLevelNameWriter` with the line rule `GetStringSlotReplacement` and the snapshot ->
      edit function `CreateStringSlotEdit` (returns a CodeKit `TextEdit`; tests added). The two language writers keep
      their editor-driven `TryReplaceFirstMatchingLine` call with the line rule, so the editor behaviour is unchanged
      until phase 2 moves them onto `CreateStringSlotEdit`. `ScriptDirectoryCopierTests` moved to
      `Tests/TombLib.Scripting.Tests`. `ClassicScript` and `GameFlowScript` reference `TombLib.Scripting`.
- [x] Shared state-folder exclusion (T46): a small UI-free type in `TombLib.Scripting` (for example
      `ProjectStateFolder`: the folder name `.tide` and "is this path the state folder or under it", compared
      `OrdinalIgnoreCase`), used by every scan listed in T46. Tests:
      `.tide`, `.TIDE\state\tabs.json` and `<root>\.tide` match; `.tidex`, `tide` and a file named `.tide.txt`
      do not.
      Done 2026-11-22, reworked after the phase 1 review: `TombLib.Scripting.State.ProjectStateFolder` (`Name`, `GetPath`,
      `IsName`, `IsExcludedRelativePath(relativePath)` for a path below the project root (rooted input throws) and
      `IsInStateFolder(path, projectRoot)` for an absolute path). There is one rule: any `.tide` segment below the root
      excludes the path, a nested `Scripts\.tide` included, compared `OrdinalIgnoreCase`; the first version had two
      overloads that disagreed on a nested folder and treated a project stored under a folder named `.tide` as all state.
      Only the type exists in this phase: the scans that must use it (explorer, search, quick open, watcher, builders' copy,
      archive) are built or reworked in later phases (phases 2, 5 and 7). Tests cover the cases listed here, nested and
      rooted paths, case variants, other drives and sibling folders, and a project stored under a `.tide` folder.
- [x] Add `ScriptEngineProfile`, `LanguageBinding`, `BuilderBinding`, `CatalogSource` (T17, T33) next to the
      language types below, with unit tests for first-match file resolution over `PathGlobFilter` (T37),
      builder trigger matching, and option validation through a fake language's `ParseOptions`.
      Done 2026-11-22 (namespace `TombLib.Scripting.Profiles`; `ScriptLanguageId` is in `.Languages`). `CatalogSource` is
      `(SourceId, Language?, Options?)` after the phase 1 review (first `(SourceId, DataFolder, Language?)`): the source
      reader id, the language that groups the catalog and the reader-owned options. `ScriptEngineProfileMatcher` adds first-match file resolution over `PathGlobFilter` (T37),
      builder trigger matching and the required-file check; a file in the `.tide` folder belongs to no binding. 17 matcher
      tests plus the option-validation tests through a fake language's `ParseOptions` (in `Tests/TombLib.Scripting.Tests/
      Languages`).
- [x] Add `IScriptLanguage` (with `ParseOptions`, T35), `ScriptLanguageId`, `ScriptLanguageAssets`,
      `ScriptLanguageOptionsResult`, `CustomEditorContribution`, `LanguageBindingContext` (folders, binding,
      typed options, document snapshot source, locator, logger; no engine profile, T35), `ScriptWorkspace`,
      `ILanguageFeatureSet` (`IAsyncDisposable`, with a `LanguageFeatures` record that has one nullable init-only
      provider property per slot of `../LanguageServer/shared/Samples/Language/SampleLanguageFeatures.cs`, not only the
      twelve listed in 2.2; T47b), `IScriptBuilder` (+ request,
      result, output line), `IEngineScriptIntegration` (+ `LevelScriptStatus`, `LevelRegistration`),
      `IScriptResourceLocator` (+ default locator over the current content folders). XML docs on all public
      types. No capabilities flags, comment syntax type or document kind enum (T33).
      Done 2026-11-22. Namespaces: `.Languages` (`IScriptLanguage`, `ScriptLanguageId`, `ScriptLanguageAssets`,
      `ScriptLanguageOptionsResult` and `ScriptLanguageOptionsIssue`, `CustomEditorContribution`, `LanguageBindingContext`,
      `IDocumentSnapshotSource`, `ILanguageFeatureSet`, `LanguageFeatures`, `LanguageFeatureSet`), `.Building` (`IScriptBuilder`, request, result, output line,
      `ScriptProblem`, `ScriptBuildTrigger`), `.Integration` (`IEngineScriptIntegration`, `LevelScriptStatus`,
      `LevelRegistration`), `.Resources` (`IScriptResourceLocator`, default `ScriptResourceLocator` over `Resources`,
      `Configs` and `TIDE` below the program folder, `ScriptResourceFile`) and `ScriptWorkspace` at the root. All
      `LanguageFeatures` slots are `null` by default (init-only record properties; first built as default interface
      members, replaced after the phase 1 review): the 29 slots of
      `SampleLanguageFeatures` plus workspace diagnostics, workspace symbols and the document synchronization target (32),
      and after the review the five server contracts (file operations, workspace folders, will-save, feature refresh and
      color presentations; 37);
      a test checks that one `ILanguageServerFeatureProvider` can serve every slot but request-based diagnostics. See the
      decision log for the shapes that the plan text left open. `ScriptLanguageId` is a sealed record class: there is no usable
      `default` and a missing id is `null` (phase 1 review S6). `ScriptLanguageOptionsResult.Failure` needs at least one
      issue and `Succeeded` carries `[MemberNotNullWhen(true, nameof(Options))]` (S7). `LanguageBinding.Key` is the
      identity (`BindingKey`) and `BindingRoot` validates and resolves the root (S4). 23 tests.
- [x] `TombLib.Scripting.UI` keeps its name (never renamed; T23, deleted at the end of phase 5): remove its
      `DarkUI`, `DarkUI.WPF`, `TombLib` references and `UseWindowsForms` if the build confirms they are
      unused. Do not create `TombLib.Scripting.Wpf` yet (phase 3).
      Done 2026-11-22 in part: the build confirms that `UseWindowsForms` and the `DarkUI` project reference were unused,
      and both are removed. The other three are used (`SpacedStack` of `DarkUI.WPF` in `TextDiagnosticsView.xaml`,
      `XmlUtils` of `TombLib` in `ConfigurationBase`, `Localizer` of `TombLib.WPF` in `TextEditorContextMenuFactory`), so
      they stay until the project is deleted (T23); see the decision log.
- [x] Lua TextMate code: `TombLib.Scripting.UI/Rendering/MarkdownToolTipRenderer.cs` calls
      `LuaTextMateSyntaxHighlighting` and `LuaFallbackHighlightingLoader`, so moving them into the Lua project
      (which references UI) would create a cycle. Put Lua code-block highlighting behind an injected
      highlighter factory interface in UI, implemented by the Lua project, or leave the classes in UI until it
      is deleted (T23). Do not create a UI -> Lua reference in this phase.
      Done 2026-11-22 by the second option: the three Lua TextMate classes (`LuaTextMateSyntaxHighlighting`,
      `LuaBuiltInTextMateThemeDefaults`, `LuaFallbackHighlightingLoader`) stay in `TombLib.Scripting.UI` until it is
      deleted (T23); no code changed and there is no UI -> Lua reference. Moving them into the Lua project now would
      only move them back out in phase 2 (the Lua project loses WPF), and the new editor host highlights Lua through
      `CodeKit.TextMate` with the Lua grammar (phase 3).
- [x] Rename colliding types with language prefixes (`ErrorDetector` -> `ClassicScriptDiagnosticsProvider` /
      `TrxDiagnosticsProvider`, `ColorScheme`, `SyntaxHighlighting`, `ScriptReplacer`, `LanguageStringWriter`,
      `Patterns`, `ConfigurationDefaults`).
      Done 2026-11-22 with Roslyn (a one-off rename tool, so only type references changed, never the `ColorScheme`
      properties); files renamed with `git mv`. Names: `ClassicScriptDiagnosticsProvider`, `TrxDiagnosticsProvider`,
      `ClassicScriptColorScheme` / `GameFlowColorScheme` / `TrxColorScheme`, `ClassicScriptSyntaxHighlighting` /
      `GameFlowSyntaxHighlighting` / `TrxSyntaxHighlighting`, `ClassicScriptReplacer` / `GameFlowScriptReplacer` /
      `TrxScriptReplacer`, `ClassicScriptLanguageStringWriter` / `GameFlowLanguageStringWriter`, `GameFlowPatterns` /
      `TrxPatterns`, `ClassicScriptConfigurationDefaults` / `GameFlowConfigurationDefaults` / `LuaConfigurationDefaults` /
      `TrxConfigurationDefaults`, and the also-colliding `ObjectType` as `ClassicScriptObjectType` / `GameFlowObjectType`.
      The `ErrorDetector` property and parameter names followed (`DiagnosticsProvider`, `CreateDiagnosticsProvider`), the
      test classes of the diagnostics and replacer types were renamed, and the using aliases that existed only to
      disambiguate (`GameFlowColorScheme`, `TrxColorScheme`, `GameFlowScriptReplacer`, `TRXScriptReplacer`) are gone.
- [x] Add the project `Tests/TombLib.Scripting.Tests` to the solution (non-STA, MSTest 2.2.10 like the other
      projects). It is `net8.0` today; set it to `net8.0-windows` with `UseWPF=false` until phase 2 ends (it
      must reference the still-`net8.0-windows` language projects), then back to `net8.0`. Move pure-logic
      tests from `Tests/TombLib.Tests/{ClassicScript,TRX,GameFlow,Lua}` that need no WPF.
      Done 2026-11-22: the project is in the solution (under Tests), `net8.0-windows` with `UseWPF=false` (back to
      `net8.0` at the end of phase 2), tab-indented (enforced by `Tests/TombLib.Scripting.Tests/.editorconfig`, added after the
      phase 1 review; the nine moved files that were space-indented are converted), namespace `TombLib.Scripting.Tests`; the language projects and
      `TombLib.Scripting.UI` grant it `InternalsVisibleTo`. 43 files with 431 tests moved from
      `Tests/TombLib.Tests/{ClassicScript,TRX,GameFlow,Lua}`: everything there that needs no STA thread, AvalonEdit or
      editor type. The other 21 files stay in `TombLib.Tests` (582 tests; 582 + 431 = 1013). The shared
      `FakeLanguageServerFeatureProvider` lives in the new project and is linked into `TombLib.Tests`, which still needs it.
- [x] Rewrite the scripting architecture tests for the target layering (section 2.1, including the allowed
      Layer A package list, the core <- language <- `TombLib.Scripting.Engines` direction and the
      `TombLib.Workbench` net8.0 rule), exempting `TombLib.Scripting.UI` and `TombIDE.ScriptingStudio`. Mark
      rules that later phases satisfy as `[Ignore("phase N")]` with the reason.
      Done 2026-11-22: the three `Scripting*` architecture test files of `TombLib.Tests` are replaced by
      `Tests/TombLib.Scripting.Tests/Architecture` (`LayerAArchitectureTests`, `NeutralPackageArchitectureTests`,
      `ScriptingSurfaceArchitectureTests`, `WorkbenchArchitectureTests`, `StudioArchitectureTests`, helper
      `ScriptingAssemblies` with the forbidden and allowed reference lists of section 2.1; `DependencyLayeringTests` stays).
      Active (16): core is `net8.0`, UI-free, allowed packages only, no other scripting project; languages do not reference
      each other or the engines project and do not compile `GlobalPaths.cs`; nothing references the host; sealed feature
      implementations and no legacy identifiers; the neutral Nickelony packages stay UI-free; ProjectMaster references only
      ClassicScript. Ignored (29, each with its phase): language rules `net8.0`, UI-free, allowed packages, references the
      core (phase 2), the four engines rules (phase 2), the `TombLib.Workbench` rules (phase 4), project model and
      `TombIDE.Shared` only in adapter files (phase 5), no engine constants in the Lua module (phase 6). Run un-ignored,
      they fail for the stated reasons only. `TombLib.Scripting.UI` and `TombIDE.ScriptingStudio` are the listed exemptions.
      Reworked after the phase 1 review (S8): the Layer A rules also read the project file (explicit `net8.0`, no
      `UseWPF` or `UseWindowsForms`, only allowed `PackageReference` and `ProjectReference` entries) and `obj/project.assets.json`
      (no UI package among the resolved ones, direct or transitive, and no Windows desktop framework reference), because the
      compiled references list only what the code uses; "framework" means the assemblies of `Microsoft.NETCore.App` only
      (read from the trusted platform assemblies), so `System.Drawing.Common` or `System.Windows.*` no longer pass as
      `System*`; the self-comparing exemption test is replaced by a classification test (every `TombLib/TombLib.Scripting*`
      project found on disk must be core, language, engines, editor host or exempt, so a new project cannot escape);
      allowances that belong to one language are per language (NCalc and the TRNG compiler for ClassicScript, the language
      server client stack for Lua), and a language may reference only the core, the engines project the core and the
      languages; the legacy UI project is read as metadata (`System.Reflection.MetadataLoadContext`) through a
      `ProjectReference` with `ReferenceOutputAssembly="false"`, so the test project has no reference to it; the phase 5 studio
      rules use Roslyn tokens (a name in a comment is no finding, a fully qualified or global use is found; the scanner has its
      own tests), scan `TombIDE.ScriptingStudio.Next` while it exists and `TombIDE.ScriptingStudio` after the rename (T1), and
      the engine-constants rule scans the studio's `Languages/Lua` module only; the TEN helpers and the `Gameflow.lua` and
      `Strings.lua` writers stay language helpers in `TombLib.Scripting.Lua` (2.1, 2.2). 44 rules are ignored, each with its
      phase.

Exit: test counts equal the baseline (moved tests counted once; tests ignored under T23 listed); the current
WPF studio still opens a project.
Met on 2026-11-22 (Debug and Release x64 build with 0 errors; the tests pass in both). Baseline 1013 / 424 / 7 / 13
became TombLib.Tests 565 + TombLib.Scripting.Tests 545 (440 moved, 105 new; 29 more are `[Ignore]`d architecture
rules, each tagged with its phase) = 1110 (1013 - 8 deleted + 105 new), TombEditor.Tests 424, WadTool.Tests 7 and
SoundTool.Tests 13. The 440 moved tests are the 431 of the moved test files, the 7 `ScriptDirectoryCopierTests` and the 2
surface rules that moved unchanged. The 105 new tests: 12 for `StockLevelNameWriter`, 39 for `ProjectStateFolder`, 17 for
the profile matcher, 23 for the language, resource and workspace contracts and 14 new architecture rules (16 architecture
rules are active, 2 of them moved unchanged); the 8 architecture tests of the legacy layering that were deleted on purpose
are not replaced one for one. No test is ignored under T23. These are the exit counts of phase 1; the review follow-ups
(decision log rows S1 to S11) changed and added tests afterwards. Smoke test at the final commit (same recipe as
phase 0, Debug and Release): a TRNG project opens in the old studio, selects the Scripting Studio tab, opens
`Script.txt` and `English.txt`, and closes with exit code 0; a TEN project does the same, the Lua language server
starts and no process is left; the log has only the configuration-file warnings of phase 0 and no error.

### Phase 2 - Split each language into a UI-free library

Do ClassicScript first (ProjectMaster depends on it), then TRX, GameFlow, Lua. For each language, every item
includes updating `Tests/*` callers, and the current WPF studio's callers with mechanical fixes only, no
behaviour work (T23).

- [x] ClassicScript: move editor, highlighting, color schemes, completion session coordinators, old writers and
      anything touching AvalonEdit or WPF out of the language project into `TombLib.Scripting.UI` (the
      reference flips to UI -> ClassicScript; these copies only serve the current WPF studio and are deleted
      with it at the end of phase 5, T23). The language project drops `UseWPF`, AvalonEdit and Editor.Wpf and
      switches to `<TargetFramework>net8.0</TargetFramework>`.
      Done 2026-11-22: moved to `TombLib.Scripting.UI/ClassicScript` (namespace `TombLib.Scripting.UI.ClassicScript`, folders
      `Completion`, `Highlighting`, `Resources`, `Writers`, `Configs`, icons): `ClassicScriptEditor`(+`.Hover`),
      `ClassicScriptEditorConfiguration`, `ClassicScriptLanguageServices`, `ClassicScriptCompletionIconProvider`,
      `ClassicScriptCompletionSessionCoordinator`, `ClassicScriptColorScheme`, `ClassicScriptSyntaxHighlighting`,
      `SectionRenderer`, `ClassicScriptColorSchemeProvider`, `ClassicScriptReplacer`, `ClassicScriptLanguageStringWriter`, the four
      color scheme JSON files and the five completion icons. The language project is `net8.0` with no WPF, AvalonEdit,
      Editor.Wpf, NLog or UI reference; the UI project references it. See the decision log for the choices.
- [x] ClassicScript: writers become `ITextSnapshot -> WorkspaceEdit` helpers (`[Level]` block, level string,
      plugin entry, NG string) that the TR4 and TRNG engine integrations use (T33).
      Until it is deleted (T23), the current WPF studio's silent actions apply those edits through its
      existing `TextWorkspaceEditApplier` (mechanical fix).
      Done 2026-11-22: `TombLib.Scripting.Editing.SnapshotEdits` and, in `TombLib.Scripting.ClassicScript.Writers`,
      `ClassicScriptScriptWriter` and `ClassicScriptLanguageFileWriter` (the `[Level]` block is appended by `AppendLevelBlock`;
      generating its text stays with the engine integration, phase 6). 35 tests (`Tests/TombLib.Scripting.Tests`). The old
      studio calls them through `EditorWorkspaceEdits`; see the decision log for the one quirk that is kept.
- [x] ClassicScript: `NgScripterBuilder : IScriptBuilder` over `TRNGCompiler.Compile`, the default TRNG builder
      (T13). Design its flow from scratch (do not mirror NG_Center's copy-to-VGE and `LastCompilerLog.txt`
      flow): build straight from the project's script folder into the engine folder, map
      `CompilerDiagnostic` to script problems (1-based line, 0-based column, `Length = 0` rules from 1.5),
      report `PublishedFiles`, support cancellation, and push results to the problem and output models.
      `TRNGCompiler.Compile` is synchronous: run it on the thread pool, and stream its `LogEntryProduced`
      events into the `IProgress<ScriptBuildOutputLine>`. Tests with a temp project folder.
      Done 2026-11-22: `NgScripterBuilder` (`Building` namespace) builds from the script folder into the engine folder on the
      thread pool with `ConciseLogging` (as NG Center ran with `-Concise`), reports each log line as an output line and each
      published file as `Published <path>`, maps every `CompilerDiagnostic` to a `ScriptProblem` (`NgScripterDiagnosticMapper`:
      1-based line to 0-based, column and length rules of 1.5 read against the text of the file, Windows-1252) and lets
      cancellation surface as `OperationCanceledException`. Pushing the results into the problem and output models is the
      studio's job (phase 6). 19 tests with a temp project folder, including a failed build that keeps the previous outputs.
- [x] ClassicScript: `NgCenterBuilder : IScriptBuilder`, the old TRNG compiler kept exactly as it works today
      (T13): `NGCompiler` (NGC.exe via VGE, `UseNewInclude`, `LastCompilerLog.txt` parsing) wrapped without
      behaviour changes. Selected only by the temporary build-only option (phase 8); never used for
      diagnostics. Keep the fake `IProcessRunner` tests.
      Done 2026-11-22: `NgCenterBuilder` runs `NGCompiler` unchanged (library registration check, copy to the VGE folder,
      `UseNewInclude` merge, `LastCompilerLog.txt`), then reports the log lines (`ERROR:` and `WARNING:` lines with their severity)
      and one project-level problem for each of them; a failure to run it is a failed build with one problem, not an exception.
      A failed build whose log gave no problem (the verdict also fails on an `ERROR:` inside a line or on a missing `Script.dat`, while
      problems only come from lines that start with a prefix) gets one fallback error problem, as the TR4 builder has (Phase 2 review
      #4); the real `LastCompilerLog.txt` line format is unconfirmed, so the matching is unchanged.
      The existing fake `IProcessRunner` tests of `NGCompiler` stay; 8 new tests of the builder use the same fake runner.
- [x] ClassicScript: `TR4Compiler` behind `IScriptBuilder` for TR4 projects.
      Done 2026-11-22: `Tr4ScriptBuilder` runs `TR4Compiler.Run` (DOSBox) and passes the log through; the compiler reports
      no verdict, so the build succeeds when this run wrote a `Script.dat` (`TR4Compiler.Run` deletes the staging file first and reports
      whether a new one appeared, which was then copied to the engine folder; no timestamps), otherwise it has one error problem.
      The copy into the program-wide compiler folder is inside the `try`, so an encoding failure leaves only the two executables there
      and is still reported with file, line and character. 6 tests with the fake runner (Phase 2 review #2 and #3).
- [x] ClassicScript: builder selection for TRNG bindings: `NgScripterBuilder` unless the temporary option
      selects `NgCenterBuilder`; build on save is reported as unavailable while `NgCenterBuilder` is
      selected. Tests: selection follows the option; diagnostics stay on NG_Scripter.NET either way.
      Done 2026-11-22: `ClassicScriptBuilderFactory(Func<ClassicScriptBuildSettings>)` maps the profile builder `ngScripter` to
      `ngCenter` while `ClassicScriptBuildSettings.UseNgCenter` is set (read each time, so the option changes at once), creates the
      three builders, and answers `CanBuildOnSave` (only the in-process builder can). The settings also carry
      `UseNewIncludeMethod`, which only NG Center reads. The diagnostics source takes no builder setting at all, so diagnostics
      stay on NG_Scripter.NET either way (a test builds both). 8 tests.
- [x] ClassicScript: `NgScripterDiagnosticsSource : IDiagnosticsSource` over `CompilationHost`, built on CodeKit
      `ProjectDiagnosticsSource` (T47c: it settles, cancels on change, runs one analysis with one waiting and
      diffs results per document, which replaces hand-written debounce and generation logic) - project-wide,
      open buffers as `dirtyFiles`, stale generations dropped, results split per file (script, includes,
      language files), including files that are not open (the "Entire project" scope of T20). Unopened files
      reach Problems through `IWorkspaceDiagnosticsSource`, which `ProjectDiagnosticsSource` implements since
      preview.52 (T47g): pass `new ProjectDiagnosticsSourceHooks(AnalyzeAsync, ReadTextAsync)`, where
      `ReadTextAsync` reads the file (it runs on a pool thread) and returns `null` for documents open in an editor;
      subscribe to `WorkspaceDiagnosticsUpdated` on the UI thread. Used for TRNG projects instead of the regex provider; TR4
      keeps the TombLib provider. Behaviour from the T13 spike: a 200 ms settle with the previous run cancelled
      (`ProjectDiagnosticsSource` does both) and one warm-up analysis when the project opens; text read from disk
      for the overlay or by `ReadTextAsync` is decoded as Windows-1252 (Latin-1 breaks accented lookups);
      diagnostics with column and length 0 underline the whole line, and diagnostics with no file or line become
      project-level Problems entries without a squiggle; when the analysis stopped at a parse error (below), the
      Problems list says so ("analysis stopped at <location>, other problems are hidden") instead of showing
      zero other problems. Tests with a temp project folder, including an error in an unopened include, a
      stopping error, and a diagnostic with no line.
      Done 2026-11-22: `NgScripterDiagnosticsSource` composes a `CompilationHost` with CodeKit `ProjectDiagnosticsSource` (settle,
      cancellation, one run in flight and one waiting, per-document differences, `WorkspaceDiagnosticsUpdated` for unopened
      files through `ReadTextAsync`, which skips the documents that are open). The host supplies the open buffers (full path
      to text) and reports changes (also once when the project opens, the warm-up run). Per-file results become CodeKit
      `Diagnostic`s with offset ranges read against the overlay or the Windows-1252 file text; diagnostics with no file or no line
      are `ProjectProblems` (a list with a change event, no squiggle). A failed analysis with exactly one located error adds the
      note "Analysis stopped at <file>, line <n>; other problems are hidden." (first derived from the public result, now the stopped state of
      the language service; see the analysis adapters item). A canceled result keeps the previous diagnostics. The settle delay is
      200 ms (`NgScripterDiagnosticsSource.DefaultSourceOptions`; CodeKit's own default is 500 ms, which the first version used; Phase 2
      review #5). 13 tests.
- [x] ClassicScript: options builder that maps `ScriptWorkspace` to `TRNGCompilerOptions` (engine folder,
      script folder, plugin folder, constants file, main language). Start from
      `TRNGCompilerOptions.CreateDefaults(engineDirectory, mainLanguage)` (and `ResolvePluginDirectory`) and
      override only what the workspace knows better; do not re-implement the folder rules. `ConstantsFilePath`
      is the `scripter_constants.txt` that ships next to `TRNGScriptCompiler.dll`, never the stale copy in
      `TIDE/NGC` (T13 spike).
      Done 2026-11-22: `TombLib.Scripting.ClassicScript.Building.NgScripterOptionsBuilder.Create(workspace, options)` starts from
      `TRNGCompilerOptions.CreateDefaults` and replaces the script folder (the ClassicScript binding root), the plugin folder
      (`ScriptWorkspace.PluginsFolder`, a new init property for the plugins folder of the 2.7 contract table; the compiler default
      when it is `null`), the constants file (the program folder of the locator) and the main language. Typed options:
      `ClassicScriptOptions(Dialect, ConstantsFile, MainLanguage)`; ids in `ClassicScriptIds`. 11 tests.
- [x] NG_Scripter.NET stage A, reference data (T48; in the NG_Scripter.NET repository, its own commits, passing
      its documentation and style gates): move the datasets to JSON, one file and one JSON Schema per dataset,
      named fields instead of positional rows, wording unchanged (a wording fix is a separate, reviewed data
      change): commands, OCBs, sound indices, default moveable and static slots, Script Catalog column
      metadata. `scripter_constants.txt` stays the compiler's input and the only source of what it already
      holds (constants with descriptions, NG signatures, scancodes, placeholders, damage values), read by a
      reference reader in the language service; no JSON copy of those facts. Delete the derived TombIDE files
      (`MnemonicConstants.json`, `Descriptions/MnemonicConstants.md`, `KeyboardScancodes.json`,
      `VariablePlaceholders.json`, `EnemyDamageValues.json`) and, once moved, `Commands.json`,
      `Descriptions/NewCommands.md`, `Descriptions/OldCommands.md`, `OCBList.json`, `Descriptions/OCBs.md`,
      `SoundIndices.json`, `MoveableSlotIndices.json`, `StaticObjectIndices.json` (about 1 MB; the manual PDF
      stays). Fix the drift: the 15 constants missing from `MnemonicConstants.json`, the `"."` decimal values
      of `GTD_IGNORE_HEIGHT` and `MPS_DISABLE`, `CryptPersonalKey` missing from `Commands.json`, `FMV` (one
      classic command in the compiler, two entries in `Commands.json`), and plugin scripts parsed by two
      readers (the compiler's reader becomes the only one). Noted, not changed: NG_Center's
      `TIDE/NGC/scripter_constants.txt` is an older copy that stays NG_Center's install file; nothing in the
      studio reads it.
      Done in NG_Scripter.NET at `e7443fc` (`develop`, reviewed and spot-checked; `ReferenceData/*.json` with a schema each, read by
      `ClassicScriptReference`; the drift items are fixed there and pinned by `ReferenceDatasetConsistencyTests`). The derived TombIDE files
      are deleted with the regex provider item below.
- [x] `TRNGScriptCompiler.LanguageService` and its tests (T48 stage A; NG_Scripter.NET repository): a UI-free
      project beside the compiler (`net8.0;net10.0`, no package references, own neutral types with 0-based
      UTF-16 positions), reading the compiler's read-only tables through `InternalsVisibleTo` under an
      architecture test, with its own public-surface test. Contents: the ClassicScript TextMate grammar and
      `language-configuration.json` (D2; the same files serve a VS Code extension); an error-tolerant syntax
      model with a token stream (sections, command lines with name and argument ranges, `>` continuations,
      comments, directives); outline symbols (Sections, Levels, Includes, Defines); folding ranges; `#INCLUDE`
      links with the compiler's include path rules; semantic tokens (classic vs NG command, known, unknown and
      plugin constants, defines); the `tr4` / `trng` dialect flag; a cached project environment (constants, NG
      command catalog, `Objects.h`, plugin scripts, keyed by file stamp, overlay aware). Gate: the compiler's
      tests, parity tests and `Run-Parity.ps1` pass unchanged. If the syntax model is solid at the end of this
      phase, pulling stage B items forward needs an owner decision.
      Done in NG_Scripter.NET at `e7443fc` (`develop`, reviewed and spot-checked; API guide `docs/LANGUAGE-SERVICE.md`). Its grammar and
      language configuration are `ClassicScriptGrammar.ReadTextMateGrammar()` and `ReadLanguageConfiguration()`; wiring them into the
      editor is phase 3 (D2), so the application is the one that copies them to the paths `ClassicScriptLanguage.Assets` names.
- [x] NG_Scripter.NET stage A, analysis adapters in the language-service layer (T13 spike needs, T48; the
      compiler's output, stopping behaviour and public members stay as they are, additions only): (a) a
      stopped-analysis state: when the compiler's parse stopped at its first error, the language service
      reports "analysis stopped here" with the location, so a stopping error is never read as "no other
      problems"; (b) stable diagnostic codes for the compiler's diagnostics, so Problems filtering, hover and
      tests do not depend on message text (a table-tested mapping in the language service); (c) per-buffer
      analysis of include and language files, not only `script.txt`: the tolerant syntax model, symbols and
      links accept those buffers against the cached environment. All three are built from the public
      results. If a needed fact cannot be derived from them, the addition becomes a compiler-side change as
      its own reviewed NG_Scripter.NET commit behind the parity tests and `Run-Parity.ps1`, with an owner
      decision first. Tests: a script with an unknown command reports exactly one stopping diagnostic and
      the stopped state; the same text edited in an include buffer is analysed per buffer.
      Done in NG_Scripter.NET at `e7443fc` (`develop`, reviewed and spot-checked: `ClassicScriptAnalysis.From` reads `ReachedComposition`
      and gives `StoppedAt`, `ClassicScriptDiagnosticCodes.GetCode` gives the frozen `TRNGnnnn` codes, `ClassicScriptProjectFiles.KindOf` and
      `ClassicScriptDocument.Parse(text, kind)` analyse include and language buffers). The TombIDE side, done 2026-11-22:
      `NgScripterDiagnosticsSource` skips the canceled results (as before), shows the stop from `ClassicScriptAnalysis` instead of the
      one-located-error heuristic (`Analysis stopped at <file>, line <n>; other problems are hidden.`, or `Analysis stopped: <message>;
      ...` for a stop with no place) and gives every diagnostic its code (`Diagnostic.Code`, and the new `ScriptProblem.Code`, also on
      the build problems of `NgScripterBuilder`), read in the one private helper `NgScripterDiagnosticMapper.GetCode` (marked
      `TODO(phase 2, "compiler-emitted codes", T48)`: the compiler will emit the codes itself, and `GetStoppedAt` of the source is the other
      place that touches the language service type); the source and the builder share one `NgScripterTextCache` (the Windows-1252 text
      of each reported file, read once, the open buffer first), which ends the duplicated snapshot read of Phase 2 review #11. Phase 2
      review #15 is fixed: the project problems are posted only when no change was reported since the hook of the run (a counter that
      `HandleProjectChanged` advances, taken on the turn that CodeKit takes its generation), so a superseded run no longer publishes them;
      the one window left is a change that arrives after that post is queued and before CodeKit drops the run, which the newer run
      overwrites in order. 5 new tests and 2 renamed ones (the stopped note, with the old heuristic tests replaced).
- [x] ClassicScript: catalog sources for the TR4 and TRNG profiles (T33) with typed rows: an
      `NgReferenceCatalogSource` reads the language service's public `ReferenceCatalog` (typed rows plus the
      column metadata, T18) and needs no data folder (the `CatalogSource` carries no options for it); a source that
      reads files gets its folder from the source options, located through `IScriptResourceLocator` (replaces the
      `DataTable` path); keep the command name display rule.
      Done 2026-11-22: `TombLib.Scripting.Catalogs` (core) holds the typed model of a Script Catalog (`ScriptCatalog` with its id, English title, copy
      column and description flag, `ScriptCatalogColumn` with a stable id, header, kind Identity, Number, ShortText or LongText and a hiding
      priority, `ScriptCatalogRow` with one value for each column and the help text, and `IScriptCatalogSource`).
      `NgReferenceCatalogSource` (ClassicScript, `ClassicScriptIds.NgReferenceCatalogSourceId` = `ngReference`) maps the catalogs of the language
      service for the dialect of the binding (TR4: five categories, TRNG: ten) and needs no data folder and no options; `Create(binding)`
      builds it from a language binding (it reads the files on disk, no open buffers), so the plugin constants join the mnemonics and the slot lists are those of the project's `Objects.h`
      (the stock ones without it), and each call reads the environment again when a file changed. The command name display rule (`[Level]`,
      `Legend=`, directives and topics without an equals sign) is the language service's. The two ClassicScript profiles (`tr4.json`,
      `trng.json`) have `"catalogs": [ { "source": "ngReference", "language": "classicScript" } ]`; `ScriptCatalogSourceRegistry.BuiltInIds`
      lists the built-in sources and `ScriptEngineProfileReader` reports a source it does not know (the TODO of the reader is resolved;
      its constructor takes the sources, and uses the built-in ones when it is given none). 8 test methods (13 cases with the six data rows of the
      profile check). The catalog view, grouping and `%` palette are phase 7.
- [x] ClassicScript: `IFoldingRangeProvider` (sections and `#INCLUDE` blocks), `IDocumentSymbolProvider` (Outline
      groups, T21) and `ISemanticTokensSource` (legend mapped to the scope table of T31) as adapters over the
      language service (T48 stage A; `using` aliases for the name clashes in 1.5).
      Done 2026-11-22 (`Features` in the language library, internal adapters that `ClassicScriptLanguage.CreateFeatures` puts in the slots for
      both dialects, the dialect handed to the language service): `ClassicScriptProjectContext` is what the features of a binding share: the
      language service, the reference source (one cached environment, the overlay of the unsaved buffers from the texts the host reports to the
      synchronization target, never through the dispatcher; Phase 2 adapters review #1), the
      project files (`ClassicScriptProjectFiles.Read`, read at first use and again after a document is opened, saved or renamed, or when an edit
      changes the `#INCLUDE` or `File=` lines of a script, never per keystroke; it also tells whether a buffer is a script or include file or a
      language file, and a file the project does not reach is read as a script, or as a language file when it opens with a string section)
      and one parse for each text version of each document.
      `ClassicScriptFoldingProvider` (Region, Comment and Imports ranges; a range of one line is dropped);
      `ClassicScriptSymbolProvider` (sections, with the includes and defines as children: Section, Level as Module, Include as File, Define
      as Constant; the filter text of the request applies), with the public `ClassicScriptOutlineGroups.Group` that arranges them into the
      four root groups of T21 (Sections, Levels, Includes, Defines; empty groups left out, localization key `Outline.<Group>`);
      `ClassicScriptSemanticTokensSource` is also the `IDocumentSynchronizationTarget` of the binding (the host reports open, update, rename,
      save and close to it): each report computes the tokens on a pool thread and only the newest one of a document publishes, with the
      type names and modifiers of the language service legend and no number or text tokens (the grammar colours them);
      `ClassicScriptSemanticTokenScopes.GetScope` maps a type to the TextMate scope of the table of T31 (`.classicscript` suffix last;
      the unknown types go under `invalid.illegal`, a token the dialect lacks under `invalid.deprecated`, which a theme colours as an
      error). 23 tests together with the link ones (`Tests/TombLib.Scripting.Tests/ClassicScript/Features`).
- [x] ClassicScript: `IDocumentLinkProvider` for `#INCLUDE` lines (T47e) as an adapter over the language
      service's links: Ctrl+click with an underline and an "Open link" command, the WinForms behaviour (F5 and
      Ctrl+double-click opened the include; parity inventory 3b). Pattern:
      `../LanguageServer/shared/Samples/DocumentLinks/SampleDocumentLinks.cs`. Tests: link ranges and targets
      for plain, quoted and relative `#INCLUDE` paths (in NG_Scripter.NET), and the adapter mapping here.
      Done 2026-11-22: `ClassicScriptLinkProvider` maps the links of the language service (the name argument of each include, the target
      with the include path rules of the compiler, an unsaved buffer of the overlay counting as an existing file) to `DocumentLink`s; the
      TR4 dialect has none. A link whose file does not exist is still given, with the target path beside the including file and the
      tooltip "<path> (file not found)", as the links of a Visual Studio Code language service are (decision log): the application that
      opens it reports the failure, and the compiler's diagnostics already mark a missing include. The Ctrl+click wiring and the "Open
      link" command are phase 3 and 7.
- [x] ClassicScript: the existing regex completion, hover and signature help providers (and the argument hint
      feed) move to `ITextSnapshot` with no new investment, reading the stage A reference data; stage B
      replaces them (T48). Behaviour checked against WinForms (T10, T19).
      Done 2026-11-22: the snapshot half was done in phase 1 (the providers build an `ITextSnapshot` from the request text; the argument
      hint feed is the signature help provider). The data half: `ClassicScriptReferenceSource` (`ReferenceData`) holds one
      `ClassicScriptEnvironmentCache` for a binding and gives the environment of NG_Scripter.NET (`Environment`, checked again at most every
      250 ms, `Refresh()` and `Reload()` force it; the binding creates it from its compiler options and the overlay of its unsaved
      buffers). The catalog services keep their public API and read `environment.Reference` and `PluginConstants`:
      `ClassicScriptCommandCatalogService`, `ClassicScriptSyntaxCatalogService` (the syntax lines are written as `[Section] Command=
      arguments`, `[Any]` for a directive with no section, with the key rule of `Level=`, `Cut=` and `FMV=` kept) and
      `ClassicScriptMnemonicCatalogService` (the values and the hexadecimal form come from the Script Catalog rows, so the providers and
      the catalog agree; plugin constants come from the plugin folder of the binding, the environment reads them with the compiler's own
      reader), plus `ClassicScriptDescriptionCatalogService` and `ClassicScriptReferenceTableService` (the Reference Browser tables are
      the catalogs; the old column names `flag` and `Name` are kept). A service built without a source uses `ClassicScriptReferenceSource.Default`
      (the constants file next to the application, the plugin scripts of the internal NG Center folder that the plugin deployment
      synchronizes, `Reload(dir)` as before), which serves the callers without a binding. TR4 keeps all of it (parity: the mnemonic list is
      the full list in both dialects; `GetCommands` of the dialect is for the Script Catalog). Removed with their readers: `Commands.json`,
      `MnemonicConstants.json`, `KeyboardScancodes.json`, `VariablePlaceholders.json`, `EnemyDamageValues.json`, `OCBList.json`,
      `SoundIndices.json`, `MoveableSlotIndices.json`, `StaticObjectIndices.json` and `Descriptions/*.md` (about 1 MB), the JSON loaders
      (`ClassicScriptCommandsLoader`, `ClassicScriptReferenceTableLoader`, `MnemonicDefinitionsLoader` and their models) and
      `ClassicScriptResourcePaths`; only `TRNG Script Reference Manual.pdf` stays in `Resources/ClassicScript` (the studio opens it).
      Nothing else read the files (code, csproj files and the installer, which copies the whole `Resources` folder, were searched).
      The deliberate data differences of the stage A report show up here: the 15 added constants, `GTD_IGNORE_HEIGHT` and `MPS_DISABLE` as
      `$40000000`, `CryptPersonalKey=` (a new command), one classic `FMV=`, no `TRUE` or `FALSE`, the stock slots of the compiler (492 and
      161) when a project has no `Objects.h`, and 28 constant descriptions that read from `scripter_constants.txt`; the order of the old
      command list is now the alphabetical order of the dataset. The tests that held the TombIDE data files were replaced by adapter tests.
- [x] ClassicScript: `IFormattingProvider` over `CodeCleaner` for the WinForms "Reindent Code" command (parity
      inventory 1b; T47e). Tests: golden before and after text for a sample script.
      Done 2026-11-22: `ClassicScriptFormattingProvider` (`Cleaning`; `CodeCleaner` is `ClassicScriptDocumentFormatter` since the
      phase 1 renames) applies the spacing rules of its formatter line by line and returns one edit for each changed line, so
      the line terminators of the document stay and the editor keeps its caret and undo granularity; the old command replaced the
      whole text and normalized the terminators. 7 tests including a golden before and after script. "Trim Ending Whitespace" is
      the line-edit trim of CodeKit (T47e); the formatter trims too, as it always did.
- [x] ClassicScript: implement `IScriptLanguage` (`ClassicScriptLanguage`) with typed options (dialect
      `tr4` / `trng`, NG constants file) and the string table as a custom editor for language files. Its
      TRNG feature set owns the `CompilationHost` (T35); the dialect is passed to the language service, whose
      adapters fill the symbol, folding, link and semantic token slots (T48).
      Done 2026-11-22: `ClassicScriptLanguage` (`ParseOptions` for `dialect`, `constantsFile`,
      `mainLanguage`; the string table as the default custom editor of a `.txt` whose first section is a string section;
      `CreateFeatures` with completion, hover, signature help, definition, formatting, the folding, outline, link and semantic token
      adapters over the language service (the dialect is handed over) and, by dialect, the regex diagnostics (TR4)
      or the owned `NgScripterDiagnosticsSource` (TRNG, with a `ClassicScriptLanguageHost`)). The grammar and language configuration
      are `ClassicScriptGrammar` of the language service; the editor host copies them to the places `Assets` names (phase 3, D2). 29 tests.
- [x] ClassicScript: the string-table parser in the language library is the only one; mark the studio copy
      (`ContentReader`/`ContentBuilder`) for deletion.
      Done 2026-11-22: `TombLib.Scripting.ClassicScript.StringTables` (`ClassicScriptStringTableParser`, `ClassicScriptStringTableWriter`) is the
      only parser and writer of the target design and the language classification reads a snapshot
      (`ClassicScriptFileClassificationService.GetFileKind(ITextSnapshot)`); `ContentReader` and `ContentBuilder` of the current studio carry a
      "Legacy (T23)" marker and go with the studio at the end of phase 5. The studio still uses them for its own string editor
      (behaviour unchanged).
- [x] `TombIDE.ProjectMaster` references only `TombLib.Scripting.ClassicScript`; verify it no longer pulls WPF
      scripting assemblies.
      Done 2026-11-22: ProjectMaster references `TombLib.Scripting.ClassicScript` and no other scripting project, and ClassicScript is a UI-free
      `net8.0` library, so its restore result holds no `TombLib.Scripting.UI`, no AvalonEdit, no TextMateSharp and no Nickelony `*.Wpf`
      package (a new architecture test, `ProjectMaster_ResolvesNoWpfScriptingAssemblies`, reads the restore result). Its one
      use (`ClassicScriptMnemonicCatalogService` in the TRNG plugin deployment) is unchanged.
- [x] TRX split: WPF/AvalonEdit parts out of the language project (as for ClassicScript, per T23); drop
      `UseWPF`, AvalonEdit,
      Editor.Wpf; `net8.0`; schema loaded through the locator; drop `TextAnalysisService` (AvalonEdit-based) in
      favour of `ITextSnapshot` context.
      Done 2026-11-22: `TombLib.Scripting.TRX` is `net8.0` with no WPF, AvalonEdit, Editor.Wpf, NLog or UI reference; the moved types live in
      `TombLib.Scripting.UI/TRX`; `TrxTextAnalyzer` replaces `TextAnalysisService`; the schema path resolves through the locator. Tests: the
      analyzer tests moved to `TombLib.Scripting.Tests` (6), the color scheme tests (4) to `TombLib.Tests` (they need the UI project), 2 new
      icon tests.
- [x] TRX features: folding provider from the JSON structure; `TrxLanguage`.
      Done 2026-11-22: `TrxFoldingRangeProvider` and `TrxLanguage` (options `engineVersion`; completion, hover, definition, folding and, with a
      version, diagnostics); 18 tests.
- [x] GameFlow split: WPF/AvalonEdit parts out of the language project (as for ClassicScript, per T23); drop
      `UseWPF`, AvalonEdit, Editor.Wpf; `net8.0`. Remove the GameFlow/TRX clone code by sharing helpers in
      `TombLib.Scripting`.
      Done 2026-11-22: `TombLib.Scripting.GameFlowScript` is `net8.0` without WPF, AvalonEdit, Editor.Wpf, NLog or UI references; the moved types
      live in `TombLib.Scripting.UI/GameFlowScript` (folder renamed from `GameFlow` to match the namespace, Phase 2 review #14). Shared helper: `SnapshotEdits.RenameFirstMatchingLine`, used by the new `GameFlowScriptWriter`
      and `TrxScriptWriter`, which replace the editor-driven replacers (15 new tests, 4 old STA tests retired; the writers also fit the
      phase 6 engine integrations).
- [x] GameFlow builder: `ScriptCompiler` behind `IScriptBuilder` (keep the TR3 version gate; TR2 vs TR3 comes
      from the profile's builder id, `gameFlow2` / `gameFlow3`, since Layer A has no `TRVersion`).
      Done 2026-11-22: `GameFlowBuilder` (`Building`; ids in `GameFlowIds`) runs `ScriptCompiler` (new internal `*Core` overloads take the
      compiler paths and the process runner) from the script folder into `<engine>data`; `gameFlow3` uses the version 2 compiler when the product
      version of `ScriptWorkspace.EngineExecutable` is 2.0.0.0 or later. 17 tests with the fake process runner.
- [x] Builders' script folder copy (T46): the `ScriptDirectoryCopier` replacement used by the NG Center, TR4 and
      GameFlow builders (it skips `.backup` today) also skips `.tide` through the shared exclusion (phase 1),
      because for TR2, TR3, TR4 and TRNG the script folder can be the project root. Tests: a script folder that
      equals the project root and holds a `.tide` folder is copied without it.
      Done 2026-11-22: `ScriptDirectoryCopier` (the one copier of the NG Center, TR4 and GameFlow builders) skips every file and folder whose path
      below the source folder has a `.tide` segment, through `ProjectStateFolder.IsExcludedRelativePath`; a `.tide` above the source never counts.
      11 tests: 8 on the copier (root with state, three spellings, nested, look-alike names, a source under a `.tide` folder, the callback) and one
      for each of the three builders.
- [x] Compile copy encoding (T47a, owner 2026-11-22): the NG_Center and TR4 copy steps
      (`CompilerFileCopy`, `NGCompiler`, `TR4Compiler`) decode each `.txt` with its detected encoding (strict
      UTF-8, then Windows-1252, BOM honoured) and write Windows-1252 with an exception fallback: a character
      Windows-1252 lacks fails the build with file, line and character instead of becoming `?` (the game needs
      Windows-1252 and may crash on anything else). Nothing else about NG_Center changes (T13). Tests: a
      Windows-1252 file with accented letters and a UTF-8 file with the same letters both produce identical
      Windows-1252 copies; a character outside Windows-1252 fails with its location.
      Done 2026-11-22: `CompilerFileCopy` decodes with `ScriptTextFile.Read` (byte-order mark, else strict UTF-8, else Windows-1252) and encodes
      strictly; the NG Center merge reads and writes Windows-1252. 19 tests: the copy (Windows-1252, UTF-8, UTF-8 with BOM, UTF-16, formatting kept,
      bad character with file, line and position for LF, CRLF and CR files and for a surrogate pair, non-text files) and both builders.
- [x] GameFlow features: diagnostics provider (unknown keywords, bad level references); folding provider;
      `GameFlowLanguage`.
      Done 2026-11-22: `GameFlowDiagnosticsProvider`, `GameFlowFoldingRangeProvider`, `GameFlowLanguage` (completion, hover, definition, diagnostics,
      folding); the rules are in the decision log. 24 tests.
- [x] Lua split: move `LuaEditor*`, TextMate and other WPF parts out of the language project (as for
      ClassicScript, per T23); drop `UseWPF`, AvalonEdit, `TombLib.WPF`, `Toolkit.Theming`; `net8.0`.
      Done 2026-11-22: `TombLib.Scripting.Lua` is `net8.0` with no WPF, AvalonEdit, Editor.Wpf, Theming, NLog, TombLib.WPF or UI reference; the
      editor, theme and controller classes live in `TombLib.Scripting.UI/Lua`. The three Lua TextMate classes were already in the UI project.
- [x] Lua model: `LuaLineParser` public; `TombEngineLevelScriptService` and `TombEngineLanguageScriptService`
      snapshot-based.
      Done 2026-11-22: `LuaLineParser` and its state types are public; `TombEngineLanguageScriptService.InsertLanguageScript(DocumentUri,
      ITextSnapshot, string)` returns a `LanguageScriptInsertion` (edit and line); the level service already read a snapshot. The old studio's
      Lua automation applies the edit through `EditorWorkspaceEdits`. 9 tests in `TombLib.Scripting.Tests` (the 7 old ones, moved, and 2 new).
- [x] Lua features: LSP profile factory with no engine settings (library folders and suppressions come from the
      project's `.luarc.json`, T32);
      LSP-backed provider adapters public (replace private nested classes in `LuaEditor*.cs`); `LuaLanguage`,
      whose feature set creates and owns one `LanguageServerFeatureProvider` per binding (T35), created with
      `ReportWorkspaceDiagnostics` (T47c) and given every provider slot (T47b). Tests: with a fake provider the
      feature set exposes each slot the server supports, and workspace diagnostics for an unopened file arrive.
      Done 2026-11-22: `LuaServerSetup` (profile, provider options, executable path, provider) and `LuaLanguage` (`LuaIds`, `LuaOptions`); the
      set owns one provider and gives it to every slot that takes one; no adapter classes were needed (decision log). 10 tests with a fake
      provider, one with the real provider and no server installed.
- [x] Lua: add a UI-free function-name extractor that can replace `TombLib/TombLib/Utils/ScriptingUtils.cs`
      `GetAllFunctionNames` (used later in phase 11; do not change Tomb Editor yet).
      Done 2026-11-22: `TombEngineFunctionNameExtractor` (snapshot reader delegate or disk); the deliberate differences from the old method are in the
      decision log. 10 tests.
- [x] Create `TombLib/TombLib.Scripting.Engines` (T34; `net8.0`, `Nullable` enabled, tabs, references the
      four language libraries; update the `TombLib/.editorconfig` comment) and add a `ProjectReference` to it in
      `Tests/TombLib.Scripting.Tests` (the Engines architecture rules load the assembly by name). Add the profile JSON schema and
      reader, one JSON profile per engine (TR4, TRNG, TR2, TR3, TRX, TEN), and the builder registry with the
      builders above. Tests: every bundled profile reads and validates; every `BuilderId` resolves; a profile
      with an unknown language or builder id reports an issue instead of throwing. Integrations follow in
      phase 6.
      Done 2026-11-22: `ScriptEngineProfileReader` (+ `ScriptIdJsonConverterFactory`, issues instead of exceptions), the six JSON profiles and the
      schema (embedded), `ScriptBuilderRegistry`, `BuiltInScriptLanguages`, `BuiltInScriptEngineProfiles`. 42 tests: every bundled profile reads and
      validates, every builder id of every profile resolves and creates a builder, the profiles match the files of their engine through
      `ScriptEngineProfileMatcher`, unknown language or builder, rooted and `..` roots and the other problems are issues. See the decision log for
      the content of the profiles and the reader rules.
- [x] Un-ignore the architecture tests from phase 1 (the `[Ignore]` attributes tagged phase 2: language and engines rules,
      project file and restore checks included); all four languages and `TombLib.Scripting.Engines` pass "no WPF, no
      AvalonEdit, no TombLib, net8.0"; no language references another language. The per-language allowances (NCalc and
      the TRNG compiler for ClassicScript only, the language server client stack for Lua only) are already in
      `ScriptingAssemblies.LanguageOnlyReferences`; update that table when T48 stage B removes NCalc. The test project
      holds no reference to `TombLib.Scripting.UI` (it is built through a `ReferenceOutputAssembly="false"` reference and read as
      metadata), so the switch of the test project to `net8.0` below is only blocked by the language projects.
      Done 2026-11-22: all 14 `[Ignore]` attributes of `LayerAArchitectureTests` are gone (the 35 test cases they skipped now run and pass: the four
      languages and `TombLib.Scripting.Engines` target net8.0 without Windows, switch no UI framework on, reference only allowed packages and
      assemblies, resolve no UI package, and the languages reference the core); `ScriptingAssemblies.LanguageOnlyReferences` already matched (NCalc and
      the TRNG compiler for ClassicScript, the language server client stack for Lua). New: `LayerAProjects_ResolveAndReferenceNoNLog`, and the Engines
      project is a required project of the discovery test.
- [x] Move remaining language tests to `TombLib.Scripting.Tests` (now back to `net8.0`); only editor tests stay
      STA.
      Done 2026-11-22: the test project targets `net8.0`; six test files (40 tests) moved from `TombLib.Tests`; what stays needs AvalonEdit, WPF or
      the UI project. See the decision log for the reference attribute that the switch needed.
- [x] Consistency tests move to NG_Scripter.NET as dataset tests (T48; replaces the test between
      `scripter_constants.txt` and the TombLib catalogs): every dataset file validates against its schema; every
      NG command of the constants file has a `commands.json` entry with as many parameters as typed arguments
      (arrays last) and the reverse; every classic command of `ClassicCommandCatalog` has an entry; every
      `flagPrefix` names at least one constant. Mismatches are reported, never silently resolved.
      Done 2026-11-22: the stage A guide's `ReferenceDatasetConsistencyTests`, `ReferenceDatasetSchemaTests` and `ReferenceCatalogTests` already
      cover the items above (the constants file against the commands, the typed arguments and the arrays, the classic commands of the
      compiler, the flag prefixes, the schemas, the catalog columns and the stock slots), so nothing moved wholesale. The TombIDE checks of
      its own copy of the data were deleted with the files (the loader tests, the migration tests, the Markdown section counts); the
      comparison found one check that NG_Scripter.NET did not pin, the 54 `Customize=` and 17 `Parameters=` types, which is now in
      `Datasets_HoldTheirCounts` (NG_Scripter.NET `develop`, commit `0936f4e`; the worktree `../NG_Scripter.NET-adapters` it was made in is removed).
      What stays here are adapter tests of the TombIDE derivation (syntax keys, the `[Section]` form, the old and new command lists, the table
      column names, the plugin constants of a binding).

Exit: `TombIDE.ProjectMaster` builds without WPF scripting assemblies; the current WPF studio only has to
build and open a project (T23).
Met on 2026-11-22 for the TombIDE side (Debug and Release x64 rebuild with 0 errors; the tests pass in both). `TombIDE.ProjectMaster` resolves
no WPF scripting assembly (`ProjectMaster_ResolvesNoWpfScriptingAssemblies`), the four language libraries and `TombLib.Scripting.Engines` are
`net8.0` and UI-free (the 35 phase 2 architecture cases run and pass), and the old studio opens a TRNG and a TEN project in Debug and Release and
closes cleanly. Test counts: `TombLib.Tests` 565 became 526, `TombLib.Scripting.Tests` 680 (+44 ignored) became 1045 (+9 ignored), TombEditor.Tests
424, WadTool.Tests 7 and SoundTool.Tests 13 are unchanged: 2015 pass against 1689 (326 more, among them the 35 architecture cases that were ignored).
Not part of this note, because they need the stage A agents (NG_Scripter.NET) or the adapter agent: the three stage A items, the ClassicScript
catalog sources, the folding, symbol and semantic token adapters, the `#INCLUDE` link adapter, the stage A half of the regex provider item (the
snapshot half is done) and the consistency tests move; their slots stay empty with a `TODO(phase 2, "<item>", T48 stage A)` naming the item (the
TODOs are at the grammar assets and the feature slots of `ClassicScriptLanguage`, at `NgScripterDiagnosticsSource.CreateStoppedNote`, at the
three JSON catalog services of the regex providers and at the catalog check of `ScriptEngineProfileReader`; the consistency tests move has no
slot in this repository, so no TODO). Counts here are those of the exit commit; the Phase 2 review fixes add tests (decision log). Phase 2 is
closed when those are done.
Closed on 2026-11-22: the open items above are done (the three stage A items in NG_Scripter.NET at `e7443fc`, the adapters, the catalog source,
the regex providers over the stage A data and the consistency tests move), Debug and Release x64 rebuild with 0 errors, and `TombLib.Tests` 526,
`TombLib.Scripting.Tests` 1122 (+9 ignored), `TombEditor.Tests` 424, `WadTool.Tests` 7 and `SoundTool.Tests` 13 pass in both, and the TRNG and TEN
smoke runs pass in both. Measured on the large project of the T13 spike (Release, 673 to 931 line documents, median of 40 keystrokes): a keystroke
costs about 4 ms for the parse and the semantic tokens on a pool thread, under 0.5 ms more for the outline and the folding (they share the parse), and
2 to 3 ms for the links; a single 6,259-line text costs about 17 ms for the parse and the tokens. NG_Scripter.NET got one commit for the
consistency tests move, `0936f4e`, which is in its `develop` now. `TombLib.Tests` has shown one flaky STA test under load
(`TryHandleKeyDownAsync_F12OnSectionHeader_MovesToDefinition`, passes on a rerun, not related to the reference data).
Phase 2 was closed except for the two "Phase 2 follow-ups" below (the compiler-emitted codes and the folding kinds), which waited for the
NG_Scripter.NET compiler-codes branch; the Phase 2 adapters review (decision log) fixed everything else it found, and the follow-ups were done
when that branch reached NG_Scripter.NET `develop` (`d43d28c`), so Phase 2 is closed without exceptions.

#### Phase 2 follow-ups (after the NG_Scripter.NET compiler-codes branch)

Phase 2 was closed except for these two items, which waited for the `../NG_Scripter.NET-codes` branch (the compiler emits the diagnostic codes
and the language service splits its folding kinds). It is in NG_Scripter.NET `develop` (`d43d28c`) and both items are done; their
`TODO(phase 2 follow-ups, "<item>", T48)` markers are removed.

- [x] compiler-emitted codes: switch `NgScripterDiagnosticMapper.GetCode` and `NgScripterDiagnosticsSource.GetStoppedAt` to
      `CompilerDiagnostic.Code` and `CompilerDiagnostic.StoppedAt`, delete the message-to-code mapping the language service does today, and fix
      the `CompilerDiagnostic` initializers in the tests so they carry codes.
      Done 2026-11-22: `NgScripterDiagnosticMapper` reads `diagnostic.Code` (the `GetCode` helper is gone, it would have been a pure forwarder),
      the stopped note reads `ClassicScriptAnalysis.StoppedAt` (a `CompilerDiagnostic` now) and carries its code, the eight test initializers
      carry `DiagnosticIds` constants and the mapper test pins that the code of the compiler reaches the problem and the editor diagnostic (there
      is no TRNG0000 any more). The service tests pass unchanged against the new environment findings (TRNG1003 and TRNG1004 of `Load`, the
      engine-folder and plugin-folder findings and TRNG8001 to TRNG8003).
- [x] folding kinds: in `ClassicScriptFoldingProvider.ToKind` map `Section` to the custom kind "Section", `Continuation` to
      `FoldingRangeKind.None`, `Comment` to `Comment` and `Imports` to `Imports` (today `Region` covers both of the first two).
      Done 2026-11-22: `ClassicScriptFoldingKind` is `Section`, `Continuation`, `Comment` and `Imports` (`Region` is gone); `ToKind` maps them
      so, with the custom kind `FoldingRangeKind.CreateCustom("Section")` (the language service documents its own LSP kind as `"section"`; the
      editor host and the themes see the capitalised one as decided), and the folding tests expect the Section kind for the section ranges.

#### NG_Scripter.NET Core project split (after phase 2, before release 1)

Owner, 2026-11-22: a mechanical split, so the compiler enforces the boundary that the language service may not
reach the emitter. Measured at `d43d28c`: namespaces equal folders and no namespace below `Pipeline` references
`Pipeline` or `Hosting`. Not in scope: separating checks from encoding (the builders do both, as the VB6 port
does; rewriting that risks parity for no user gain) and a deliberate public Core API that would retire the
`InternalsVisibleTo` grant (stage B, below).

- [x] In a worktree of NG_Scripter.NET (never commit in the owner's main checkout): create
      `TRNGScriptCompiler.Core` (`net8.0;net10.0`, the same props) holding `Kernel`, `Model`, `Plugins`,
      `Constants`, `Script`, `Ng` and `Language` with their namespaces unchanged; `TRNGScriptCompiler` keeps
      `Pipeline` and `Hosting` and references Core; the language service references Core, not the compiler;
      Core grants `InternalsVisibleTo` to the compiler, the service and the tests. Architecture tests: Core
      references neither the compiler nor the service, and the service does not reference the compiler. Parity
      51/51 byte-identical, full suite, docs (README, ARCHITECTURE, LANGUAGE-SERVICE, CONTRIBUTING), Opus review,
      then fast-forward `develop`. tomb-gate4: rebuild and test against the new pin (TombIDE keeps referencing the
      compiler and the service; Core comes transitively), update the 0.1 pin row and the phase 10 `Libs/` item
      (three DLLs instead of two).
      Done 2026-11-22: NG_Scripter.NET `600effc..6cbffc5` (`develop`), with the design-audit tests; parity 51/51,
      1935 tests (+9 skipped) on net8.0 and net10.0, coverage 97.22% over the compiler and Core; Opus review, 11
      findings fixed (its `REVIEW_FINDINGS.md`). The service no longer takes the compiler's result types
      (`ClassicScriptAnalysis.From(diagnostics, reachedComposition)` only; TombIDE `43f2242f4`); Layer A allows
      `TRNGScriptCompiler.Core` for ClassicScript.

### Phase 3 - Generic editor host in TombLib.Scripting.Wpf

- [x] Create `TombLib/TombLib.Scripting.Wpf` (new project, `net8.0-windows`, WPF, `Nullable` enabled, tabs;
      references Layer A and CodeKit WPF packages, never `TombLib.Scripting.UI`). Add to the solution.
      Done 2026-11-22: the project references the core `TombLib.Scripting` and the CodeKit WPF packages
      (`Documents.Views.Wpf`, `Editor.Wpf`, `LanguageFeatures.Wpf`, `Markdown.Wpf`); `TombLib.WPF` and `DarkUI.WPF` are added
      with their first use. `EditorHostArchitectureTests` (in `Tests/TombLib.Scripting.Tests/Architecture`) read the project
      file, the restore result, the compiled references (as metadata, like the legacy UI) and the source, and fail on a
      reference to `TombLib.Scripting.UI`, the studio, a language or the engines project, and on a name of the framework types that CodeKit replaced; the
      `TombLib/.editorconfig` comments list the project; the staged `Themes/` folder is untouched.
- [x] `ScriptEditorView` host: AvalonEdit `TextEditor` + CodeKit `EditorDocumentView` + controller factories
      for every provider of the `ILanguageFeatureSet` + `FindBar`. Driven by `IScriptLanguage`. Every slot of
      the feature set (T47b) that is an editor feature has its controller: document highlights, selection ranges (expand and shrink),
      go to type definition, declaration and implementation, range and on-type formatting, document links
      (underline and Ctrl+click), diagnostic tags (unused names faded, deprecated struck through), workspace
      symbols, color presentations (the swatch picker), and inlay hints and code lenses behind settings (phase 8, off
      by default). The server contracts (file operations, workspace folders, will-save, feature refresh and
      synchronization) have no editor control: the studio drives them (save, rename, delete and refresh).
      Done 2026-11-22: `ScriptEditorView` (a `UserControl`) holds the AvalonEdit `TextEditor`, the CodeKit `EditorDocumentView`
      (`DocumentView`, which the studio opens through its coordinator), the `FindBar` over the editor and the
      `ScriptEditingBehaviors` of the language configuration; it is built from an `IScriptLanguage` and a view id, and
      `Attach(documentUri, LanguageFeatures)` creates a `ScriptEditorSession` with one controller for each provider that is
      an editor feature: completion, hover (with the diagnostic under the pointer and its quick fixes), signature help, code
      actions (the light bulb), diagnostics (the controller draws the squiggles and fades `Unnecessary` and strikes
      `Deprecated` text), semantic tokens, definition (Ctrl+click) with type definition, declaration, implementation and
      references, rename, folding, document highlights, selection ranges (expand and shrink), document links (underline,
      Ctrl+click, "Open link"), document, range and on-type formatting, document colors with the presentations of the
      `ColorPresentations` slot, inlay hints, code lenses, inline completions, linked editing and inline values. Those five
      are off by default (`ScriptEditorSettings`, applied live by `ApplySettings`). The commands are methods with no arguments. Not editor controls, so left to the studio: workspace symbols (a palette mode),
      document symbols (the outline, the breadcrumbs and the sticky scroll are items below), call and type hierarchy,
      workspace diagnostics and the server contracts. Tests: `Tests/TombLib.Scripting.Wpf.Tests` (the creation matrix, the
      settings and each controller at work with fake providers; popups are shown in a window outside the screen). The theme
      items below give the view its semantic-token styles (`SemanticTokenStyles`) and Markdown theme (`MarkdownTheme`).
- [x] Language-configuration behaviours from `language-configuration.json`: line editing, comments,
      auto-closing, indentation.
      Done 2026-11-22: `ScriptLanguageConfigurationReader` (core, UI-free) reads the file the language names in its assets and
      never throws (a missing or invalid file gives the default configuration and the reason); `ScriptEditingBehaviors`
      (editor host) installs auto-closing on typing, the indentation strategy of Enter (with comment continuation), paste
      re-indentation and wheel zoom on the editor, and offers the commands as methods with no arguments (line comment, block
      comment, every `LineEditKind`, matching bracket, trim trailing whitespace, zoom in and out); the configuration can be replaced
      at run time. Each language project ships its own file (`Configs/Languages/<Language>/language-configuration.json`, copied to
      the output; ClassicScript copies the file of the language service), and the four "phase 3" notes on the assets now ask only
      for the grammar. Tests: the shipped files in `Tests/TombLib.Scripting.Tests` (comments, pairs, Lua indentation), the
      behaviours on a real editor in the new `Tests/TombLib.Scripting.Wpf.Tests`.
- [x] Margins: bookmarks margin, change markers, folding presenter. Bookmarks persist through
      `BookmarkWorkspaceStore` in `.tide\state` (T46) and have the WinForms toggle, previous, next and clear-all
      commands (clear-all keeps its Yes/No prompt; parity inventory 1b). `.bkmrk` sidecars are not read. Tests:
      toggle, previous and next wrap around, clear-all asks first (persistence across reopen is tested with the
      phase 5 state folder).
      Done 2026-11-22: the view owns a `BookmarkFeature` (CodeKit `BookmarkMargin` left of the line numbers over a
      `BookmarkTracker` on the text area, so the flags follow the edits and survive the rebuild of the session that a rename
      causes) and a `ChangeMarkerFeature` (`ChangeMarkerMargin` over an `UnsavedChangesTracker` that follows the saved text the
      document view reports, so a save, a reload and a reopen move the baseline with no call from the studio). The folding
      presenter was done with the controllers of the host item: `FoldingControllerFactory` installs the folding manager and
      replaces its margin with the chevron margin; the bookmark and change margins are added before it, so the gutter reads flags,
      line numbers, change bars, chevrons. The commands are methods with no arguments, `ToggleBookmark`, `GoToNextBookmark`,
      `GoToPreviousBookmark` (both wrap around and put the caret at the end of the line, as `TextEditorBase` did),
      `ClearBookmarksAsync` and `RestoreBookmarksAsync`, plus `BookmarkedLines` and `ChangedLines`. The store location is the
      application's: `ScriptEditorServices.BookmarkStore` takes any `IBookmarkStore` (the studio passes a `BookmarkWorkspaceStore`
      over `.tide\state`, phase 5; no sidecar is read or written) and `ScriptEditorServices.ConfirmAsync` answers the clear-all
      question, whose text is `ScriptEditorLabels.ClearBookmarksPrompt` (the WinForms text). Tests (23, in
      `ScriptEditorMarginTests`): toggle, next and previous with the wrap, the caret at the end of the line, no bookmark, the edits
      moving the flags, clear-all asking first (no keeps, yes clears, no callback clears nothing, the label), saves in order under the
      document URI, restore on attach, restore after the text arrives, a restore that never deletes what is stored, a restore that
      loses to a toggle, a rename storing under the new URI, a failing store, a real `BookmarkWorkspaceStore` over a temporary state
      folder (the first view saves, the second restores; the reopen test with the real `.tide` is phase 5), the change markers
      against an opened snapshot, the margin order and lifetime.
- [x] Breadcrumbs and navigation history hooks (the workbench owns the history, phase 5).
      Done 2026-11-22: breadcrumbs: a session whose language answers `DocumentSymbols` creates a `SymbolFeature` with one CodeKit
      `DocumentSymbolController` (asks the provider after each edit settles) and a `BreadcrumbsController` that fills the view's
      `BreadcrumbBar` (`ScriptEditorView.Breadcrumbs`, in a row above the editor, collapsed while there is no symbol provider or the
      setting is off; its first segment is the file name; picking a segment selects the symbol, which the library does). The setting
      is `ScriptEditorSettings.Breadcrumbs` (on by default, applied live). The symbol controller is shared, so the sticky scroll
      item below asks the provider once for both. Navigation history hooks: the workbench owns one `NavigationHistory` and puts it
      in `ScriptEditorServices.NavigationHistory`; the view then creates a CodeKit `NavigationHistoryObserver` on the first
      `Attach` and exposes it as `NavigationObserver`, which feeds the history the caret, the edits and the focus of the editor,
      attaches the history to the editor so every go to definition, type definition, declaration, implementation and Ctrl+click
      records the place it leaves, follows a rename (`Attach` with the new URI sets `NavigationObserver.DocumentUri`) and gives the
      workbench what it needs for the phase 5 items: `CreateLocation()` for `BeginBack`, `BeginForward`, `BeginJump` and
      `BeginLastEdit`, `HandleActivated()` for a tab that became the active one, `ReportsTextChanges` so that only the first view of
      a document reports its edits. `ScriptEditorView.ShowLocation(NavigationLocation, focus)` shows a place in the view (selection,
      caret, scroll) for the navigation service; opening the right view for another document is the workbench's. Tests
      (`ScriptEditorNavigationTests`, `ScriptEditorSymbolTests`): the observer exists only with a history and an attach, back
      becomes available after a far move, back shows the place that was left, a go to definition records its jump with no call from
      the studio, a rename moves the observer, dispose detaches it, `ShowLocation` selects and moves; the bar shows and hides, the
      path follows the caret through nested symbols, the settings switch it live, the layout has the bar in its own row.
- [x] Sticky scroll (T47f): `StickyScrollControllerFactory` over the symbol provider (ClassicScript `[Section]`
      blocks, Lua functions, TRX level objects), behind a setting (phase 8). Tests: the pinned headers follow
      the scroll position of a long script.
      Done 2026-11-22: the `SymbolFeature` of the session (see the breadcrumbs item) creates the CodeKit sticky scroll over its
      shared `DocumentSymbolController`: a `StickyScrollStrip` layer in the text view above the caret layer, driven by
      `StickyScrollControllerFactory.Create(editor.TextArea, symbols, strip)` with the library defaults (at most five headers, a
      click on a header scrolls the view to it, a caret under the headers scrolls up so typing is never hidden). The setting is
      `ScriptEditorSettings.StickyScroll`, on by default (phase 8 only surfaces it) and applied live: off disposes the controller,
      which removes the strip, and on builds it again. A scope is the range of a document symbol, so what is pinned is the
      language's choice: the ClassicScript symbol provider answers the `[Section]` blocks and the Lua feature set answers the
      language server's symbols (functions); the TRX and GameFlow feature sets answer no document symbols yet, so they get no
      sticky headers (and no breadcrumbs) until their language item gives them a provider (phase 6, TRX level objects).
      The colors of the strip and the bar are `LanguageFeaturesResourceKeys` brushes, which the theme bridge of phase 4 fills.
      Tests (`ScriptEditorSymbolTests`, over a fake provider and a 360-line script of twelve sections with a function in each): a
      line inside a function pins the section and the function, the headers follow the scroll position through sections and back
      to none at the top, the setting hides and shows the pinned headers live without touching the breadcrumbs, both settings off
      create neither control, disposing the view removes the strip layer.
- [x] Highlighting per D2: TextMate for every language, grammar files checked in next to the language.
      ClassicScript uses the generic grammar from NG_Scripter.NET (mnemonics as any UPPER_SNAKE identifier) with
      exact command, mnemonic and plugin colouring from the language service's semantic tokens on top (T48);
      GameFlow and TRX JSON5 have their own grammars (correct escapes, multi-line block comments, colouring
      while typing); Lua keeps its existing one. `RegexHighlightingRuleSet` is not used. Every rule emits the
      TextMate scope from the scope table in `Themes/README.md` (T31), never a colour. The editor stays hidden
      (or shows the previous frame) until the first viewport is tokenized, which hides the 20-50 ms first-paint
      flash. Tests: a 5k-line script shows no unhighlighted frame; typing colours the typed letters in the first
      frame.
      Done 2026-11-22: each language ships its grammar in `Configs/Languages/<Language>/`: ClassicScript copies
      `classicscript.tmLanguage.json` of the language service (same Content link as its language configuration, never
      duplicated), GameFlow and TRX have their own files, and the Lua grammar moved (`git mv`) from the legacy UI project to
      `TombLib.Scripting.Lua/Configs/Languages/Lua/` (the old highlighter reads the new path; its fallback and the
      `RegexHighlightingRuleSet` classes stay in `TombLib.Scripting.UI` until it is deleted, T23). The "phase 3" TODOs of the four
      `Assets` are gone. The host: `SyntaxHighlightingFeature` over CodeKit `TextMateHighlightingSession` (grammar read once through
      `ScriptGrammarCache`, `ScriptEditorView.Theme` gives the token theme and recolours without tokenizing again; the semantic
      tokens paint over it) and the hide-until-tokenized reveal. Tests: `ScriptGrammarTests` (scopes of each grammar, only scopes
      of the table with the language suffix, no colour in a grammar, multi-line comments, escapes, an unfinished string),
      `ScriptHighlightingTests` (colours reach the text, a 5k-line load and a load with the caret at line 4000 show no
      unhighlighted frame, a small load never hides, typing is coloured in the first frame, a missing grammar shows plain text,
      the grammar cache), and the drift tests `GameFlowGrammarTests` and `TrxGrammarTests` (the keyword lists of the grammar
      equal the definition catalog and the schema). See the decision log.
- [x] Typing latency check for D2 (spike outlier): repeat the D2 measurement on the real host with the generic
      ClassicScript grammar and the semantic tokens on top: at least three runs of 200 keystrokes in the middle of
      a 5k-line script, recording keystroke to final colours (median, p95, max). The spike's generic TextMate
      run had a single 4.9 s stall (median 15.6 ms, p95 36.9 ms). Pass: no keystroke above 250 ms; if the stall
      reproduces, find the cause (a whole-document re-tokenize after an edit, the line-state cache, a GC pause)
      before the generic grammar ships, and record the result here and in the decision log.
      Done 2026-11-22 (`ScriptTypingLatencyTests`, opt-in with `TOMBLIB_SCRIPTING_PERF=1` because it takes 40 s and depends on the
      load of the machine; `TOMBLIB_SCRIPTING_PERF_OUT` names a file for the figures): the real `ScriptEditorView` with the generic
      ClassicScript grammar and the semantic tokens of the language service (TRNG feature set, tokens reported to the synchronization
      target at each keystroke, a throwaway scope style resolver for the measurement), 3 runs (a thread each) of 200 keystrokes after 20 of
      warm-up, in a 5,000-line script at the first blank line after line 2500, the payload and the 25 ms pace of the spike. Pooled over
      the three runs, median / p95 / max in ms, keystroke to final colours painted (the frame after the last of the first frame, the
      grammar tokens of the line and the semantic tokens of that text version): Debug 21.8 / 46.3 / 63.2, Release 15.3 / 37.1 / 85.2.
      Parts (Release): layout done 1.0 / 1.4 / 60 (one outlier), first frame 2.0 / 9.5 / 62, grammar tokens of the line 0.30 / 0.45 /
      8.0, semantic tokens published 6.5 / 17.6 / 69. Pass: no keystroke above 250 ms in either configuration. The 4.9 s stall did not
      reproduce in these six runs. The spike's raw runs say it was not the pipeline: the three slow keystrokes (1.7, 3.6 and 4.9 s) are
      all in one of the seven generic-grammar processes, in the render pass that follows the frame and that no tokenizer touches, while
      the tokenizer answered the edited line in 0.3 ms median there as everywhere; the edited line is re-tokenized alone (the line
      list invalidates the changed lines and the tokenizer stops where the end state matches), so there is no whole-document
      re-tokenize after an edit. The cause is a stall of the machine or the process during that run (the spike ran beside other
      builds), not found in the code; a future regression would show in this test. Figures in the decision log.
- [x] Theme catalog (T31): load `Themes/themes.json` (id, label, `uiTheme` passed to `ColorThemeReader` as
      the kind, path), copy the folder to the output, resolve `include` chains; DarkUI Dark, Black and
      Classic use `defaults.dark`, DarkUI Light uses `defaults.light`, until the user picks a theme. A
      theme that fails to read is logged and skipped, never fatal. Tests: every bundled theme reads without an
      issue; ids are unique; every manifest path exists and every file in the folder is listed or is an
      include base.
      Done 2026-11-22: `Themes/` is content of the project (copied to `Configs/Themes` with the licence files, without the README);
      `ScriptThemeCatalog.LoadBundled(resources, logger)` reads `themes.json` through `ScriptThemeLoader.ReadBundled` into
      `ScriptTheme` entries (id, label, origin, kind from `uiTheme`, the `ColorTheme`, path), in manifest order. `GetDefault(dark)`
      gives the manifest default for a dark application theme (the DarkUI Dark, Black and Classic themes: `tombide.vs15`) or a light
      one (`vscode.light-modern`), then falls back to the first theme of that brightness. A theme that fails to read (a broken
      file, a missing file, an unknown `uiTheme`, a repeated id, a path that leaves the folder, a missing manifest) is logged as a
      warning, left out and listed in `Issues` with the reader's file, line and column; nothing throws. The reader resolves the
      `include` chains. Tests (`ScriptThemeCatalogTests`, 12): every bundled theme reads with no issue, unique ids and labels, every
      path exists and every file is listed or the include base of a listed one (also through several levels), the licences ship and
      the README does not, kinds follow `uiTheme` (Tokyo Night Light), the defaults for dark and light and the fallbacks, include
      chains with the including file winning, Dark Modern inheriting the rules of its bases, a skipped theme with its reason and line.
- [x] Token resolution (T31): resolve each rule's scope through `TextMateScopeResolver` with the active
      theme; Lua through its TextMate grammar plus the language server's semantic tokens (`SemanticStyles`);
      ClassicScript through the generic TextMate grammar plus the language service's semantic tokens (D2, T48).
      Tests: the converted TombIDE themes reproduce the old colours of every category
      in every language (golden values from the old scheme files); for every bundled theme, the ClassicScript
      categories that the old schemes coloured differently (Sections, StandardCommands, NewCommands,
      References, Values, Comments) resolve to at least four distinct colours, and none falls back to plain
      foreground except Values.
      Done 2026-11-23: `ScriptEditorView.Theme` now gives the text of the grammar its colours (the session resolves each scope through
      `TextMateScopeResolver`, as before) and the semantic tokens their styles, with no resolver from the application: the view owns a
      `ScriptSemanticTokenStyleResolver` (`TombLib.Scripting.Wpf.Theming`) that asks the CodeKit `ThemeSemanticTokenStyleResolver` over
      the `semanticTokenColors` of the theme (language selectors included) first, and for a token that no semantic rule styles takes
      the scope that the language gives the token type through the new core interface `ISemanticTokenScopeMap`
      (`IScriptLanguage.SemanticTokenScopes`, a default interface member that is `null` for Lua, GameFlow and TRX; ClassicScript answers
      `ClassicScriptSemanticTokenScopes`) and resolves `[root scope, scope]` through the token rules of the theme. So Lua is TextMate plus
      the semantic rules of the theme, and ClassicScript is the generic grammar plus the language service's tokens through the scope
      table, which any VS Code theme colours. An explicit `SemanticTokenStyles` still wins; no theme and no resolver paint no token. The
      throwaway resolver of the latency test is gone (the 3 runs still pass). The converted themes changed so that the goldens hold: the
      ClassicScript `//` comments take the Comments colour and quoted strings the Values colour, the assignment sign keeps the plain colour
      (no `keyword.operator` rule of Lua leaks into it), the TRX string escapes take the Strings colour, and the semantic rules of the old
      Lua resolver exist (`defaultLibrary` is the Type colour, `global` the Property colour, function and method declarations bold,
      namespace, enum, interface, struct, type parameter, event, decorator and macro, deprecated struck through). SharpLua Classic, Tomorrow
      and Tomorrow Night, which had only a Lua scheme, got ClassicScript, GameFlowScript and TRX rules from their own palettes. Tests (78
      new, in `Tests/TombLib.Scripting.Wpf.Tests/Theming`): `ScriptThemeGoldenTests` (40: the old scheme files' values, extracted to
      `OldSchemeGoldens.json`, against the converted themes: every category of ClassicScript, GameFlow and TRX through the real grammar
      and the host resolver for the four themes that had those schemes, every rule and every token of a Lua sample of the seven Lua
      schemes against the old rules through the same resolver, every semantic category with the modifiers of the old resolver, the
      editor colours), `ScriptTokenResolutionTests` (the six ClassicScript categories give at least four distinct colours and none falls
      back to the plain text, except Values, in each of the 17 bundled themes; NG Center is monochrome by design and is told apart by bold
      and italic; GameFlow and TRX the same for the TombIDE themes; the resolver rules), `ScriptSemanticColoursTests` (in a window: the
      painted colour follows the theme and the next theme, an explicit resolver wins, a language change keeps the theme). See the decision log.
- [x] User themes (T31): a `Themes` folder under the user settings directory; any VS Code colour theme
      `.json` dropped there (or the theme files inside a `.vsix`, which is a ZIP whose `package.json`
      lists `contributes.themes` with `label`, `uiTheme` and `path`) appears in the theme list, read on
      start and on folder change. Invalid files show the reader's issue (file, line, column) in the Options
      page instead of failing. Tests: a dropped JSON theme and a sample `.vsix` both appear; a broken file
      reports its line.
      Done 2026-11-23: `ScriptThemeLoader.ReadUser(folder, extractionFolder)` reads the top level of the folder: every `.json` file is a
      theme (id `user.<file>`, label from the theme's `name` or the file name, kind from the file's `type` or its background, origin
      "Custom") and every `.vsix` is unpacked (its `extension` folder, once for each file stamp, refusing an entry that leaves the
      folder and an archive over 64 MB) and its `package.json` `contributes.themes` entries (`label`, `uiTheme`, `path`, with `%key%`
      labels read from `package.nls.json`, the package's display name as origin) are read like bundled ones, includes included.
      `ScriptThemeService(resources, userFolder, extractionFolder?, logger?, debounce?)` joins the bundled themes (read once) and the
      user's, `StartWatching` creates the folder and watches it (debounced, 400 ms), and `CatalogChanged` is raised on the
      synchronization context of the caller, so the list can follow a dropped, repaired or removed file; the application falls back to
      `GetDefault` when the stored id is gone. A fault is an issue with the reader's file (the included file when it lies there),
      line and column, listed in `Catalog.Issues` and logged; the Options page of phase 8 shows `ScriptThemeIssue.ToString()` rows.
      Tests (`ScriptUserThemeTests`, 12): a dropped JSON theme (labels, kinds, origin, path), an include beside it, a sample `.vsix`
      with two themes, localized labels, an include inside the extension and its kinds, unpacked once and again when it changes, a
      broken file reporting line 3 and its column with the others loading, a fault in an included file naming that file, five kinds of
      broken `.vsix`, a path-traversal entry refused with nothing written outside, files that are no themes and subfolders ignored, the
      service reading both on start, a theme dropped, broken, repaired and removed while watching (event on the caller's thread), and
      dispose stopping the watcher.
- [x] Lua editor: semantic tokens colourizer and signature help through the generic host (the old
      `LuaEditor*.cs` partials are not used by new code; they go with `TombLib.Scripting.UI`, T23).
      Done 2026-11-23: nothing Lua-specific was needed in the host, which is the point: the generic host builds the semantic token coloring
      (`SemanticTokenFeature`, painted over the grammar with the styles of the theme, see the token resolution item) and the signature
      help (`SignatureHelpFeature`: the popup opens on the trigger characters of the provider, refreshes on its retrigger characters
      and leads with the active parameter) for any language whose feature set has the providers, and `LuaLanguage` fills both slots with
      the language server provider. `ScriptEditorLuaTests` (4, a window with the real `LuaLanguage` over a fake server): the tokens
      of the server are painted with the colours of the converted theme (a function declaration in the Method colour and bold, a
      parameter as Variable, a variable of the default library as Type) and recoloured by the next theme, a theme with token rules
      only leaves the grammar colours (the tokens have no style), typing `greet(` opens the signature help with the trigger kind
      "trigger character", `,` refreshes it with the second parameter active, and the command asks the server at the caret. The old
      `LuaSemanticTokenStyleResolver` and `LuaEditor*.cs` partials are not referenced by the host or its tests (the architecture
      rules from the "never use" item still pass). `SignatureHelpFeature.BuildContent` is internal for the test.
- [x] Never use in new code what CodeKit now covers: `TextEditorBase*`, `CompletionData`,
      `TextCompletionWindowStyle`, `PopupShell`, `EditorToolTipPresenter`, `TextSignatureHelpPopupPresenter`,
      `TextWorkspaceEditApplier`, `ContentChangedWorker`, `ContentPersistenceCoordinator`,
      `ErrorDetectionWorker`, `TextDiagnosticsCoordinator`, the per-language editor classes and color scheme
      classes. They stay in `TombLib.Scripting.UI` only until it is deleted at the end of phase 5 (T23).
      Done 2026-11-23: `EditorHostArchitectureTests` fails on any identifier of the list (32 names: the 11 above, `PlainTextEditor`,
      the four language editors and their configurations, `TextEditorConfigBase`, and the color scheme base, config, scheme and provider
      classes) in the sources of `TombLib.Scripting.Wpf` and of `Tests/TombLib.Scripting.Wpf.Tests`, on a qualified name of the legacy
      UI or the studio in either, and on a reference to them in the tests project file (the host's own project file, restore result
      and compiled references were covered by the first step). A guard test keeps the list honest (every name is a type the legacy UI
      declares; no duplicates), and scanner rows prove the new names are found in code and not in comments or strings. See the decision log.
- [x] Verify the current WPF studio still builds and opens a project (T23; mechanical fixes only).
      Done 2026-11-23 at `a5511253d` (the phase 3 branch, `phase3/editor-host`; no fix was needed): `Tomb Editor.sln` Debug x64
      builds with 0 errors, and the smoke scripts of the working folder, copied with their paths pointed at this worktree and a
      `PrintWindow` capture added, open the two projects. TRNG (`SmokeTRNG`, the TRNG preset): the main window, the six tabs, the
      Scripting Studio tab selected, `Script.txt` and `English.txt` opened, the close request handled and the process exited with code 0.
      TEN (`SmokeTEN`, the TEN preset): the same, with `Gameflow.lua` open, the `.API` and `.luarc.json` generated, exit code 0 and no
      `lua-language-server` left behind. The log holds only the first-run warnings that a configuration file is missing and the defaults
      are used. The captures show the old studio's documents without syntax colours in both projects (the TRNG regex scheme as well as
      the Lua grammar, which this phase moved to `Configs/Languages/Lua` and the old highlighter reads there; the file is in the output),
      which was not compared with a build before the phase and is not in the scope of a mechanical fix.
      Checked 2026-11-23 against a copy of the main branch build (the same smoke, a `PrintWindow` capture of each): the main branch build
      shows the same uncoloured text in both projects, so it is not a regression of this branch (the Lua grammar move included). Causes:
      the ClassicScript editor of the old studio colours with `ClassicScriptSyntaxHighlighting`, whose `ParseColor` calls
      `ArgbColor.TryParse`, which reads `#hex` only, and the default scheme (VS15, like NG Center) names its colours in HTML words
      (`SteelBlue`, `Green`); a rule whose colour does not parse stays on the editor foreground (with the Obsidian scheme, which is hex,
      the same build shows the colours). GameFlow and TRX have the same `ParseColor`. The old Lua editor is uncoloured in the main branch
      build too; its cause was not isolated (it is not the grammar path, which the build outputs under `Configs/Languages/Lua`). Both
      predate this branch (the `ParseColor` lines come from the Toolkit migration of the long-lived branch) and go with
      `TombLib.Scripting.UI` (T23); a fix would be one line in each of the three `ParseColor` methods (use `ScriptingColorParser`).
- [x] Editor tests: typing, completion accept, hover, diagnostics squiggles, folding, find bar, undo across
      store edits, zoom, sticky scroll, selection expand and shrink, document highlights and diagnostic tags
      with fake providers.
      Done 2026-11-23: 34 new tests in `Tests/TombLib.Scripting.Wpf.Tests`, beside the ones that already covered selection expand and
      shrink, zoom, sticky scroll and the request-level behaviour of each controller (`ScriptEditorSessionTests`, `ScriptEditingBehaviorsTests`,
      `ScriptEditorSymbolTests`). Typing goes through the text input of the text area and keys through routed key events (`EditorInput`).
      `ScriptEditorCompletionTests` (5): a typed word asks the provider with the text and the caret, a comment and a number ask nothing, Tab
      accepts and replaces the typed word, Escape keeps it, a character the provider names as a trigger arrives as the context of the request.
      `ScriptEditorHoverTests` (7): the new `ScriptEditorView.ShowHoverAsync` (the keyboard way to the hover, see the decision log) shows the
      answer for the caret offset, closes what was open when there is nothing, still shows the diagnostic when the provider fails, drops an
      answer that arrives after the caret moved, cancels the older request, and builds the language's hover and the diagnostic as one
      document. `ScriptEditorRenderingTests` (5) render the text view and compare pixels (`EditorRendering`): a squiggle under the range and
      nowhere else, gone when the diagnostic is, a colour for each severity, the faded and the struck-through tag measured as ink in the text
      band of the range, the document highlights drawn on every occurrence and moving with the caret. `ScriptEditorFindBarTests` (8): next and
      previous step through the matches and wrap, the options narrow them, a broken regular expression is a problem of the bar, replace one and
      replace all (one undo step), F3 and Escape from the editor. `ScriptEditorFoldingTests` (5): the folds are the provider's ranges, a collapse
      hides the lines and the editor reports the range, folds follow the text, a collapsed fold stays collapsed when the folds are read again,
      a failing provider keeps the folds. `ScriptEditorUndoTests` (4): typing, a format with three edits as one step, and an edit that a real
      `DocumentStore` applies through the coordinator and `WorkspaceEditApplier` (what a rename does) as one step between two typed
      characters, in the order it happened. Not covered: the pointer path of the hover, the wheel zoom and the Ctrl shortcuts of the find
      bar, which read the real cursor and the real modifier keys of the machine (their logic is CodeKit's and is tested there).

- [x] Review fixes (phase 3 checkpoint review of `5b8195a34..64b5d116f`, 32 findings; the decision log has the row).
      Done 2026-11-23: plain text is a language (`PlainTextLanguage`, optional assets; a view for it logs nothing and never hides); the
      view binds to its document and coordinator with `OpenAsync` and follows a rename by itself (`DocumentRenamed`), `Dispose` leaves
      the coordinator first, and `Attach` asserts that its URI is the one of the document view; `IScriptEditorCommands` (core) is the
      neutral interface of every command, implemented by the view; `CommentLines` and `UncommentLines` (each line at its own
      indentation, as WinForms) join the toggle; `ScriptEditorSettings` has the editor settings of the old studio (font family and
      size, undo size, word wrap, line numbers, current-line highlight, visual spaces and tabs, autocomplete, live error underlining, the
      four auto-closing switches), all applied live, plus `HoverDelay` live, and the view has `ZoomLevel`, `ResetZoom` and
      `ZoomChanged` for the status bar; a semantic-token scope that no rule of the theme styles keeps the grammar colour (a theme with
      a blank-scope default rule no longer paints over it); the theme service serializes its reads, logs instead of throwing on its
      timer thread, caps the entries and the size of a `.vsix`, unpacks under `Cache\ThemeExtensions` beside the themes folder,
      re-unpacks an extension whose files are gone and deletes the folders of changed or removed ones, and reports a repeated theme id;
      the auto-closing pairs are those of the old editors (no `'` anywhere); `ApplyEditAsync` returns whether the edit was applied
      and `DocumentIdentity` has no default; the language configuration is parsed once for each file; the ClassicScript completion
      offers nothing after `#INCLUDE `. Tests: the new ones are in `ScriptEditorBindingTests`, `ScriptEditorSettingsTests`,
      `ScriptEditorCommandTests`, `ScriptUserThemeTests`, `ScriptTokenResolutionTests`, `PlainTextLanguageTests` and
      `ScriptEditorCommandsContractTests`; an always-on smoke variant of the typing latency check (20 keystrokes, one second); the
      fixed delays of the rendering, language and completion tests wait for the idle dispatcher or a condition. See the decision log.
      Moved to later phases: phase 6 gets the TRX `AutoAddCommas` and the ClassicScript section separators; phase 8 gets the settings
      page for the editor settings above and the `Tidy_*` options of the ClassicScript formatter.
      Counts after the review fixes (Debug x64): `TombLib.Tests` 529, `TombLib.Scripting.Tests` 1259 (9 skipped), `TombEditor.Tests` 426,
      `TombLib.Scripting.Wpf.Tests` 346 (2 skipped, the opt-in latency test and the harness); all green.

Exit: a test window hosts `ScriptEditorView` for each of the four languages with completion, hover,
diagnostics and folding working.

Exit result 2026-11-23 (phase 3 is closed: every item above is ticked; the counts at the end are the final ones): met by
`ScriptEditorLanguageTests` in `Tests/TombLib.Scripting.Wpf.Tests`. For each of ClassicScript (the TRNG dialect), GameFlow, TRX and Lua an
STA test shows a `ScriptEditorView` in a window and checks: completion (Ctrl+Space opens the list and Tab writes the language's text;
ClassicScript also by typing a command), hover (the popup opens and says what the language answers), diagnostics (the diagnostic of the
language reaches the view and its squiggle is drawn under it, measured against a view without diagnostics) and folding (the folds are the
language's and a collapse hides lines). ClassicScript (its diagnostics are the in-process compiler over a project of scripts), GameFlow
and TRX use their real language objects headless; Lua uses `LuaLanguage` over a fake language-server provider. The test found that the
ClassicScript completion provider answered nothing to the requests of the generic host; fixed (decision log). By hand,
`ScriptEditorHarness` (opt-in with `TOMBLIB_SCRIPTING_HARNESS=1`) opens one window with a tab for each language; its editors are unthemed
until the theme bridge (phase 4); with the token resolution item the view colours its text and tokens from a `Theme` alone. Counts at the end
of this step: `TombLib.Tests` 526, `TombLib.Scripting.Tests` 1239 (9 skipped: the rules that wait for later phases), `TombEditor.Tests` 426,
`TombLib.Scripting.Wpf.Tests` 215 (2 skipped: the opt-in latency test and the harness).

Final counts of phase 3 (2026-11-23, on `1.0.0-preview.61`, Debug x64): `TombLib.Tests` 526, `TombLib.Scripting.Tests` 1239 (9 skipped, the
rules that wait for later phases), `TombEditor.Tests` 426, `TombLib.Scripting.Wpf.Tests` 298 (2 skipped, the opt-in latency test and the
harness); all green. Phase 3 is closed: the host is generic and themed, the four languages work in it, and the old studio only builds and
opens a project until phase 5 replaces it.

### Phase 4 - TombLib.Workbench and TombLib.Workbench.Wpf

- [x] DarkUI palette tokens for the theme bridge (phase 0 spike): add `Color_Text_Error`,
      `Color_Background_TextControl`, info and muted-text tokens to every palette; add the tokens Classic lacks
      (`Color_Text_Warning`, `Color_Text_Highlight`, `Opacity_Icon`, a visible `Color_HoveredHighlight`);
      stop the implicit `TextBlock` style from overriding an inherited selected-row foreground (or scope it), so
      selected rows stay readable on Classic. Check Tomb Editor, WadTool and SoundTool on all four themes
      afterwards. Lift the spike's `NickelonyThemeBridge` into `TombLib.Workbench.Wpf`, reinstalled on every
      `ThemeManager.ThemeChanged`, with no fixed colours left.
      Done 2026-11-23: see the decision log (tokens, the opt-in `TextBlockForeground.Inherit`, `NickelonyThemeBridge` with no fixed
      colour; `PaletteTokenTests` and `NickelonyThemeBridgeTests`).

- [x] Create `TombLib/TombLib.Workbench` (`net8.0`, no WPF) and `TombLib/TombLib.Workbench.Wpf`
      (`net8.0-windows`, WPF) (T38; `Nullable` enabled, spaces per the `TombLib/.editorconfig` default). Add project
      references to both in `Tests/TombLib.Scripting.Tests` and un-ignore the phase 4 Workbench architecture rules (they load
      the assemblies by name).
      Done 2026-11-23: both projects, the solution entries, `Tests/TombLib.Workbench.Tests` (net8.0-windows, one shared STA
      WPF host), the project references in `Tests/TombLib.Scripting.Tests` and the six Workbench architecture rules (now
      active, plus a `net8.0-windows` rule for the WPF half). The first real types are the editor focus probe
      (`IEditorFocusProbe`, `EditorKeyScope`), which the key dispatch of the next items builds on.
- [x] `CommandHost` (catalog, runner, operation tracker, undo groups), DI extension, in `TombLib.Workbench`.
      Done 2026-11-23: `CommandHost`, `ICommandContributor`, `AddWorkbenchCommands` and `AddCommandContributor<T>` (see the decision log).
- [x] Key dispatch: window-level `PreviewKeyDown` chain with an editor tier and a global tier; positional
      keys; JSON override store; `BindingsChanged` refreshes surfaces.
      Done 2026-11-23: `WorkbenchKeyBindings` (neutral) and `WorkbenchKeyRouter` (WPF) with the floating-window hook; the surfaces
      refresh on `BindingsChanged` through `WorkbenchSurface` (next item).
- [x] Surfaces: menu, toolbar and context-menu emission with the DarkUI `Menu`, `ToolBar` and `ContextMenu`
      styles and an icon factory (`TombLib.Icons`, plus studio PNG resources); shortcut text from the binding
      service. The emitted toolbar must look like today's toolbar and Tomb Editor's.
      Done 2026-11-23: `WorkbenchSurface` (neutral model), `WorkbenchSurfaceEmitter` and `WorkbenchIconFactory` (WPF); see the decision log.
- [x] Palette: `PaletteHost` with command mode and extension points for more modes; DarkUI themed. The prefixes
      are one table (T47d): `>` commands, none for files, `@` document symbols, `:` line, `#` workspace symbols
      and `edt ` open editors (CodeKit fixes these), `?` reserved by the library for the list of modes, and
      `%` for the Script Catalog (phase 7). Test: no two modes share a prefix.
      Done 2026-11-23: `PaletteModes` (the one table), `PaletteHost`, `PaletteCommands` and `WorkbenchPalettePresenter`; see the decision log.
      The DarkUI look of the popup comes from the theme bridge (item 8).
- [x] `MessageBoxService` over `Toolkit.MessageBox.Wpf`.
      Done 2026-11-23: `IMessageBoxService` (neutral), `WorkbenchMessageBoxService` and `WorkbenchMessageBoxServiceOptions` (WPF; named
      `MessageBoxService` until the phase 4 review, #10, because `TombLib.WPF.Services.MessageBoxService` is another type); see the decision log.
- [x] Theme bridge dictionaries for QuickPick, TreeList, FindBar, completion popup, MessageBox, AvalonDock
      presenter and the change review panel (phase 9); verified on Dark, Black, Light and Classic.
      Done 2026-11-23: see the decision log (the completion popup family, the coverage test, contrast and render checks on all four palettes, three
      Classic text defects fixed, among them the open menu header).
- [x] `AgentBridgeHost` (start/stop, allow rule, approval prompt, snippet copy), off by default.
      Done 2026-11-23: `AgentBridgeHost`, `AgentAllowRule`, `IAgentApprovalPrompt`, `AgentApprovalPrompt` (WPF), `CommandHost.CreateRunner` and `AddAgentBridge`; see the
      decision log (the security rules, and the Microsoft.Extensions pin that the MCP package needs).
- [x] Tests: command availability, key dispatch tiers and fall-through, override persistence, surface refresh
      on rebinding, palette filtering, agent allow-rule enforcement. No former-id or import tests (T30).
      Done 2026-11-23: the tests of each item above plus `Phase4ExitTests` and the exit window; the former-id support of item 4 is removed (T30); see the decision log.

Exit: a test window shows the emitted menu and toolbar in DarkUI style, shortcuts work from an editor and
from a non-editor control, the palette lists commands, and `TombLib.Workbench` builds as `net8.0` with no WPF
reference.
Met on 2026-11-23 (Debug and Release x64 rebuild with 0 errors; every test project passes in both: TombLib.Tests 526, TombLib.Scripting.Tests 1162 (+3 skipped), TombEditor.Tests 446 (+2 skipped: the two D1 host tests of `StudioAvalonDockHostViewTests`, which went inconclusive in a full run until the phase 3 test isolation fix and run in every full run since, 450 passed and none skipped), TombLib.Workbench.Tests 162 (+1 manual harness, inconclusive without its switch), WadTool.Tests 7, SoundTool.Tests 13). `Phase4ExitTests` holds each criterion on one composed window (menu and toolbar in the DarkUI style, shortcuts from an editor and from a non-editor control, the palette listing the commands, one rebinding reaching menu, keys and palette) and checks that `TombLib.Workbench` is `net8.0` with no WPF reference; the architecture rules agree (Workbench `net8.0`, UI-free, no scripting, host or networking reference; the WPF half `net8.0-windows`). The theme bridge is verified on Dark, Black, Light and Classic by contrast pairs and offscreen renders (item 8), which found and fixed the Classic text defects. Tomb Editor, WadTool, SoundTool and TombIDE start and respond with `Microsoft.Extensions.*` 10.0.13 in the shared output (item 9). Upstream gaps for the library owner: `CommandSurfaceEmitter.CreateContextMenu` returns a private `ContextMenu` subclass, so an implicit style misses it (worked around by reference in `WorkbenchSurfaceEmitter`); the QuickPick and FindBar templates draw text as `TextBlock`s that an implicit TextBlock style of the host recolours (a library template could set the foreground on the TextBlock instead of relying on inheritance, or document it: worked around by the two bridge styles); `Nickelony.Toolkit.Commands` and `.Commands.Mcp` raise the shared output to `System.Text.Json`, `System.IO.Pipelines` and `Microsoft.Extensions.*` 10.0.13.

### Phase 5 - New studio skeleton

- [ ] DPI awareness (owner, 2026-11-22): TombIDE becomes per-monitor DPI aware like Tomb Editor. Today
      `TombIDE/TombIDE/app.manifest` says `dpiAware false` / `dpiAwareness unaware`, so Windows bitmap-scales the
      whole window (blurry docks and editors above 100 %). Copy Tomb Editor's setup (`TombEditor/app.manifest`:
      `true/PM`, `PerMonitorV2, PerMonitor, System`; `TombEditor/Program.cs` `SetProcessDpiAwarenessContext`),
      and check that WinForms forms use `AutoScaleMode.Dpi` or `Font` consistently. Fix every TombIDE WinForms
      window (start window, ProjectMaster, level manager, dialogs, the plugin and miscellaneous pages) and the
      ElementHost-hosted studio at 100, 125, 150 and 200 %, and when moved between monitors with different
      scaling; floating dock windows follow their monitor. Tests: none automated; a manual checklist with
      screenshots per scale, run by the owner.
      Code done 2026-11-23 (manifest, Dock layouts, AutoScaleMode.Dpi, scaled DarkTreeView; see the decision log); verified on 100 %, 150 %, 100 % monitors only. Unticked until the owner runs the checklist in `../tomb-gate4-work/DPI-CHECKLIST.md` (125 %, 200 %, dialogs, drag across monitors).

Until the last item of this phase, TombIDE picks the old or the new studio through a temporary switch (below);
from then on only the new studio exists.

- [x] Create `TombIDE/TombIDE.ScriptingStudio.Next` (since renamed `TombIDE.ScriptingStudio`; tabs, `Nullable` enabled, WPF + WinForms for the host
      boundary only). Add `TombIDE/.editorconfig` with tab indentation for `TombIDE*` projects.
      Done 2026-11-23: the project (root namespace `TombIDE.ScriptingStudio`, so the rename touches no file), the solution entry and `TombIDE/.editorconfig`; see the decision log.
- [x] Create `Tests/TombIDE.ScriptingStudio.Tests` (MSTest 2.2.10 like the other test projects, STA helper
      Done 2026-11-23: the project (net8.0-windows, WPF, tabs, `StaTest`) and its solution entry; see the decision log.
      as in `Tests/TombLib.Tests/StaTest.cs`) and add it to the solution; every new studio test goes here.
- [x] TombIDE NLog file (T42): in `TombIDE/TombIDE/Program.cs`, create `TombLib.Utils.Logging` with
      Done 2026-11-23: `Program.Main` starts `TombLib.Utils.Logging` (file `TombIDELog.txt`), `AddStudioLogging` bridges `ILogger` to NLog, `StudioLoggingTests`; see the decision log.
      `writeToFile: true` as Tomb Editor does (`TombLib/TombLib/Utils/Logging.cs` names the file after the
      product, plus `Log.txt`, next to the exe). Add the `ILogger`-to-NLog bridge (T47f; the current studio
      already references `NLog.Extensions.Logging`) and pass it to the document store, file watcher, language
      server providers and every other Nickelony component that takes an `ILogger`. Test: a library warning
      reaches the NLog target.
- [x] Hosting boundary (T27, T40): move the host contract into its own small project (for example
      Done 2026-11-23: `TombIDE.ScriptingStudio.Hosting` (`IScriptingStudioHost`, `IScriptingStudioHostFactory`, `IScriptingStudioProjectSource`), the new studio's host and per-project scope, `GameProjectScriptingSource` and the adapter of the old studio in TombIDE, and the async close of `FormMain`; see the decision log.
      `TombIDE.ScriptingStudio.Hosting`; it references nothing in `TombIDE.Shared`), not into
      `TombIDE.Shared`, which is broken up later: `IScriptingStudioHost` and its
      factory (`Mount(Control, Form)`, `StopAsync`, focus and tab notifications; dialog owner from the hosting
      form handle; no `Form.ActiveForm`), and `IScriptingStudioProjectSource` with every row of the 2.7
      contract table, which TombIDE implements over `IDE` and `IGameProject` (the factory no longer takes
      `IDE`). Today `IScriptingStudioShell` (`Host/`) and
      `IScriptingStudioShellFactory` (`Composition/`) live in the current WPF `TombIDE.ScriptingStudio`, and
      `FormMain` takes the factory in its constructor. Until the deletion step below (T23), the current WPF
      studio's shell implements the new contract through a small adapter.
- [x] TombIDE switch: `TombIDE/TombIDE/Program.cs` (which calls `services.AddScriptingStudioHostComposition()`
      today) registers exactly one studio composition. A setting or an environment variable picks the old
      `AddScriptingStudioHostComposition` or the new `AddScriptingStudioNext` (since renamed `AddScriptingStudio`) only until the deletion step
      below (T23); then `AddScriptingStudioNext` is the only registration. Only one set of IDE automation and
      messenger handlers may subscribe at a time.
      Done 2026-11-23: `StudioSwitch` (environment variable `TOMBIDE_STUDIO=new`, since removed with the old studio) in `Program.Main`; see the decision log.
- [x] `--mcp-relay` check at the top of `TombIDE/TombIDE/Program.cs` `Main`, before WPF initialisation
      Done 2026-11-23: `AgentRelay` and the check at the top of `Main`; `AgentRelayStartupTests` starts the real executable; see the decision log.
      (inactive until phase 9 turns the bridge on).
- [x] Composition root with one `Add<Slice>()` per slice; scoped per opened project.
      Done 2026-11-23: `AddScriptingStudioNext` (since renamed `AddScriptingStudio`) with the slices `AddStudioCommands`, `AddStudioHosting` and `AddStudioLanguages`; see the decision log.
      Rules for the slices to come (phase 4 review #1, #2, #5; the XML docs of `ICommandContributor`, `AddWorkbenchCommands` and
      `AddKeyBindingContributor` say the same):
      - Lifetimes: a slice that lives as long as the application contributes commands through an `ICommandContributor` singleton, which
        receives an `ICommandStateNotifier` in `CreateCommands` and never takes `CommandHost`, the runner or a service that depends on them
        (the host resolves contributors inside its own factory); a slice that lives for one opened project registers with
        `CommandHost.Register(contributor, commands)` when its scope starts and disposes the handle with the scope.
      - Keys: the key catalog is fixed when `WorkbenchKeyBindingsFactory.GetAsync` first runs, so every slice declares the default keys of
        all its commands up front through an `IKeyBindingContributor` singleton, the commands of modules that activate later included.
      - Dispatcher: the root registers the `IUiDispatcher` (`AddScriptingStudioNext`, since renamed `AddScriptingStudio`; captured on the UI thread) and `AddWorkbenchWpf`
        TryAdds the WPF one over `Application.Current`, so there is one registration whichever comes first; the agent bridge refuses to start
        without it (`NoUiDispatcher`).
      - [x] Language labels: the composition root fills `ClassicScriptLabels` (the "file not found" tooltip of the `#INCLUDE` links, English by
            default) from `ILocalizationService` the way `ControlStrings` fills the library labels records, and passes it through
            `BuiltInScriptLanguages.Create` (Phase 2 adapters review #13; `TODO(phase 5, "language labels", T3)` at the
            `ClassicScriptLanguage` constructor). Test: a German label reaches the tooltip of a missing include.
      Done 2026-11-23: `StudioLanguageLabels` and `AddStudioLanguages`; the `TODO(phase 5, "language labels")` in `ClassicScriptLanguage` stays until the ClassicScript module passes the host (the TODO also names the composition root, which now fills the labels). The German tooltip test is `AGermanLabel_ReachesTheTooltipOfAMissingInclude`.
- [x] Project model boundary (T25, 2.7): `ScriptWorkspaceFactory` builds `ScriptWorkspace` from the current
      Done 2026-11-23: `ScriptWorkspaceFactory`, `ScriptEngineProfileCatalog` and `AddStudioWorkspace`; the architecture rule is active; see the decision log.
      project; architecture test that only the allow-listed types reference `IGameProject`, `ILevelProject`,
      `TRVersion`, `.trproj` or `.trlvl` (un-ignore the phase 5 rule in `StudioArchitectureTests`; it scans
      `TombIDE.ScriptingStudio.Next` (since renamed `TombIDE.ScriptingStudio`), the studio project that holds `ScriptWorkspaceFactory`). Tests: a workspace for every game version; the contract table in 2.7
      matches what the factory fills.
      The factory sets `ScriptWorkspace.PluginsFolder` from `IGameProject.PluginsDirectoryPath` (TRNG: the `Plugin_*.script` files live in
      `Plugins\<name>\`, not in the engine folder; with a null or wrong folder every plugin constant is unknown and painted as an error, 700
      tokens on the T13 large project; Phase 2 adapters review #5). Test: the TRNG workspace has the project's plugins folder, a TEN or TR4
      workspace has none. No product code builds a `ScriptWorkspace` before this item, so nothing sets the folder earlier; the Layer A
      tests (`NgScripterPluginsFolderTests`) pin that the folder reaches the build, the diagnostics and the editor.
- [x] `TombIDE.Shared` boundary (T27): architecture test that the new studio references no `TombIDE.Shared`
      Done 2026-11-23: `TombIdeShared_IsOnlyUsedByTheAdapterFiles` is active, plus `LegacyHelpers_AreUsedByNoFileOfTheNewStudio` and `NewStudio_ResolvesNothingOfTombIdeShared`; see the decision log.
      type outside the allow-listed adapter files (`ScriptWorkspaceFactory`, the host composition). In
      particular no `IDE.Instance`, `PathHelper`, `GameVersionHelper`, `SharedMethods` or `DefaultLayouts`:
      script and language file paths come from engine profiles, layouts are studio-owned named layouts.
- [x] Script requests from ProjectMaster (T27): one async host-contract request API ("append level script",
      Done 2026-11-23: `IScriptingStudioRequests`, `ScriptRequestRouter` and the TombIDE relay and legacy translation; the three ProjectMaster callers await it; see the decision log.
      "add level string", "add plugin entry", "add NG string", "level status", "rename level", "plugins
      changed", "external change") replaces the `IDE.ScriptEditor_*` events for the new studio; TombIDE's host
      adapter translates the old events into it until the `TombIDE.Shared` breakup removes them. "Plugins
      changed" replaces `ScriptEditor_ReloadSyntaxHighlightingEvent` (refresh plugin mnemonics in the
      catalog, highlighting and NG_Scripter.NET diagnostics). The ProjectMaster callers await it from async
      handlers (T40). Tests: each request reaches the profile's engine integration or the owning module.
- [x] Settings schema and store (T43): `SettingDescriptor`, `ISettingsRegistry` (modules and languages
      Done 2026-11-23: `TombLib.Workbench/Settings` (descriptors, registry, `JsonSettingsStore`, `SettingsService`) and the studio slice `AddStudioSettings`; see the decision log.
      contribute descriptors), typed `ISettings` access with per-setting change notifications, user values
      in `JsonDocumentStore` files under `<ProgramDir>\Configs` (`DefaultPaths.ConfigsDirectory`) and the
      optional per-project override layer in `<project root>\.tide\settings.json` (T46; shareable, hand-edited);
      flat setting ids as JSON keys; normalisation and upgrades of the new
      format only. Moved here from phase 8 because build on save (phase 6) and layouts need it; phase 8 builds
      the Options UI over it. Nothing old is imported (T30). Tests: defaults when no file exists; a value of
      the wrong type falls back to the default and is logged; project override wins over user; change events
      fire once per changed id; hand edits to the JSON are picked up on reload.
- [x] Workbench view: menu row, toolbar row (on by default, View > Toolbar hides it), docking presenter (per
      D1) with `DarkUIDockTheme`, DarkUI status bar. No activity rail or extra sidebar.
      Hook the floating windows once, through `WorkbenchKeyRouter.AttachFloatingWindows` (section 7). Render the find bar as the CodeKit
      editor view hosts it, and the palette, on Dark, Black, Light and Classic before relying on the theme bridge for them (phase 4 review
      #13; since preview.62 the library text blocks bind their foreground, so the bridge needs no implicit style for them).
      Done 2026-11-23: `WorkbenchView` built by `WorkbenchFactory` (menu row, toolbar row, `StudioDock`, status bar placeholder), View > Toolbar, the floating windows hooked once, the find bar and the palette rendered on all four palettes; a minimal `DocumentSession` (the documents core item stays open); see the decision log.
- [x] Project state folder (T46, T6): one project state service owns `<project root>\.tide`. `state\` goes
      Done 2026-11-23: `ProjectStateService` (`State/`) and the slice `AddStudioProjectState`; see the decision log.
      through `new WorkspaceStateStore(root, Path.Combine(root, ".tide", "state"), policy, new
      WorkspaceStateStoreOptions { HideFolder = true, IgnoreFileContent = "/state/\n", ContainerFolderName =
      ".tide" })` (the options exist upstream since preview.52, T47g): the library gives `.tide` the Hidden
      attribute and writes `.tide\.gitignore` containing `/state/` once, never overwriting it. `settings.json`
      (shareable) sits beside `state\` and the service writes it itself. The marks are applied only by the write
      that creates `state\`, so the service must never create `state\` itself (an existing `state\` folder is
      never marked). A read-only project makes writes fail as results: log once through NLog and carry on.
      Restored
      paths (tabs, bookmarks, explorer) are checked to lie under the project root, or the script folder when it
      is outside the root, before they open or expand; a full-path key to a UNC path is never followed. Tests:
      after the first state write the folder is Hidden and `state\` is ignored; a user-edited `.gitignore`
      survives; a read-only folder logs
      once and throws nothing; a tabs file naming `..\..\x`, an absolute path outside the root and a UNC path
      opens none of them.
- [x] Named layouts and session persistence (T15, T6, 2.6): `DockingLayoutStore` with built-in "Default" and
      "Classic", re-seeded at startup, guarded against delete and overwrite; built-ins seeded with placeholder
      panels (empty-state views) for every T15 pane, which the phase 7 slices replace; View > Layout menu
      (modelled on Tomb Editor's); Reset Layout restores the selected one; named layouts stored globally next
      to the settings JSON; the active name and the per-project arrangement go to `.tide\state\layout.json` and
      `tabs.json` (T46): open tabs, active and pinned tabs, caret and first visible line per tab (neither the
      library nor the sample keeps view state), reference group id and side. A file of another version or with
      damaged text falls back to the default and is replaced; an unreadable file is never overwritten
      (`../LanguageServer/samples/Nickelony.Samples.Wpf/SampleDockState.cs:47-100`). Fold state is not kept in
      release 1 (T47g). When no tab is restored (first open, no tab file, an empty saved list,
      or every saved path missing or rejected), the studio opens the project's main script file (`Script.txt`,
      `Gameflow.lua` or `gameflow.json5`) from `IGameProject.MainScriptFilePath` through the host contract, as
      WinForms does; a missing main file opens nothing and logs a warning. Tests: caret and scroll are restored
      per tab; a damaged `layout.json` falls back to the default layout; an empty session opens the main file;
      a non-empty session opens only the saved tabs; a missing main file opens nothing and logs.
      Done 2026-11-23: `NamedLayoutStore`, `StudioLayoutPresets`, `StudioLayoutService`, `LayoutCommands`, `SessionPersistence` and the stop step of the host; see the decision log.
- [x] Status bar in three zones: left Row/Column, Selected, error and warning counts; centre the argument hint
      box (T10); right build state, server state, the encoding item (T47a), Zoom and Reset. Segments are
      contributed by slices and
      modules through one registration API.
      Done 2026-11-23: `StatusBarService`, `StatusBarView`, `EditorStatusContributor`, `ArgumentHintBox` and `ScriptEditorView.GetSignatureHelpAsync`; the build, server and encoding segments come with their own items; see the decision log.
- [x] Navigation service and `NavigationTarget` (file, range, optional symbol identity), moved here from phase
      7 because navigation history needs it.
      Done 2026-11-23: `NavigationTarget`, `NavigationSymbol`, `NavigationOptions`, `INavigationService`, `NavigationService`; see the decision log.
- [x] Navigation history (T14): one `NavigationHistory` per workbench; `navigation.back` / `navigation.forward`
      commands (Alt+Left / Alt+Right, mouse XButton1/XButton2, the first two toolbar buttons with round arrow
      icons, Edit menu) with availability from the history; the navigation service records an entry before
      every jump; entries survive tab switches and reopen closed files. Tests: back/forward across two files,
      after a file rename, after a close. Also a `navigation.lastEdit` command ("go to last edit location",
      `NavigationHistory.BeginLastEdit`, T47f); test: it returns to the last edit across tab switches.
      Done 2026-11-23: `NavigationCommands`, `NavigationKeyBindings`, `NavigationIcons` and `DocumentSession.RenameAsync`; see the decision log.
- [x] Reference group plumbing (T18, 2.6): `CodeGroup` tracking, reference group creation and reuse,
      position memory, drag-and-drop normalisation. Tests: a lookup never replaces a code tab; opening a file
      while the reference group is active lands in the code group; the group closes with its last tab.
      Done 2026-11-23: `ReferenceGroupService`, `ReferenceTabContent`, `ReferenceUri`, `IEditorGroupPolicy` and the reference group in `layout.json`; see the decision log.
- [x] Documents core: `DocumentStore`, `DocumentViewCoordinator`, `EditorLayout`, `EditorTabCloser` with an
      async save prompt, one `DocumentHistoryTracker`, and one `WorkspaceEditApplier` whose
      `WorkspaceEditApplierOptions` set `OpenOptions` (open documents the store does not track),
      `CommitsUnattachedDocuments` (phase 9 silent-action rule) and `Histories`, so a workspace edit over
      open and closed files is one undo group (`../LanguageServer/docs/DocumentViewsEditsGuide.md`,
      "Undoing an edit across files"). Every call is awaited; nothing blocks the UI thread (section 0 known
      issue).
      Done 2026-11-23: `DocumentSession` (history tracker with an `EditorUndoRecorder` per tab, one applier, `ApplyEditAsync`), `DocumentEditSink`, `DocumentPrompts`, `DocumentCloseConfirmation.ConfirmAllAsync`, `DocumentSaveOrigin`; see the decision log.
- [x] TombIDE exit (T40): `FormClosing` / `IDE.CanClose()` cancels the first close, awaits the async save
      prompt, and closes again when the user agreed. Test: a dirty document blocks exit until answered,
      without a nested message pump.
      Done 2026-11-23: `DocumentExitParticipant` (an `IStudioCloseParticipant` over `DocumentCloseConfirmation.ConfirmAllAsync`), `ExitTests`; see the decision log.
- [x] Documents drafts and autosave (T36): drafts for crash recovery on (`DocumentDraftStore`,
      `DocumentDraftSynchronizer`); `DocumentAutosaver` behind a setting that is off by default. The
      studio's save paths record each save's origin (user, autosave, automation) so build on save can ignore
      the last two. Drafts live in user data, not in `.tide` (T46): `CreateInUserData(projectRoot,
      <user data>\TombIDE\drafts)`. Restore is silent, as VS Code's hot exit: on project open each draft is
      applied to its document, which opens dirty with the draft text, with no prompt and no status bar
      message (owner, 2026-11-22). A draft whose file changed on disk since the draft was taken still opens
      dirty and the external-change prompt decides. Tests: a draft reopens dirty with its text and no prompt;
      saving or reverting removes the draft.
      Done 2026-11-23: `DocumentDraftService`, `DocumentAutosaveService`, `StudioDocumentOptions`, the slice `AddStudioDrafts`, `DocumentSaveOrigin` on every save; see the decision log.
- [x] Documents reload: `FileReloadCoordinator` with `FileWatchSupervisor` (ignores `.tide`, T46), external
      change prompt.
      - [x] Project files changed on disk: the watcher reports the changed paths to the feature set of every ClassicScript binding
            (`(ILanguageFeatureSet).Features.DocumentSynchronization as IClassicScriptProjectNotifications`, `NotifyFilesChanged(paths)`), so
            the include graph, the plugin scripts and the constants are read again and the tokens of the open documents follow (Phase 2
            adapters review #3; `TODO(phase 5, "file watcher", T47f)` at the interface). Test: a file listed in `File=` by another program
            changes the tokens of the open document.
      Done 2026-11-23: `DocumentReloadService`, `IProjectFilesListener`, `LanguageFilesNotifier` (the sub-item), `DocumentPrompts.AskExternalChangeAsync`; see the decision log.
- [x] File encodings (T47a): configure the document store with `NoBomEncodings = [Utf8, Windows1252]` (strict
      UTF-8 first, then Windows-1252; the current WPF studio decodes everything as UTF-8 and must not be
      copied), keep each file's detected format on save (encoding, byte-order mark, line terminators), take the
      new-file format from the phase 0 decision, and add the status bar encoding item with "Reopen with
      encoding" and "Save with encoding" (pattern: `SampleEncodings.cs` and `SampleDocumentFormat.cs` under
      `../LanguageServer/shared/Samples/`). Tests: a Windows-1252 file with accented letters round-trips
      byte-identical when saved unchanged; a UTF-8 file with a BOM keeps it; Reopen with encoding re-decodes;
      Save with encoding converts.
      Done 2026-11-23: `DocumentFormats`, `NewFileFormatPolicy`, `DocumentEncodingService`, `EncodingStatusContributor`, the unencodable question in `DocumentCloseConfirmation`; see the decision log.
- [x] Tab behaviour (T47f): close, close others, close to the right and close saved through `EditorTabCloser`;
      pinned tabs (kept in `tabs.json`); Ctrl+Tab in recently used order through `EditorLayout`; the tab menu
      keeps the WinForms entries (Save, Close, Open Containing Folder; parity inventory 1d). Tests: each close
      rule leaves the right tabs and prompts for dirty ones; pinned tabs survive a restart; Ctrl+Tab visits tabs
      in recently used order.
      Done 2026-11-23: `TabCommands`, `FileCommands` (save, close, close all, for the tab menu), `TabKeyBindings`, `IFileShell`, the tab menu of `StudioDock`; see the decision log.
- [x] Documents recycle bin: a recycle-bin `IDocumentFileSystem` (deletes go to the Windows Recycle Bin, as in
      WinForms; parity inventory section 6), with tests. Written fresh; the current WPF
      `RecycleBinWorkspaceFileSystem` is not a reference (T19).
      Done 2026-11-23: `RecycleBinDocumentFileSystem`, `IRecycleBin` and `WindowsRecycleBin`, the store of the session built over it; see the decision log.
- [x] Legacy session backups: detect old `*.backup` files under the script root and offer the old restore
      prompt once (parity inventory section 12); as in WinForms, the main script file opens after that prompt
      when no tab is restored (session item above).
      Done 2026-11-23: `LegacyBackupRestore`; see the decision log.
- [x] Core commands: new, open, save, save as, save all, close, close all, undo, redo, cut, copy, paste,
      select all, find, replace, go to line, zoom, toggle panes, palette, settings, exit; trim ending
      whitespace (all languages, as WinForms; T47e); go to type definition, go to implementation, expand and
      shrink selection (T47b).
      One chord belongs to one command across both key tiers (phase 4 review #5): `WorkbenchKeyBindings` builds one catalog and
      `WorkbenchKeyBindingsFactory.GetAsync` throws an `ArgumentException` that names both commands when two declarations share a chord.
      `PaletteCommands` already claims Ctrl+Shift+P and F1 (`palette.commands`), Ctrl+P (files), Ctrl+G (`palette.line`), Ctrl+Shift+O
      (document symbols) and Ctrl+T (workspace symbols), so go to line IS `palette.line` and a command of the studio never claims one of
      them. A key that means different things in different places (F2 rename in the editor and in the explorer, Delete, Ctrl+C in a tree)
      is one command built with `FocusDispatchedCommand` (one handler per focus context, unavailable elsewhere so the key falls through to
      the control), or is left to the controls. Test: compose the full set of declarations (every `IKeyBindingContributor` of the studio
      with the palette) and await `GetAsync`; it must not throw.
      Done 2026-11-23: `CoreKeyBindings`, `EditCommands`, `OptionsCommands`, `PaneCommands`, `FileCommands` (new, open, save as, save all, exit) and `KeyCatalogTests`; see the decision log.
- [x] Plain-text documents open, edit, save; dirty prompt on close and on TombIDE exit.
      Done 2026-11-23: covered by the documents suites and the smoke runs; see the decision log.
- [x] Tests: open/save/close/dirty prompt, external change, layout restore, shortcut from any pane.
      Done 2026-11-23: `ShortcutTests` added to the existing suites; see the decision log.
- [x] Last item of the phase (T23): once TombIDE hosts the new skeleton, delete the current WPF
      `TombIDE.ScriptingStudio`, its tests (`Tests/TombEditor.Tests/ScriptingStudio`, plus the
      `TombEditor.Tests` reference to it) and `TombLib.Scripting.UI`; remove the TombIDE switch and the
      architecture-test exemptions; rename `.Next` to `TombIDE.ScriptingStudio` (or keep `.Next` until phase
      10 and rename there, record which; the test project keeps its `TombIDE.ScriptingStudio.Tests` name).
      Nothing it wrote is imported (T30).
      Done 2026-11-23: deleted `TombIDE/TombIDE.ScriptingStudio` (254 tracked files), `TombLib/TombLib.Scripting.UI` (156), `Tests/TombEditor.Tests/ScriptingStudio` (55) and the tests of the legacy UI in `Tests/TombLib.Tests` (46 files, 3 more edited); the switch and the old host adapter are gone; `.Next` is renamed now; see the decision log.

Exit: TombIDE opens a project into the new studio's empty workbench (placeholder panes, plain-text editing
works). The current WPF studio, its tests and `TombLib.Scripting.UI` are gone from the solution (T23).

Exit met 2026-11-23, except the DPI item above (unticked until the owner runs the checklist): TombIDE opens a TRNG and a TEN project into the studio's workbench, a file is edited and saved, the close asks and saves, and a second start brings back the tabs and the layout; the old studio, its tests and `TombLib.Scripting.UI` are gone from the solution. Evidence in the decision log row 'Phase 5 exit'.

### Phase 6 - Language modules

Order (T45): get one engine usable end to end before widening. First the module infrastructure, the TRNG
profile and the ClassicScript module with NG_Scripter.NET diagnostics and build, then pull forward from
phase 7 the Explorer tree, Problems list, Output and Script Catalog core, so a TRNG project can be opened,
edited, checked, built and browsed on the branch (milestone "TRNG usable"; show it to the owner). Then
the remaining modules and phase 7 items. Merge `origin/develop` into the branch at least at every phase
exit so the long-lived branch (T23) does not drift.

- [x] `IStudioLanguageModule` and `StudioModuleContext` (register custom editors, commands, panes, settings
      Done 2026-11-23: `IStudioLanguageModule`, `StudioModuleContext` and `ActiveBinding` (`Languages/`); the activation and the registry are the "Module activation" item; see the decision log.
      page, status segments, build, automation).
- [x] `ScriptEngineProfileCatalog` (T17, T34, Layer D) mapping `TRVersion.Game` to the profile ids of the
      Done 2026-11-23: `ProjectBindingOverride`, the catalog with its selector and logger, `TestProfiles` (test project only), `ProfileCatalogTests`; see the decision log.
      JSON profiles in `TombLib.Scripting.Engines` (TR1/TRX, TR2, TR3, TR4, TRNG, TEN); project-level override
      file `<project root>\.tide\settings.json` (T46; the old "Enable Lua documents" setting is not migrated,
      T30). Replaces
      `ScriptingWorkspaceProfileSelector`. A ClassicScript + Lua profile that stands in for the upcoming
      engine is loaded from the test project only and never ships.
- [x] Module activation per binding; document registry resolves file to language by first match in profile
      Done 2026-11-23: `LanguageBindingRegistry`, `LanguageActivationStep`, `DocumentAccess`, the language of a tab and of a renamed file; `LanguageModuleTests` (activation, first match, shadowing, per-binding feature sets, tab language, rename); see the decision log.
      order (T37).
- [x] ClassicScript module: text and string table editors; commands (add level, new include, open manual,
      Done 2026-11-23: `ClassicScriptModule` with its commands, settings, section separators, `#INCLUDE "` completion and the NG_Scripter.NET project diagnostics wiring; the string table editor is the MVVM item below, so language files open in the text editor for now; see the decision log.
      open link on F5, reindent code; T47e);
      NG_Scripter.NET diagnostics source for the TRNG dialect whichever builder is selected.
      Sub-item (phase 3 exit finding): the file name completion of `#INCLUDE "` that the legacy `ClassicScriptCompletionSessionCoordinator`
      offered (the `.txt` files below the folder of the document, from the path of the document) is not in the generic host; it needs the
      path of the document, so it is a provider slot of this module (the completion provider of the binding, or a second provider for the
      `#INCLUDE` line) with a test that `#INCLUDE "` lists the other scripts. The generic provider offers nothing after `#INCLUDE `
      (phase 3 review), so the module's provider is the only source there.
      Sub-item (phase 3 review, parity inventory section 5): the section separators, a 0.5 px grey line above each `[Section]` header
      (the old `SectionRenderer`, setting `ShowSectionSeparators`, on by default; ClassicScript only). The generic host has no
      renderer for it, so the module adds one over the document symbols and phase 8 surfaces the setting. Test: the line is drawn
      above a section header and not above another line.
- [x] Engine profiles' builders (T33): TR4 `tr4Script`; TRNG `ngScripter` by default and `ngCenter` only when
      Done 2026-11-23: `BuildService`, `ScriptBuilderRegistry` per project over the ClassicScript settings, no engine picker; see the decision log.
      the temporary build-only option selects it (T13); GameFlow `gameFlow2` / `gameFlow3`; no engine picker
      (T12).
- [x] Engine script integrations (T33, T34) in `TombLib.Scripting.Engines`: TR4, TRNG (plus
      Done 2026-11-23: TR4, TRNG, TRX, TR2 and TR3 GameFlow, TEN and the test-only ClassicScript + Lua integration, with golden files for every engine whose old generator had output; see the decision log rows "Engine script integrations".
      `ITrngScriptIntegration` for plugin entries and NG strings), TR2/TR3 GameFlow, TEN (`Gameflow.lua`,
      `Strings.lua`), TRX (`gameflow.json5`; registration is one positional insert into the `levels` array and rename touches the `"title":`
      line only, T41 and the owner decision of 2026-11-23), and a test-only ClassicScript + Lua one. Tests: register, rename and level status on
      open and closed documents; one undo step per request; the ClassicScript + Lua integration edits both
      languages in one request; for every engine whose old `ScriptGenerator` produced output (all but TRX),
      `RegisterLevelAsync` produces the same text and new files for the same inputs (golden files).
- [x] Build on save (T13, D8, T36): after a successful explicit user save (never an autosave or an automation
      Done 2026-11-23: `BuildOnSaveService`, the `<language>.build.onSave` convention, the coalescing; see the decision log.
      save) of any script, include or language file, run the
      builder without stealing focus; coalesce saves (Save All builds once); cancel a running build when a new
      save arrives; result to `ProblemTracker`, the output log model and the status bar (the panes come in
      phase 7). Setting per language (settings model from phase 5). Unavailable while the TRNG build uses the
      old NG_Center compiler (T13): the setting is disabled with a short explanation and saves never trigger a
      build. A locked `Script.dat` (game running) is one Problems entry, never a modal. Tests: build on save is
      off and disabled when `NgCenterBuilder` is selected; an autosave or an automation save never builds.
- [ ] TRNG usable milestone check (T13, T45): when the owner supplies real TRNG projects (0.1), rerun the phase
      Progress 2026-11-23 (not ticked: the owner has not accepted the synthetic corpus, and the NG_Center byte comparison was not rerun): the timings and the real-app check on the synthetic corpus are in the decision log row "TRNG usable milestone check".
      0 T13 comparison on two of them, one large: `CompilationHost` and `Compile` timings, byte comparison
      with `NG_Center.exe` through NG_Scripter.NET's parity method with `DeterministicSeed` set, divergences
      noted against `docs/PARITY-DECISIONS.md`. The spike had no real projects (it used the preset, the fixture
      corpus and a generated 8,358-line project). If none exist by the milestone, record the owner's
      acceptance of the synthetic corpus in the decision log instead. Show the result with the milestone.
- [x] String-table editor rewritten as MVVM over the language library's string-table model; virtualized grid;
      Done 2026-11-23: a second view of the document (`DocumentTextViewBase`), minimal text edits, history of the document, grid-scoped keys, View Code beside; see the decision log row "String table editor".
      undo through the document history; scoped shortcuts; no code-behind logic beyond focus handling.
- [x] GameFlow module: documents, build with version gate, manual.
      Done 2026-11-23: `GameFlowModule`, its settings page, the Help commands, the document symbols of the blocks; see the decision log row "GameFlow module".
- [x] TRX module: documents, schema features.
      Done 2026-11-23: `TrxModule`, its settings, the comma closers, the engine version of the project, the level object symbols and the TRX integration with the positional level registration (owner decision T41; reached from the level forms of TR1X, TR2X and TR3X, and the entry it inserts is the minimal entry of the engine template, not a copy of the last level: phase 6 review #1 to #3); see the decision log rows "TRX module" and "Phase 6 review".
      - [x] `AutoAddCommas` (phase 3 review, parity inventory section 5; old setting on by default, T1M only): with it, the closer that
        typing `{` or `[` inserts is `},` or `],` (the old `Tomb1MainEditor`). It is a behaviour of one language, so it is not in
        `ScriptEditorSettings`: the TRX module replaces the pairs of the TRX language configuration with the comma closers through
        `ScriptEditingBehaviors.Apply` while its own setting (phase 8) is on. Test: typing `{` in a `.json5` view gives `{}` with the
        setting off and `{},` with it on; the caret stays between the brackets.
      - [x] Document symbols (phase 3 sticky scroll and breadcrumbs, T47f): `TrxLanguage` and `GameFlowLanguage` answer no
        `IDocumentSymbolProvider`, so their editors pin no headers and show no breadcrumbs. Give each a provider over its object
        ranges (TRX: the level objects of `gameflow.json5`; GameFlow: the blocks of its script), which also feeds the Outline pane (phase 7).
        Test: a long TRX file pins its level object while the first visible line is inside it.
        Done 2026-11-23: `GameFlowDocumentSymbolProvider` and `TrxDocumentSymbolProvider`, tested through the sticky scroll of the editor host.
- [x] Lua module: the Lua feature set of each binding owns one `LanguageServerFeatureProvider`, started
      Done 2026-11-23: `LuaModule`, `LuaServerWatcher`, the restart command, the setting and the read-only library files; see the decision log row "Lua module".
      lazily (T35); the module supplies the server path through the resource locator, wires the binding root
      as workspace folder (the CodeKit `DocumentSynchronizer` is deliberately not wired: the studio store holds no document that no tab
      shows, the editor view reports the open documents to the provider, and the server watches its workspace files itself; decision
      row "Lua module"), and recreates the feature set for the restart command;
      configuration from the project's `.luarc.json` only (T32; the studio does not call `TENApiService` and
      does not repeat `duplicate-set-field`); library files read-only; no TEN or TRX constants in the module;
      startup failure and missing-server messages; server state status segment per server; events marshalled
      with `IUiDispatcher`.
- [x] TRX + Lua profile (T17, T26): for TR1X, TR2X and TR3X, a TRX binding plus an always-on Lua binding
      (`**/*.lua` under the script folder, no Lua builder); the TRX engine integration; both settings pages.
      Tests: a TRX project opens `.json5` and `.lua` files with their own features; the Lua server starts
      without a `.luarc.json`. TRX's stub layout is not defined yet (T26), so no test assumes TEN's `.API` and
      `.luarc.json` layout for TRX.
      - [x] TRX `engineVersion` (Phase 2 review #8): `TrxLanguage` reports the removed-keyword diagnostics only when its binding has the
        `engineVersion` option, and the bundled `trx.json` cannot carry one because the version is per project. The studio module injects
        it into the options of the TRX binding from the project (the engine version of the TR1X, TR2X or TR3X project), or TRX projects
        silently lose the removed-keyword diagnostics that the old studio always had. Test: a TRX project with a removed keyword shows the
        diagnostic.
- [x] Build (T24) runs every builder of the profile in order into one `ProblemTracker` / output log run;
      Done 2026-11-23: `BuildService` and `build.run`; see the decision log.
      build on save runs the builders whose triggers match the saved file.
- [x] Tests per module: registration, required-file confirmation, build result mapping, Lua start/stop/restart
      Done 2026-11-23: the required-file confirmation landed with the Explorer rename and delete (phase 7, `ExplorerOperationsTests`); the rest was covered in phase 6 (per-module test classes, `MixedWorkspaceTests`, `TrxAndLuaWorkspaceTests`); see the decision log rows "Mixed-workspace suites" and "Explorer".
      with a fake provider, workspace diagnostics for an unopened file (Lua fake provider, TRNG temp project;
      T47c).
- [x] Mixed-workspace tests on the ClassicScript + Lua test profile: both file kinds open with their own
      features; Lua server starts only on first Lua document; Build runs both builders in order; build on save
      runs the builders whose triggers match; one level request through the engine integration edits both
      languages in one undo step; the module registry exposes both settings-page descriptors; the profile's
      catalogs all appear in the Script Catalog; no code path reads a single workspace kind.
- [x] The same suite on the TRX + Lua profile, plus a test-only profile with two Lua bindings (different roots
      and API stubs): each binding gets its own server and settings; files resolve to the right binding; an
      architecture test finds no engine-specific constants in the studio's Lua module (`Languages/Lua`; the Lua library
      keeps the language helpers).

Exit: in the new studio, every language opens with its editor features and builds; Problems data exists
(panes come in phase 7).

### Phase 7 - Feature slices

- [x] Script Catalog prototype first (T18 status note): a throwaway pane on the real catalogs (all ten
      Done 2026-11-23: superseded, not built: the data core already ran on the real catalogs and the view was built on it directly; the traps found are in the decision log row "Script Catalog view". T18 is adjusted there.
      categories, the full mnemonic list, the longest sound rows), docked tall, wide, floating and
      auto-hidden; try the ComboBox, column hiding with row details, copy, search and keyboard use. Write down the traps
      found and adjust T18 in the decision log before building the Script Catalog items below. Show the
      owner if the design changes noticeably.
- [x] Explorer tree: `TreeList.Files` with a custom row with icons (D4); filter; required files marked and
      Done 2026-11-23 (phase 7 first step): required files marked (tooltip) and confirmed, file and folder glyphs instead of D4 images (upstream gap, see the decision log), the quick-open feed is in the "Palette modes" item; see the decision log.
      confirmed before rename or delete (T33); the entry filter hides `.tide` even under Show All Files (T46,
      shared exclusion) and also feeds the quick-open files mode.
- [x] Explorer toolbar (T29): compact icon row at the top of the pane, above the filter box: New File, New
      Folder, Refresh, Collapse All, Reveal Active File, Show All Files (toggle), Open Containing Folder; every
      button is a catalog command with a tooltip and a palette entry. Show All Files off: only files a
      binding of the workspace owns (plus folders that contain them); on: every file under the script root,
      unowned files dimmed and opened as plain text. The choice and the tree expansion are persisted per project
      in `.tide\state\explorer.json` (T46). Tests: toggle changes the tree without losing expansion or
      selection; the filter applies in both modes; `.tide` is never listed in either mode, also when the script
      folder is the project root.
- [x] Explorer file operations: `FileOperationService` + `DocumentFileOperationParticipant` (awaited, never
      blocking the UI thread; messages from `ControlStrings` through `FileOperationMessages` and
      `DocumentFileOperationMessages`, passed to the planner, policy, service, file systems and participant;
      the `DocumentWritableFileTreeFileSystem` gets `new LocalWritableFileTreeFileSystem(messages)` as `inner`,
      and a language switch rebuilds the services and loses their undo history, see the T3 result); inline
      rename and new file/folder; undo. The participant hooks carry bookmarks
      along with renames (`IBookmarkStore.TryRename`) and clear them on delete (pattern:
      `SampleExplorerHooks.cs:145-151`). Test: a renamed file keeps its bookmarks.
- [x] Explorer drag and drop and clipboard.
      Done 2026-11-23: the library coordinator and `TreeListFileClipboard` wired in the view; see the decision log.
- [x] Explorer extras: problem badges; the open-in-Explorer and reveal-active-file commands behind the T29
      toolbar buttons.
- [x] Outline (T21): tree over `IDocumentSymbolProvider` with `LatestRequestGate`; ClassicScript
      groups as WinForms (Sections, Levels, Includes, Defines; auto-expanded; empty groups hidden); click or
      Enter navigates, arrow-key selection does not; follows the caret; keeps expansion and scroll on refresh;
      identity by symbol range, not text; filter; expand/collapse all. Docked as a tab beside File Explorer.
      Done 2026-11-23: `OutlineViewModel`, `IOutlineGrouper`, the shared `Features/Results` tree and the pane; see the decision log row "Outline".
- [x] Search, in-file: `FindBar` wiring in `ScriptEditorView` (Ctrl+F, Ctrl+H, F3); texts through
      `FindBar.Labels` (`FindBarLabels`, from `ControlStrings`).
      Done 2026-11-23: texts from `ControlStrings`, the keys as catalog commands including F3 and Shift+F3; see the decision log row "Search, in-file".
- [x] Search, find in files: Find in Files pane in the bottom group (search and include globs above grouped
      results) through `FileSearch` (include/exclude globs, open buffers); highlighted matches. The exclude
      globs default to `.tide` and `.API` (T46). The grouped results pane is TombIDE's own
      `TreeList` pane (T47g), shared with References and Problems grouping.
      Done 2026-11-23: `FindInFilesViewModel`, the pane, the two commands and keys; the match is not highlighted inside the row (upstream gap); see the decision log row "Search, find in files".
- [x] Search, replace in files with one undo step. No preview in release 1 (T47g): it shows the file and
      match counts and asks for confirmation, as `SampleFindAndReplace.cs:66-72` does.
      Done 2026-11-23: Replace All with the counts and one undo step; see the same row.
- [x] Problems list (T20): one `ProblemTracker` fed by every diagnostics provider, the Lua server and builders;
      Done 2026-11-23: `ProblemsService`, `ProblemsViewModel`, `ProblemsView` (the filters, persistence and file grouping are the items below); see the decision log.
      columns (severity, description, source, file, row) sortable; group by file; Enter or double-click
      navigates. Replaces "Lua Diagnostics".
- [x] Problems filters: scope selector (Current document / Open documents / Entire project), Errors / Warnings
      / Messages toggle buttons with counts, source selector, text search. The Entire project scope has sources
      for unopened files (T47c): Lua through workspace diagnostics, TRNG through `NgScripterDiagnosticsSource`.
      Tests: every toggle combination, counts under filters, scope switching with the active document; an
      error in an unopened include shows under Entire project and not under Open documents.
      Done 2026-11-23: scope, toggles with counts, source and text, grouping by file; see the decision log row "Problems filters".
- [x] Problems persistence and status bar link: choices persisted per project in `.tide\state\problems.json`
      (T46); status bar counts open Problems filtered to that severity. Tests: persistence across reopen.
      Done 2026-11-23: `problems.json`, the status bar counts as links and two commands; see the same row.
- [x] Output: build output as a virtualized list with severity colours from theme resources, clickable
      locations via `OutputLinkScanner`, copy, clear, word wrap, auto-scroll lock.
      Done 2026-11-23: the pulled-forward core plus the severity colours from the editor theme; see the decision log row "Output".
- [x] References: find all references results; rename symbol (Lua today). Results use the shared grouped
      results pane; no rename preview in release 1 (T47g): the rename asks for confirmation with the file and
      edit counts (a `PromptAsync` with validation takes the new name).
      Done 2026-11-23: `ReferencesViewModel`, the pane, `edit.findReferences` (Shift+F12) and `edit.rename` (F2); the confirmation only for a rename that reaches other files; see the decision log row "References".
- [x] Script Catalog core (T18, after the prototype at the top of this phase): catalog loading from the
      Done 2026-11-23: `ScriptCatalogViewModel`, `ScriptCatalogSourceRegistry.Create`, search keys and the grid columns; the current-cell model and the later view items are not done; see the decision log.
      language service's `ReferenceCatalog` through the catalog sources (T48; all ten categories, plugin
      mnemonics merged with their descriptions from the catalog the compiler resolves and marked as plugin
      entries; Moveable and Static slot indices come from the project's own `Objects.h` with the stock list as
      fallback, as the compiler does: decided by the owner 2026-11-23), per-catalog column metadata (header,
      kind identity / number / short text / long text, priority, default Ctrl+C column, has descriptions);
      plain records with a precomputed lowercase search key (no `DataView.RowFilter` and no `_RowString` hack:
      the old filter broke on `[` and `]`); debounced search over every column including long fields; view
      model with selected category, row, current cell and filter. Tests: every category loads; plugin
      mnemonics merged; search matches any column, including `[`, `]` and quotes; no long-text column is ever
      a grid column.
- [x] Script Catalog view: category `ComboBox` with item counts (Ctrl+PageUp/PageDown, mouse wheel over the
      Done 2026-11-23: `ScriptCatalogView` with the category drop-down, the search with links to other categories, the Description toggle, the Open as table button, the footer with the copy hint and the virtualized grid; see the decision log row "Script Catalog view".
      closed box, type-ahead), search box, Description toggle and "Open as table" buttons, read-only
      virtualized `DataGrid` (WinForms headers, sortable, cell selection with full-row highlight, wrapping
      identity cells), footer with count and hints. Tests: switching category resets selection and keeps the
      filter text; mouse wheel and Ctrl+PageUp/PageDown cycle categories; no category name is clipped in the
      drop-down.
- [x] Column priority hiding: measure the shown columns against the pane width (with hysteresis) and hide the
      Done 2026-11-23: `DataGridColumnPriority` and `ColumnPriorityFitter` in DarkUI.WPF (any grid can use them); the Script Catalog is the first user; see the decision log row "Column priority hiding".
      lowest priority first, never the identity column; hidden short values shown in the selected row's
      details (`VisibleWhenSelected`). Generic enough to live in DarkUI.WPF as a `DataGrid` behaviour, so
      Tomb Editor can use it. Tests: at 300 DIP only identity plus one column; at 900 DIP every column and no
      row details; resizing back and forth near a threshold does not flicker.
- [x] Copy (T18): Ctrl+C copies the current cell (including a row-details value); Ctrl+Shift+C copies the
      Done 2026-11-23: Ctrl+C the current column, Ctrl+Shift+C the row, the row menu with a Copy item for each column, raw values; see the decision log row "Script Catalog view".
      row; per-column `Copy <header>` items (long fields included), "Copy row" and "Open description" in the
      row context menu; copies use raw values. Tests: each column copies its exact raw value (including macros
      displayed with break opportunities); "Copy row" is tab-separated; the footer names the column Ctrl+C
      will copy.
- [x] "Open as table": full-width read-only sortable grid tab in the reference split for the current
      Done 2026-11-23: `CatalogTableView` in the reference split, with the same copy; see the decision log row "Script Catalog view".
      category, same copy behaviour.
- [x] Reference descriptions (T18): `IReferenceDescriptionRenderer` with a plain-text implementation (wrap,
      Done 2026-11-23: `ReferenceDescriptionService`, the plain-text renderer, F12 (`edit.lookUpInCatalog`) with the value to flag mapping of the language; the hover-card link is done in phase 8 (`ScriptEditorServices.CreateHoverLink` and `OpenHoverLinkAsync`, a link in the hover markdown of the host, `tide-catalog:`; checked in the real TombIDE, see the row "Phase 8 exit"); see the decision log row "Script Catalog view".
      keep line breaks and indentation, selectable, Ctrl+F inside); the description view lives only in the
      reference split (the pane shows no descriptions, T18); F12 and hover-card link from the editor (with the
      hex/decimal ->
      flag name mapping); inline missing-description messages with the WinForms texts; recorded in the
      navigation history. Tests: F12 on a command opens the right entry; a second lookup reuses the tab; a
      hex value maps to its flag.
- [x] Palette modes (T47d): files (`QuickPick.Files`, with the explorer's entry filter, so `.tide` is excluded),
      Done 2026-11-23: `StudioPaletteModes` adds the files, symbols, by-kind symbols, line, workspace symbols, open editors and Script Catalog modes (the commands mode is the host's); see the decision log row "Palette modes".
      commands `>`, `@` document symbols, `:` line, `#` workspace symbols (Ctrl+T; CodeKit fixes the prefix;
      Lua through the server, ClassicScript through the outline), open editors (`edt `,
      `OpenEditorsQuickPickProvider`) and the Script Catalog on `%` (not `#`, and not `?`, which the library
      reserves for the list of modes; the help mode's name through `QuickPickControllerOptions.HelpModeName`). Tests:
      each prefix opens its mode; no two modes share a prefix.
- [x] Status bar segments: each slice and module registers its segment (problem counts from Problems, build
      Done 2026-11-23: the segments were registered through the phase 5 API as each slice landed (editor position, selection, problem counts as links, argument hint, zoom; encoding; build state; Lua server state); this item adds the language of the active editor and a test that it follows the document; see the decision log row "Status bar segments".
      state from the builders, server state from the Lua module) through the phase 5 API; replace the
      placeholder segments. Tests: segments appear and disappear with the active document's language.
- [x] Argument hint box (T10): fed by the active editor's signature-help provider and caret (ClassicScript,
      Done 2026-11-23: `ArgumentHintBox` was built in phase 5; this item adds the editor theme colours, a width measurement that tests can run at any pixel density, and the missing tests; see the decision log row "Argument hint box".
      Lua via LSP, GameFlow when it gains signature help); left-aligned, no wrap, Consolas bold in editor theme
      colours; current argument underlined; horizontal scroll keeps the current and next argument visible,
      returns to the start on the first argument; no highlight outside arguments; widths from real text
      measurement; empty, not hidden, when there is nothing to show. Tests: index across commas, strings,
      comments and `>` continuation lines; scroll offsets with a long `GlobalTrigger=` signature at 100% and
      150% DPI.
- [x] Empty states for every pane (replacing the phase 5 placeholders); virtualization verified with 10k rows.
      Done 2026-11-23: all seven panes have their own view and an empty state; `PlaceholderPaneView` stays only as the fallback for a pane with no contributor; ten thousand rows verified in the Output, Problems and Script Catalog lists; see the decision log row "Empty states and virtualization".

Every slice above carries its own tests through view models and services (no reflection on private members).

Exit: in the new studio, the "Default" and "Classic" layouts show every T15 pane with real content on a TRNG
and a TEN project.

### Phase 8 - Settings and key bindings

- [x] Options pages follow the settings model from phase 5. Language pages are shown for every language bound
      Done 2026-11-23: the pages are generated from the registry (`OptionsViewModel`); a language page exists only for a language that the workspace binds, because a module registers its settings when its binding activates; see the row "Phase 8 settings, the studio on the shell".
      in the current workspace (T17); there is no per-workspace-kind settings section any more.
- [x] No import (T30): the new settings start from defaults. Old XML settings, shortcut overrides, layouts,
      Done 2026-11-23: `OptionsTests.AProfileFullOfOldConfigurationFiles_...` (an old `ClassicScriptConfiguration.xml`, `TombIDEConfiguration.xml`, a `.bkmrk` and a colour scheme: the studio starts with the defaults and every old file is byte for byte as it was).
      user colour schemes and `.bkmrk` bookmark sidecars are left in place and never read; no import code,
      no former-id table. Bookmarks now live in `.tide\state` (T46) and the old sidecars are not imported, not
      even once; they stay visible as ordinary files under Show All Files. Test: a profile folder full of old
      files starts cleanly with defaults and leaves the old files unchanged.
- [x] Settings design (T30): searchable, grouped settings with per-setting descriptions and defaults, a
      Done 2026-11-23: searchable, grouped, described, with the default shown, the modified marker, reset per setting and per page, the user scope and the project scope (`.tide\settings.json`) for the settings that allow it, the JSON files as the source of truth (a hand edit shows in the window), and a version in the file with a key that this build does not know kept; see the row.
      "modified" marker and reset per setting and per page, user scope plus an optional per-project override
      scope (`.tide\settings.json`, T46) where it makes sense, the JSON files as the single source of truth
      (Options UI and hand edits stay
      in sync), versioned with upgrades for the new format only.
- [x] Shared options shell (T16, T43): a new window in `TombLib.Workbench.Wpf` (D6) with Tomb Editor's
      Done 2026-11-23: `TombLib.Workbench.Wpf/Options` (model, window, control selector, the availability rules and the custom-page slot); see the decision log row "Phase 8 settings".
      look (sidebar page list, GroupBoxes, DarkUI controls, Apply / OK / Cancel), whose pages, groups and
      controls are generated from the registry's descriptors: control per value type and editor hint, page
      tree from each descriptor's category, search over title, description and id, modified marker and reset
      per setting and per page, custom-page slot (Keyboard shortcuts, Theme, Agent bridge), size persistence.
      Tomb Editor keeps its current window until phase 11, so this step must not change Tomb Editor
      behaviour. Tests: a descriptor appears on its page with the right control; search finds it by title,
      description and id; reset restores the default; Cancel discards and Apply writes once.
- [x] TombIDE options on the shell: generated pages per area and language, custom preview group per language
      Done 2026-11-23: `OptionsService` builds the window from the registry; a live preview of the real editor host (one tab for each language of the workspace) sits under the Editor page and under the page of a language; the texts are in the string table; Apply, OK and Cancel as in Tomb Editor; the size of the window is remembered.
      (live, uses the real editor host), localized strings, Apply / OK / Cancel semantics as Tomb Editor.
- [x] Theme picker (T31, moved here from phase 3), page "Editor > Theme": list grouped by origin with a live
      Done 2026-11-23: `ThemeOptionsPage`: the themes grouped by origin (the bundled ones by their origin, then "Your themes"), the automatic line that follows the palette, a live preview in a short script of each language of the workspace, and the problems of the theme files of the user shown on the page; a theme file that the user drops in the `Themes` folder beside the settings file appears at once.
      preview of a short script in each language of the workspace; user-theme read issues shown inline.
- [x] Documents page: "Save files automatically" (off by default, T36) with a short note that it never
      Done 2026-11-23: the page "Documents" is generated from `documents.autoSave` (off by default, T36); its description says that it never starts a build on save.
      triggers build on save.
- [x] Editor settings for the library features (T47b, T47f): sticky scroll, inlay hints and code lenses (the
      Done 2026-11-23: sticky scroll, inlay hints and code lenses are settings of the page "Editor" (the last two off by default); `EachEditorSetting_ReachesTheOpenEditorsAtOnce_...` sets each one and waits for the open editor to show it.
      last two off by default; they show only what the language server sends, which the project's
      `.luarc.json` enables, T32). Test: each setting shows or hides its feature live.
- [x] Editor settings of the old studio (phase 3 review, parity inventory section 9): the page "Editor" surfaces the settings that
      Done 2026-11-23: one set of `editor.*` settings for every language (font, size, undo steps, word wrap, line numbers, current line, spaces and tabs, completion, live errors, the four auto-closing switches, paste reindent, wheel zoom, hover delay), applied live by `EditorSettingsService`; the ClassicScript spacing of the reindent (`classicScript.format.*`, the `Tidy_*` of the old studio) reaches the formatter through the language host; the section separators and the TRX commas were settings already.
      `ScriptEditorSettings` already applies live (font family and size, undo size 16 to 1,024, word wrap, line numbers,
      current-line highlight, visual spaces and tabs, autocomplete, live error underlining, the four auto-closing switches, paste
      re-indentation, wheel zoom, hover delay), one page for every language of the workspace. The studio owns what the host does not:
      the colour theme (the theme picker above), the ClassicScript `Tidy_*` options of the formatter (spaces around `=` and `,`,
      reduced spaces; options of the language, T47e) and the section separators and TRX `AutoAddCommas` of the phase 6 items.
      Test: each setting changes the open editors at once.
- [x] Keyboard shortcuts custom page: list (command, shortcut, scope, changed), search through the shell's
      Done 2026-11-23: `KeyboardOptionsPage` (list, recording box on `KeyChordRecorder`, Assign, Take over, Remove, Reset, Reset all, the classic preset, notes about the command that has the keys and its scope, staged until Apply); the default-binding fixes are the key audit row: the string table keys were bindings of the table control already, F1 is the palette, and F5 and Ctrl+F5 stay in the ClassicScript editor scope (see the row "Key audit").
      box, Press keys box (`KeyChordRecorder`), Assign / Remove / Reset, reset all, scope-aware conflict notes.
      Default-binding fixes: Ctrl+Left / Ctrl+Right, Delete and Ctrl+Delete bound in string-table scope only
      (the editor keeps word navigation and delete); F1 (type first free ID) and F5 (open the `#INCLUDE` link,
      T47e) in ClassicScript editor scope, with the context menu as WinForms. Log any key that changes from WinForms.
- [x] ClassicScript page, temporary compiler switch (T13): "Build with the old NG_Center compiler
      Done 2026-11-23: shown for TRNG projects only, off by default; while it is on build on save is disabled with the reason under it and "Use New #INCLUDE Method" is enabled (while it is off that one is disabled with the reason); the rules are `OptionsService.GetAvailability`.
      (temporary)", off by default, shown for TRNG projects only, labelled as temporary. It changes the build
      only; live diagnostics stay on NG_Scripter.NET. While it is on: build on save is disabled with a short
      explanation, and "Use New #INCLUDE Method" is shown and applies (NG_Center only); while it is off, "Use
      New #INCLUDE Method" is hidden or disabled. It starts at its default (T30). The option is
      removed in phase 10 after the NG_Scripter.NET parity sign-off.
- [x] Tests: round trip, upgrade from an older version of the new JSON format, old XML files ignored; the temporary
      Done 2026-11-23: `OptionsTests` and `OptionsViewModelTests` (the round trip, a file of an older form, the old files left alone, the switch rules); the selection of `NgCenterBuilder` by the switch was tested in phase 6 (`BuildTests`).
      switch selects `NgCenterBuilder`, disables build on save and toggles the "Use New #INCLUDE Method"
      option's availability.

Exit: every setting and shortcut is editable in the Options window, survives a restart through the JSON
files, and a hand edit of a JSON file shows up in the window.

### Visual pass (between phase 8 and phase 9)

A dedicated pass over the visual defects of the studio that the audit `../tomb-gate4-work/UI-AUDIT.md` found (51 defects, 7 root causes, an
ordered fix plan; before and after captures in `../tomb-gate4-work/ui-pass`, the rerunnable probe in `../tomb-gate4-work/uiprobe`). One row per
step of the fix plan; each step is its own commit with its tick and, where a design is chosen, its decision-log row. Steps 1 to 7 and the
TombIDE parts of 8 to 10 are done on preview.66; the rows that need preview.67 of the libraries say so. Rules: no hard-coded colour (every
brush is a theme resource or a palette token), every text through the localization service, and a helper that Tomb Editor can use goes in
`TombLib.WPF` or `DarkUI.WPF`.

- [x] V1 (RC1) Package colours: the Dark or Light file of each package is merged under the bridge for the palette (Dark and Black: Dark; Light and Classic: Light) and swapped on a palette change; `MarkdownRenderer*` and `ChatTranscriptView*` map to palette tokens; the coverage test proves that an unmapped key takes the variant of the palette. Audit rows 1, 4, 5, 7, 8, 12.
- [x] V2 (RC2) A runtime theme change reaches the hosted WPF tree (a helper in `TombLib.WPF`; root foreground). Audit rows 13, 14.
- [x] V3 (RC3) The local TextBlock styles are based on the DarkUI style; the fixed brushes are gone (Options selection, navigation icons). Audit rows 33, 34, 47, 49, 51.
- [x] V4 (RC4) The CodeKit editor look is adopted completely: `EditorGutter.Apply`, the margin order, scrolling below the last line. Audit row 11.
- [x] V5 (RC5) One severity and kind icon source for Problems, the status bar, the Explorer badges, completion, the result trees and the breadcrumbs; the red triangle is replaced. Audit rows 3, 9, 24, 30, 32, 36, 40, 45.
- [x] V6 Problems pane: Code column, severity icons, column order, flat filter toggles with icons and counts (improves on the spec). Audit rows 24 to 28.
- [x] V7 Status bar redesign in the style of VS Code: one flat item style, icon and count pairs, 22 px. Audit rows 40 to 44.
- [x] V8 Tabs: tool-window tab contrast now; the document tab D (editor background, accent stripe, dimmed in an unfocused group; owner choice) with the preview.67 template keys. Audit rows 19 to 23.
- [x] V9 Find bar: a subtle checked toggle now; the flat find bar with icon toggles comes with preview.67. Audit rows 15 to 18.
- [ ] V10 The remaining audit items: empty states, trees, Explorer, palette, menus, toolbar, Options, small polish. Audit rows 29, 31, 35, 37, 38, 39, 46, 48, 50.
- [x] V11 Adopt preview.67: move the pin, adopt the new keys and APIs, take the library icon set if it is better, remove the bridge workarounds that the library covers.
- [ ] V12 Verify: the probe in the four palettes (at startup and switched at runtime), 150 % DPI, the contrast of body, hover and tab text at least 4.5:1, the "Fixed in" column of the audit.

### Phase 8 review (review-phase8.md of 2026-11-23: 27 findings, 0 blockers; fixed in this order, one tick per commit, the finding numbers are in the commit messages)

- [x] R27 Finding 27: the flaky `BuildTests.BuildOnSave_BuildsAfterAUserSave_...` (the assertion names the outcome and the reason now; the cause is recorded in the decision log).
- [x] R1 Findings 1 and 6: the previews of the Options window live as long as the window, not until they are unloaded; the elements in the page models are the open part of finding 6 (see the decision log). Finding 6 stays open (see the decision log); finding 1 is fixed.
- [x] R2 Finding 2: a stored theme that is missing is no change, and Apply keeps the choice.
- [x] R3 Finding 3: the project scope stores a value that equals the value of the user.
- [x] R4 Finding 4: the user scope says that the project file overrides a setting.
- [x] R5 Finding 5: the font list follows a switch of the scope and a stored name that differs in case.
- [x] R7 Finding 7: a theme that is dropped while the window is open appears in the list (and the test drops one).
- [x] R9 Finding 9: the side bar names Shift+Alt+R; the host key outside the studio is recorded.
- [x] R10 Finding 10: Go to Definition is a command of the editor slice with a fallback hook that the catalog implements.
- [x] R13 Finding 13: a closed game script that gets a character Windows-1252 cannot store leaves no hidden unsaved document.
- [ ] R8 Finding 8: the `Ctrl+K` chords through the real exe (smoke) and a studio-level test.
- [ ] R14 Finding 14: the draft path and the undo case of the Windows-1252 selector are tested.
- [ ] RN Nits: the two CS8604 warnings of `BuildService.cs` and the cheap ones; the rest recorded as deferred.

### Phase 9 - IDE automation and agent bridge

- [ ] TEN API on project open (T45, release-1 requirement): ProjectMaster checks a TEN project for `.API` and
      `.luarc.json` in the script folder and generates them through `TENApiService` when missing (not
      silently overwriting an existing `.luarc.json`), so projects created before `TENApiService` existed keep
      the API completion the current studio gave them by injecting at start-up. The studio itself still never
      generates stubs (T32). Tests: a TEN project without `.API` gets it on open; an existing `.luarc.json`
      is left unchanged.

- [ ] Automation slice: every level request listed in 1.3 and the phase 5 request API goes through the host
      contract (T27) to the profile's `IEngineScriptIntegration` (T33) and `WorkspaceEditApplier`, for open
      and closed files, one undo step per request. Level status is a direct query with a typed result, never
      `IDE.Instance.ScriptDefined` / `StringDefined`. Finishing rules as WinForms (parity inventory section
      10, silent actions): a file that was not open is saved and released (`CommitsUnattachedDocuments`); a
      file that was open but clean is saved; a dirty open file keeps the change unsaved; the active tab stays
      active; the sidebar "Scripting Studio" button flashes through the "external change" request. These saves
      are automation saves and never trigger build on save (T36).
- [ ] "Plugins changed" request: refresh plugin mnemonics in the Script Catalog, highlighting and the
      NG_Scripter.NET diagnostics run.
- [ ] Release archive (T46): `GameArchiveServiceBase` skips any `.tide` path, one line that guards a future
      change to its folder lists (today it takes only named engine subfolders, so a `.tide` at the project root
      never ships). TEN's `.API` and `.luarc.json` keep shipping in release ZIPs as they do today
      (`TombEngineArchiveService.cs:13-33`, owner 2026-11-22); TRX ships neither. Test: an archive of a project with a `.tide` folder
      does not contain it, also when the script folder is the project root.
- [ ] Remove the dead `IdeScriptingMessageBridge` / `IdeScriptingLifecycleService` from `TombIDE.Shared` once
      nothing references them.
- [ ] Agent bridge: allow-list of commands (open file, read active document, list problems, build, find in
      files, go to, propose change through `CodeKit.Editor.Commands` with user review); approval prompt;
      settings page; agent config snippet; `--mcp-relay` relay mode active.
- [ ] Tests: each automation request against closed, open-clean and open-dirty files (finishing rules
      above); a silent edit of a closed Windows-1252 file keeps its encoding (T47a); agent rule refuses
      non-listed commands.

Exit: adding, renaming and checking a level from ProjectMaster and installing a TRNG plugin edit the right
files on TR4, TRNG, TR2, TR3, TRX and TEN projects with the target files open and closed, and the agent bridge
runs an allow-listed command from an MCP client.

### Phase 10 - Parity, polish, switch-over

Parity pass against `SCRIPTING-STUDIO-PARITY-INVENTORY.md`, one checkbox per inventory section. Each row is
reproduced or covered by a decision in the log (T19); record exceptions in the log, not in the inventory.

- [ ] Parity 1: menus.
- [ ] Parity 2: toolbar.
- [ ] Parity 3: keyboard shortcuts.
- [ ] Parity 4: panes and tool windows.
- [ ] Parity 5: editor features per language.
- [ ] Parity 6: file explorer.
- [ ] Parity 7: find and replace.
- [ ] Parity 8: build and compile per game version.
- [ ] Parity 9: settings.
- [ ] Parity 10: IDE automation.
- [ ] Parity 11: string table editor.
- [ ] Parity 12: other user-visible behaviour (session restore, prompts, status bar, about).
- [ ] Mixed-workspace scenario on the real upcoming engine once D9 is answered (or the test profile until
      then): create a project, edit both languages, build, add and rename a level from TombIDE.
- [ ] Visual pass against the WinForms studio (placement and behaviour, T19) and Tomb Editor's WPF build
      (same docking, toolbar, menu and status bar look); the mockup for intent only (T22); DarkUI tokens rule; Light and Black themes; 100%, 150% and
      200% DPI. Record findings and fixes in a table appended to this phase (screen, issue, fix commit); pass =
      no open row.
- [ ] NG_Scripter.NET parity sign-off on real projects; then remove the temporary build-only NG_Center
      option (T13) and ask the owner whether the NG_Center compiler (`NgCenterBuilder`) stays at all or is
      deleted; turn build on save on by default for TRNG.
- [ ] Keyboard and accessibility pass: tab order, access keys, focus visuals, screen reader names on icon
      buttons. Record results in the same table; pass = every pane and dialog reachable and operable by
      keyboard alone.
- [ ] Performance pass: large `script.txt`, large Lua workspace, explorer with many files; no UI freezes over
      100 ms during build, search or file operations. Record timings in the same table.
- [x] Rename `.Next` to `TombIDE.ScriptingStudio` if not done in phase 5 (its tests already live in
      `Tests/TombIDE.ScriptingStudio.Tests`, phase 5).
      Done in phase 5 (2026-11-23), with the deletion of the old studio.
- [ ] Merge the long-lived branch to master only after this phase's parity and sign-off items pass and the
      owner agrees (T23).
- [ ] Remove `CustomTabControl.dll` reference, duplicated `NativeMethods`, unused resources.
- [ ] Update project READMEs (they still mention a removed `TombLib.Scripting` dependency and a missing
      stabilization plan file).
- [ ] Shutdown under load: in the 2026-11-22 adapter fix wave TombIDE sometimes did not exit within 30 s of the
      main window's close request in the TRNG smoke run (3 of about 10 runs, only while the machine was busy
      right after builds and tests; 6 of 6 idle runs exited in time with code 0, and the current studio does not
      construct the new ClassicScript features). Reproduce under load; if it hangs, capture `dotnet-stack` of the
      stuck process and fix the cause.
- [ ] Clean-up of the working folders outside the repositories: delete `../tomb-gate4-work` (working files of
      this plan), `../tomb-gate4-sources` (downloaded reference sources, 0.1) and the spike worktrees
      (`../tomb-gate4-d1`, `-d2`, `-ui`; `../tomb-gate4-develop` is the WinForms baseline and goes last), and
      remove any NG_Scripter.NET worktree that is left.

- [ ] Nickelony binaries for the release (T44): switch from the local preview feed to the compiled Nickelony
      DLLs committed under `Libs/` (same version for all, T39), so the repository builds without
      `../LanguageServer`; update `ExternalResources.md` (version, inclusion method `*.dll files`, and the
      licence each library's `LICENSE` states). NG_Scripter.NET follows (T48): pin a tag of the sibling
      repository and commit its compiled DLLs (`TRNGScriptCompiler`, `TRNGScriptCompiler.Core` and
      `TRNGScriptCompiler.LanguageService`, `net8.0`) under `Libs/` the same way, with `scripter_constants.txt` and the reference data next to them,
      so the repository also builds without `../NG_Scripter.NET`. Exit check: a clean clone without either
      sibling repository restores and builds.

Post-release candidates from the sample review (T47; not release-1 work, so no checkboxes): word completion
from open documents, the quick-fix row in the diagnostic hover, document colors and color presentations, split
editor, preview tabs from an explorer single click, untitled documents, compare with saved and compare two
files, inline review of outside writes, re-indent on paste, go to matching bracket, bracket pair colors,
indentation guides and a status item, character marks, overview ruler and minimap, taskbar progress,
middle-mouse and double Shift gestures, fuzzy explorer filter, Lua `require` and GameFlow `LEVEL:` link
providers and a ClassicScript inlay hint provider.

Later, after release 1 (T48 stage B; not release-1 work, so no checkboxes): ClassicScript completion, hover,
signature help (and the argument hint feed), go to definition (`#DEFINE`, plugin ids, NG string arguments), next
free index and rename of a `#DEFINE` on the language service, replacing the moved TombIDE regex providers behind
the same `ILanguageFeatureSet` slots and verified against WinForms (TR4 stays minimal, D14); then a stdio LSP server over the neutral layer
(`TRNGScriptCompiler.LanguageServer`) and a VS Code extension (grammar, `language-configuration.json`, client).
Revisit TombIDE talking to that server out of process through `Lsp.Provider` like Lua, and
`Nickelony.Lsp.Server` (`../LanguageServer/IDEAS.md`).
Deferred (owner, 2026-11-22): scheduled only by an owner decision, prioritised by TRNG-CE's ClassicScript support.
Its design, decided so far:
- Server: a `TRNGScriptCompiler.LanguageServer` project maps the service's types to `Nickelony.Lsp.Protocol`
  types in one place; the JSON-RPC hosting comes from a small `Nickelony.Lsp.Server` package in
  ../LanguageServer that shares the framing with `Nickelony.Lsp.Client` (the server-side capability and legend
  types live in `Lsp.Client/Handshake` today). A conformance test drives the server through
  `Nickelony.Lsp.Client` over the same fixtures as the in-process service and requires identical results.
- The language service keeps its own small result types (positions, ranges, symbols, folding, links, tokens) and
  takes no CodeKit or `Lsp.Protocol` dependency: a package reference would tie NG_Scripter.NET to TombIDE's
  preview `NickelonyVersion` in the shared output, pull Toolkit packages into the compiler repository and
  allocate per token. Revisit adopting `CodeKit.Text` positions and ranges only once CodeKit's API is locked
  (T44).
- Core API: a deliberate public API of `TRNGScriptCompiler.Core` (catalogs, resolver, include walk, comment
  rule, define evaluator) replaces the service's `InternalsVisibleTo` reads. The compiler's analysis stays
  in the compiler; the service consumes its results (resolved `#DEFINE` values, declared plugin constants)
  and never re-derives them. The define evaluator replaces NCalc in TombIDE.
- Design-audit items left for stage B (`../tomb-gate4-work/reports/design-audit-service.md`): name
  classification through `ConstantCatalog` and the resolver (areas 3, 10, 11), an `[Options]` command table
  owned by the compiler (4b), help text generated from the VB6 help files (4d), the compiler recording which
  diagnostic stopped the analysis (9), one shared input reader and one shared include helper (1, 2), the include
  section context and the define values (12b, 12c). A test that the forgiving parser and the compiler agree on
  section boundaries and include targets over every fixture comes first.
- Translation-ready compiler messages (templates keyed by code with arguments) were considered and dropped
  (owner: not needed); `CompilerDiagnostic.Message` stays the English text of the VB6 log.

### Phase 11 - Tomb Editor reuse (separate track, optional)

- [ ] Map `TombEditor/Command.cs` (about 2.5k lines) onto `TombLib.Workbench` command descriptors; keep its
      existing hotkey settings through former ids or an import.
- [ ] Command palette in Tomb Editor.
- [ ] Move Tomb Editor's Options window onto the shared options shell (T16, T43): declare a descriptor per
      option and back them with an `ISettingsStore` adapter over Tomb Editor's existing `Configuration`, so its
      settings file and values stay as they are; gains search, size persistence and a Keyboard shortcuts page.
      Verify every option still loads and saves the same `Configuration` values. WadTool has its own copy of the option model
      (`WadTool/Features/Dialogs/Options/OptionsModels.cs`); move it onto the shell in the same step or record
      why not.
- [ ] Agent bridge in Tomb Editor with level-editing queries and actions (selection, rooms, objects) and a
      viewport capture query returning an image; undo groups per agent run.
- [ ] Replace `ScriptingUtils.GetAllFunctionNames` with the Lua library extractor.
- [ ] Owner questions from the Phase 2 review (nothing is blocked; the answers decide small code changes):
      - What `ProductVersion` strings do the TR2 and TR3 GameFlow compilers report, and the TR3 engine executables the version gate reads
        (`2.0`, `2.0.0.0` or a comma form)? `GameFlowBuilder` reads the numeric parts, so the form should not matter, but the old studio
        compared the string (a `2.0` string chose the classic compiler there).
      - Does the `package.path` of Tomb Engine root at the Scripts folder? `TombEngineFunctionNameExtractor` resolves a `require` relative to
        the including file, as `ScriptingUtils.GetAllFunctionNames` did; if the engine roots at Scripts, `require("Levels.Shared")` from
        `Scripts/Levels/X.lua` means `Scripts/Levels/Levels/Shared.lua` for us and the functions of the file the engine really loads are missed,
        in both the old and the new code.
      - Does NG Center accept the 30 moveable slot names that the WinForms Reference Browser listed and the stock `Objects.h` of the compiler
        lacks (LOCUST_EMITTER, FISH_EMITTER, KAYAK, KAYAK_LARA, CUSTOM_SPRITES, BRIDGE_TILT3, BRIDGE_TILT4, BRIDGE_CUSTOM, ROBOT_CLEANER,
        ROBOT_STAR_WARS, MECH_WARRIOR, MECH_WARRIOR_LARA, UW_PROPULSOR, UW_PROPULSOR_LARA, MINE_CART, MINE_CART_LARA, NEW_SLOT5 to NEW_SLOT18)?
        If it does, the stock list (NG_Scripter.NET `default-slots.json`) or the project layout is incomplete; if not, the removal stands
        (decision log, Phase 2 adapters review #4).
- [ ] Optional: embed `ScriptEditorView` with the Lua language in the event set editor for script arguments or
      a level script pane.

## 6. Old-to-new map (for deletions)

| Old | New |
| --- | --- |
| `TombLib.Scripting.UI/Bases/TextEditorBase*` | `TombLib.Scripting.Wpf/ScriptEditorView` + CodeKit |
| `TombLib.Scripting.UI/Documents/*`, `Diagnostics/*Worker*` | CodeKit Documents, LanguageFeatures controllers |
| `*/Highlighting/ColorScheme`, `SyntaxHighlighting`, `*ColorSchemeProvider` | theme JSON + `CodeKit.Themes` + grammar/rule files |
| `*/Configs/TextEditors/ColorSchemes/*`, `TombLib.Scripting.Lua/Configs/TextEditors/Themes/*`, `LuaTheme*` | `TombLib.Scripting.Wpf/Themes/` (already converted, T31) |
| `*/Writers/*` | language edit helpers used by the engine integrations (snapshot -> edits) |
| `TombIDE.Shared/SharedClasses/ScriptGenerator`, `ScriptGenerationResult` | `IEngineScriptIntegration.RegisterLevelAsync` per engine in `TombLib.Scripting.Engines` (T33, T34) |
| `*/Compilers/*` | `IScriptBuilder` implementations |
| `ScriptingStudio/Controls/EditorDocumentController*` | `Documents/DocumentSession` |
| `ScriptingStudio/Shell/*`, `Workbench/*`, `Composition/*` | `Hosting/`, `Composition/`, `Workbench/` |
| `ScriptingStudio/UI/UICommand*`, `ToolStrips/*`, `CommandSurface/*` | `Commands/` + `TombLib.Workbench` |
| `ScriptingStudio/WorkspaceProfile/*` | `IStudioLanguageModule` + `ScriptEngineProfileCatalog` (T17) |
| `ScriptingStudio/Workbench/ScriptingMessageService`, `Services/*`, `*AutomationProvider` | `Automation/` |
| `ScriptingStudio/FileExplorer/*` | `Features/Explorer` |
| `ScriptingStudio/FindAndReplace/*` | `Features/Search` + `FindBar` |
| `ScriptingStudio/DocumentOutline/*` | `Features/Outline` |
| `ScriptingStudio/ClassicScript/Reference*`, `Navigation/*` | `Features/ScriptCatalog`, `Features/References` |
| `ScriptingStudio/Build/*` | `Features/Output` |
| `ScriptingStudio/Diagnostics/*`, `TombLib.Scripting.UI/Presentation/TextDiagnostics*` | `Features/Problems` |
| `ScriptingStudio/Lua/*`, `Messaging/Lua*` | `Languages/Lua` |
| `ScriptingStudio/Editors/ClassicScript/StringEditor`, `Workspace/StringEditorWorkspaceView` | `Languages/ClassicScript/StringTable` |
| `ScriptingStudio/Settings/*`, `ConfigurationCollection` | `Features/Settings` + `JsonDocumentStore` |

## 7. Gotchas

- Do not reach into `IGameProject`, `TRVersion` or project files from a feature, module or library "just this
  once". Add the need to the contract table in 2.7 and read it from `ScriptWorkspace` (T25).
- Commands bound to menus, keys or the palette must take no arguments. Use `CommandDescriptor.Preset` or
  collect input in the view model before calling the runner. Commands must not open dialogs.
- `DocumentFileOperationParticipant` steps run on a pool thread; never call them synchronously from the UI
  thread.
- `TreeList.Wpf` rows render glyph text; icons need a custom row template (D4).
- LSP provider events arrive on background threads; marshal with `IUiDispatcher`.
- `Lsp.Lua` serves `file` documents only (no untitled Lua documents) and sends `trustByClient: false`.
- LSP positions are 0-based, AvalonEdit lines and columns are 1-based. CodeKit uses zero-based UTF-16 offsets.
- One answerer per language: either the LSP provider or in-process providers, never both.
- `CodeKit.Documents` does not watch files; the host runs `FileWatchSupervisor` and feeds the reload
  coordinator.
- `Commands.Mcp` relay mode must be detected in `Main` before WPF types load. The pipe name is at most 24
  characters and per user; a second TombIDE instance needs its own name.
- AvalonDock floating windows are top-level WPF windows outside the WinForms tab. One mechanism gives them the
  key bindings and the keyboard interop: `WorkbenchKeyRouter.AttachFloatingWindows(manager, window =>
  ElementHost.EnableModelessKeyboardInterop(window))` over `DockFloatingWindows` (D1; phase 4 review #3). It
  reports the windows the user drags out and the ones a restored layout brings back, and it returns a handle
  that stops the observation. Do not also wire the presenter's `AttachWindow` hook for these duties: since
  preview.62 the presenter calls it for restored windows too, so a second wiring would attach the router
  twice and enable the interop twice (two message filters per window). Leave `AttachWindow` unset (or use it
  for something else). The ghost window cleanup and the focus return are library duties since preview.54 (set
  `EditorAvalonDockPresenterHooks.FocusTargetOf` to the active editor's text area).
- Never block the UI thread on a task (`.GetAwaiter().GetResult()`, `.Result`, `.Wait()`). The CodeKit
  coordinator reaches views through `InvokeAsync` on their dispatcher, so a blocked UI thread deadlocks
  (section 0 known issue).
- `ElementHost` keyboard routing: verify Alt, F10 and Tab behave once key dispatch moves to the window level.
- Never read or write the old studio's settings files (T30).
- WinForms entry points (`FormClosing`, `IDE.CanClose()`, ProjectMaster forms) are synchronous; never answer
  them by blocking on a studio task. Cancel or defer, await, then finish (T40).
- Build on save follows explicit user saves only; autosave and automation saves never build (T36).
- TEN projects without `.API` or `.luarc.json` (created before `TENApiService` wrote them) get no TEN API
  completion, because the studio never generates stubs (T32); ProjectMaster generates them on project open
  (phase 9, T45), not the studio.
- Never branch on a single workspace kind or game version inside features (T17). Ask the engine profile
  (which bindings exist) or the active document (which language it is). An architecture test should fail on
  any reference to `TRVersion.Game` outside `ScriptEngineProfileCatalog`.
- NG_Scripter.NET diagnostics: `LineNumber` is 1-based and may be null (a project-level diagnostic: show it in
  Problems without a squiggle); `Column` and `Length` are 0-based UTF-16 within the physical source line;
  map through `CodeKit.Text` line maps, never by string search.
- `CompilationHost` analyses the whole project; key `dirtyFiles` by full path exactly as the store does, and
  drop results whose `Generation` is older than the last applied one or whose `IsCanceled` is set.
- `TRNGCompiler.Compile` writes into the engine folder and replaces outputs only on success. Build on save must
  never leave a half-written `Script.dat`; rely on the compiler's publication rules, do not copy files
  yourself.
- Nickelony gaps (T44): when CodeKit, Toolkit or Lsp lacks something or behaves wrongly, fix it upstream in
  `../LanguageServer` (its own change, released as a new preview) instead of wrapping or copying it here;
  record each such finding in the decision log so the libraries get the feedback TombIDE exists to provide.
- NG_Scripter.NET is byte-faithful to the VB6 compiler, with recorded exceptions in its
  `docs/PARITY-DECISIONS.md`. Report divergences upstream instead of patching around them here.
- Two TRNG compilers in the first release (T13): diagnostics always come from NG_Scripter.NET; only the build
  can switch to NG_Center through the temporary option. Never feed NG_Center's log into the live diagnostics,
  never offer build on save with NG_Center, and never reuse NG_Center's copy-to-VGE flow for NG_Scripter.NET.
  "Use New #INCLUDE Method" only means something to NG_Center.
- NG_Scripter.NET is a `ProjectReference` into a sibling repository: its `Directory.Build.props` /
  `.targets`, analyzers and `global.json` stay in its own folder; do not copy them into tomb-gate4, and do not
  edit NG_Scripter.NET from this work (changes go upstream, as the owner's own commits there; the T48 language
  service is built in that repository, never as copied files here).
- Language service rules (T48): the compiler never references the language service, its parse is never made
  tolerant and its diagnostics stay the only squiggle source (TR4 keeps the regex `ClassicScriptDiagnosticsProvider`, D14); any
  compiler-internal change
  made to serve the language service goes through the parity tests and `Run-Parity.ps1`, and a small duplicated
  tolerant tokenizer is preferred. The `tr4` / `trng` dialect flag lives in the language service only. Typing
  features never run a full `CompilationHost` analysis per keystroke; they use the cached project environment.
- State folder (T46): ask `ProjectStateFolder` (`IsExcludedRelativePath` for a path below the root,
  `IsInStateFolder` for an absolute path), never a literal string compare or a scan of the whole absolute path;
  validate every restored path against the project root (or the script folder) before
  opening it, since a `.tide` can arrive in someone else's ZIP; never put state, drafts or caches in the script
  folder (it ships inside engine releases and is copied into the compiler staging folders).
- Encodings (T47a): ClassicScript and GameFlow language files are code-page text, often with no byte-order
  mark. The current WPF studio decodes everything as UTF-8 (`NoBomEncodings = [TextEncoding.Utf8]` in
  `EditorDocumentController.Workspace.cs`) and must not be copied. Never re-encode a file the user did not ask
  to convert; automation edits keep the target's encoding.
- Palette prefixes (T47d): `#` belongs to workspace symbols and `?` to the library's list of modes, both fixed
  by the libraries. Do not give either to a studio mode.

### 7.1 Risks

- Two sources of truth for TRNG command signatures: NG_Scripter.NET's `scripter_constants.txt` drove
  diagnostics while TombLib's catalogs drove completion and hover, and they had drifted (15 constants, two
  broken values, a missing command). T48 stage A makes NG_Scripter.NET the single source, with dataset tests
  there (phase 2); until stage B, the kept TombIDE providers read that data.
- Two answers for one question (T48): a tolerant syntax layer can see errors the compiler reports differently,
  because the compiler stops at the first parse error. Keep one diagnostics answerer (the compiler); the syntax
  layer feeds features, not squiggles; TR4 keeps its regex `ClassicScriptDiagnosticsProvider` (D14).
- Release coupling (T48): each language-service fix is an NG_Scripter.NET commit plus a pin bump here. Pin by
  tag for releases, keep a short changelog of language-service changes, and ship the compiled DLLs under
  `Libs/` (phase 10).
- Second sibling project (T48): the language service doubles the sibling build surface (the Stanza drift broke
  the build once). Same rule: fix upstream, verify `dotnet build` and the 0.1 MSBuild command after each bump.
- NG_Scripter.NET gates (T48): it has heavy documentation and style gates (Vale, Stanza,
  `DocumentationGuardTests`, `ArchitectureGuideTests`, line ceilings). Language-service code and docs must pass
  them, which makes iteration slower than in TombIDE.
- Schedule (T48): stage A adds the syntax model and the dataset conversion to phase 2. Doing stage B inside the
  plan would rewrite the WinForms-parity features during sign-off and delay "TRNG usable" (T45) and phase 10,
  so it waits until after release 1 unless the owner pulls items forward.
- Build on save while the game runs can hit a locked `Script.dat`; it must surface as one Problems entry, never
  a modal.
- Old and new studio in one process would subscribe IDE event and messenger handlers twice and apply
  automation twice; only one studio composition may be registered at a time (phase 5, T23).
- AvalonDock 5.0.2 reads 4.x layout XML and 4.x reads 5.x output (D1 spike), so Tomb Editor's saved
  `NamedLayout`s need no migration. Studio layouts simply start from the built-in defaults (T30).
- Shared output folder, two versions of one package (fixed after the phase 1 review, owner delegated): `NLog` (5.0.0 for
  TombLib and most projects, 5.5.0 through `NLog.Extensions.Logging` for TombIDE and the studio), `System.IO.Pipelines`
  (6.0.3 through the K4os chain of TombLib against 8.0.0 through StreamJsonRpc and Nerdbank) and
  `Microsoft.Extensions.Logging.Abstractions` (9.0.9 against 8.0.3 through the Lsp packages) resolved per project, but
  every project copies into `Build (x64)\net8.0-windows\`, so after incremental builds in a mixed order the old DLLs
  could win although `TombIDE.deps.json` names the new ones. Seen on 2026-11-22: opening a TEN project failed with a
  `MissingMethodException` in `NLog.SetupExtensionsBuilderExtensions.RegisterLayout` and then a missing
  `System.IO.Pipelines 8.0.0.0` when LuaLS started. The fix: `NLogVersion` (5.5.0) and `MicrosoftExtensionsVersion` (9.0.9 then; 10.0.13
  since phase 4, because `ModelContextProtocol.Core` under the agent bridge asks for it) in `Directory.Build.props` are used by every
  project that references those packages, a direct `System.IO.Pipelines` reference in `TombLib.csproj` (8.0.0 then, the highest version
  StreamJsonRpc and Nerdbank ask for; 10.0.13 since phase 4, the version `System.Text.Json` 10.0.13 under `Nickelony.Toolkit.Commands`
  asks for, also referenced by the Lua, Engines and Workbench projects) lifts every project above it, and
  `Microsoft.Extensions.Logging.Abstractions` is referenced directly by the Lua, TRX and UI projects. The rule is one version for each
  package and not for a family: TombIDE also resolves `Microsoft.Extensions.Configuration.Abstractions` 8.0.0 (through
  `NLog.Extensions.Logging`) beside the 10.0.13 packages, which the guard accepts. `SharedOutputPackageTests` reads every restore
  result and fails when a project drifts. When a Debug start fails oddly, check `NLog.dll` (5.5.x) and `System.IO.Pipelines.dll` (10.0.x)
  in the output. A later
  candidate, not done now: Central Package Management (`Directory.Packages.props`, `ManagePackageVersionsCentrally`,
  `CentralPackageTransitivePinningEnabled`), which would pin every shared package in one file.
- Output layout after a TFM change: with the shared output path, `net8.0` libraries build to
  `Build (x64)\net8.0\`. Verify that content files (`Resources\ClassicScript\*.json`, `Descriptions`,
  `scripter_constants.txt`) still land next to `TombIDE.exe`.
- Re-packed previews: the NuGet cache keeps same-version packages; always bump the preview version when
  re-packing Nickelony packages.
- CI cannot build this branch: it needs the local Nickelony feed and a sibling `../NG_Scripter.NET` checkout
  (project reference) next to `../LanguageServer` (section 0.1). Keep it off master until the owner sets up
  a feed and a way to get NG_Scripter.NET in CI (submodule, package or pinned checkout).
- NG_Scripter.NET drift: the sibling checkout can move under the branch. Pin the verified commit (phase 0)
  and re-verify parity when it changes.
