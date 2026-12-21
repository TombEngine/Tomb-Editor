# Work plan

The plan of record for the open work in this repository, written so a cloud session (or anyone) can pick up an item
without other notes. It covers how to work, the agent work in [agents.md](agents.md), the planned tooling changes, and
the remaining cleanup lanes. Repository rules are in `AGENTS.md`.

## Working from a cloud session

- A cloud session clones this repository and works on Linux. The WPF tools and the tests that start WPF cannot run
  there. Item AG-00 of [agents.md](agents.md) adds the Linux compile check (see `NOTES-AG-00.md`), and
  `Tools/CloudSession/run-tests-linux.sh` runs the tests that need no WPF.
- Cloud work is best effort: write the code, make it compile on Linux, and leave the Windows checks (tests, the apps,
  the GUI) for a later session on Windows. Say in the branch notes what was not verified.
- Push branches only, no pull requests: `ci.yml` builds every pull request, while pushes to working branches run no
  workflow. Never push to `master`, `develop`, `Nickelony/Cleanup` or an integration branch you do not own, and never
  merge your own work.
- Each branch carries `NOTES-<item>.md` at its root: what was built, what was checked, what is not verified, and what to
  check by hand on Windows. The notes file is removed when the branch is merged, with two exceptions. A notes file
  that holds a library proposal that [agents.md](agents.md) points to (`NOTES-AG-24.md`, `NOTES-AG-32.md`,
  `NOTES-AG-62.md`) stays until the proposal is done or moved into a lasting document. `NOTES-AG-00.md`, the Linux
  compile check, stays as long as the Linux scaffolding it describes (`EnableWindowsTargeting` off Windows) exists.

## Priorities

Scope of this push (owner, 2026-12-20), in this order:

| Priority | Work | Plan |
|---|---|---|
| P1 | The MCP agent work: the waves below | [agents.md](agents.md) |
| P1.5 | Quick wins: small GitHub bug fixes that the WPF port would otherwise carry over | [P1.5: quick wins](#p15-quick-wins) below |
| P2 | The TombLib cleanup and split, with the shared compiler code | [tomblib-architecture.md](tomblib-architecture.md) |
| P3 | If there is time: the selection rework only: the selection slice out of `Editor`, the selection mask, picking a diagonal half, and the selection arrows on split sectors | [selection-mask.md](selection-mask.md) |
| P3+ | Started 2026-12-21 (owner go-ahead at 46% weekly usage): independent heights of diagonal halves, then the smart raise (owner to confirm) | [diagonal-halves.md](diagonal-halves.md) |

P3 moves only the selection slice out of `Editor` ([editor-state.md](editor-state.md), section 3), because the rework
changes that state; the other slices stay where they are. Out of scope for this push:

- P3.5: the rest of the `Editor` god-object work, the other slices of [editor-state.md](editor-state.md).
- P4: the `Sector` rework and free-form geometry of [detail-geometry.md](detail-geometry.md).

## Agent work: waves

The items of [agents.md](agents.md), one session per item, on branches `agents/<item>` cut from `agents/integration`
(created from `Nickelony/Cleanup`). Items in one wave touch separate folders and run at the same time. Between waves a
coordinator session reviews each pushed branch against agents.md and `AGENTS.md` (an independent reviewer, not the
author), merges it into `agents/integration` and resolves conflicts (most are appends to
`TombEditor/Agent/TombEditorAgentRules.cs` and the command id files).

| Wave | Items |
|---|---|
| 1 | AG-00 (first: the Linux compile check the later waves use), AG-01, AG-11, AG-30 with AG-31, AG-40, AG-41 |
| 2 | AG-04, AG-09, AG-10, AG-12, AG-13, AG-14, AG-15, AG-19, AG-32, AG-42 |
| 3 | AG-05, AG-16, AG-17, AG-20, AG-21, AG-22, AG-23, AG-25, AG-27, AG-29, AG-02, AG-03 (IDEKit first) |
| 4 | AG-24 (needs AG-22 and AG-23), AG-26, AG-28, AG-50, AG-51, AG-52, AG-62 |
| 5 | integration review of `agents/integration` and fixes; it stays a branch until it is verified on Windows |

Prompt for an item session:

> Work on item AG-nn of docs/agents.md in this repository. Check out `agents/integration`, create the branch
> `agents/AG-nn`, follow AGENTS.md (including the test rule and the design guideline on reshaping), and build what the
> item says and nothing else. Run the Linux compile check from AG-00 and fix until it compiles, commit, push the branch
> (no pull request), and write `NOTES-AG-nn.md` at the branch root: what was built, what is not verified, and what to
> check on Windows. Never push to `Nickelony/Cleanup`, `master`, `develop` or `agents/integration`.

## P1.5: quick wins

Small bug fixes from the GitHub issues of `TombEngine/Tomb-Editor`. The WPF port carries the code over unchanged, and
the cleanups of P2 would carry the bugs over with it, so they are fixed before P2. One session per item, on branches
`agents/QW-<item>` cut from the agent integration branch like the agent items; they touch separate files and run at
the same time.

| Item | Issues |
|---|---|
| QW-TE1 | Tomb Editor: Delete in the 2D map deletes the room instead of the selected object (#821); Reset scale of a sphere volume gives a 128-unit sphere (#858); wall portals are offered to rooms they cannot join (#484); a trigger on a TR1 or TR2 key or puzzle hole does not default to the Key or Puzzle type (#1214, classified by the catalogs; PR #1286 is a reference only) |
| QW-TE2 | Tomb Editor: double-sided faces drawn double-sided in Geometry mode (#1272); event set nodes saved outside the grid in old levels (#882); dialogs open on the wrong monitor with two instances (#932); the flyby undo drops the depth of field fields (the `Undo.cs` hunk of PR #1308, credited to its author) |
| QW-WT | WadTool and wad IO: the scroll grid drifts on looping animations (#1307); the safe vertex remap limit above 256 vertices (#1244); adding a texture that is already in the mesh editor's list does nothing (#906); an external texture path is lost when the file is not found (#1324) |
| QW-MISC | The "too many sound effects" compiler error names the sound info, the count and the limit (#968); SoundTool can change the id of a sound info (#462); TombIDE opens the game log (#755) |

Rules for these items:

- Read each issue and its comments in full first, and confirm the cause in the code; the suggested change is a lead.
  A fix that rests on an engine fact that the engine sources (TombEngine, TRX) cannot confirm is left out and explained
  in the notes.
- One commit per issue, with the issue number in the subject and no closing keyword; a regression test that runs on
  Linux wherever the logic allows, with the fix in testable code rather than in code-behind.
- `NOTES-QW-<item>.md` gives, per issue, the cause, the fix, the test and the check on Windows after which the owner
  closes the issue. Sessions never write to GitHub.

## TombLib cleanup and split

The dependency map, the cleanup of code that IDEKit or the framework already covers, the golden safety net and the
split of TombLib into a platform-neutral `TombLib.Data` and the Windows parts are planned in
[tomblib-architecture.md](tomblib-architecture.md), with lanes TL-00 to TL-34. TL-00 and the goldens (TL-10 to TL-13,
TL-17) add only tests and run alongside the agent waves; the moves wait for the waves. Section 7 of that file says where
the agent waves put new TombLib code.

The lean split is done: `TombLib.Data` holds the level and wad data, `TombLib.Compilers` the level compilers and
`TombLib` the support code, each on the data and not on each other. [tomblib.md](tomblib.md) describes the three
projects, their layers, the project graph and where new code goes; the rest of the full split (TL-30 to TL-33) stays
optional.

Priority (owner, 2026-12-20): the agent work of [agents.md](agents.md) comes first (P1), then the quick wins (P1.5). The
TombLib lanes are P2: they run only when they do not slow an agent wave, apart from TL-00 and TL-10, which the waves use. Tidying that an agent item
does anyway (AG-29's shared pathfinding code, new code placed per section 7) is welcome; the moves wait until the agent
work is done.

## Planned tooling: formatters

The repository will format code with XAML Styler, dotnet format, Stanza and CSharpier. Once their configurations are in
place:

- Decide which tool owns which rule so they never fight: CSharpier owns C# layout, dotnet format runs analyzers and
  style fixes only (whitespace off), XAML Styler owns XAML; Stanza's scope is to be settled. Tabs stay in `TombIDE*`
  and `TombLib.Scripting*` through `.editorconfig`, which CSharpier reads.
- Land one formatting commit per tool, list each in `.git-blame-ignore-revs`, and add a CI check that fails on
  unformatted code.
- Rewrite `AGENTS.md`: drop the layout rules the tools enforce (indentation, spacing, blank lines, wrapping, brace
  placement, using order) and keep the rules no formatter checks (naming, nullability, guards, architecture, comments,
  UI, the design guideline on reshaping).

This replaces the formatting-only cleanup lanes (L37 and L38). Do not hand-format code meanwhile.

## Planned: test sweep

Review every unit test and delete the ones that pin one id, value or property of the code, or are so low in value that
they are noise. Until then, add a test only when it guards real behavior that could regress unnoticed. Also find out
why `TombIDE.ScriptingStudio.Tests` peaks near 10 GB of memory (likely studio instances not released between tests);
that suite runs only on demand in CI (`studio-tests.yml`).

## Follow-ups from the update notice review

- DarkUI.WPF has no primary (accent-face) button variant apart from `IsDefault=True`, which also makes Enter press the button anywhere in its window. The TombIDE title bar update button therefore hand-builds the primary face with a `Border` around a flat `TitleBarButton`. Add a primary variant that does not take Enter, and use it there, in the button consolidation pass.
- In the Light theme the hover of that button washes the blue face out to grey (the toolbar hover overlay of `TitleBarButton` over the primary face), so its white text is hard to read. The primary variant should bring its own hover.

## Follow-ups from the command palette review

- Share the one-time key binding migrations: `TombEditor/Commands/KeyBindingMigrations.cs` copies the `.migrations`
  note helper and the load-check-apply-save sequence of `TombIDE/TombIDE/Hosting/KeyBindingMigrations.cs`. Move
  them into `TombLib.Workbench/Keys/SharedKeyBindingOverrideStore.cs` as a list of named migrations the base runs
  under the file lock; each app keeps only its rename or removal functions.
- Tests that use temporary key binding files leave the `.migrations` note behind in the temp folder
  (`TombEditorKeysStartTests`, `TombEditorKeyContributorTests`); delete it with the `.json`.
- Tomb Editor's command center box: a localized tooltip format (TombIDE uses `Format`), a compact mode at narrow
  window widths like TombIDE's, a spacing token instead of the hard-coded margin, and palette texts that follow a
  language switch.
- The recents test opens the palette with an empty text; add one check that recents also lead when it opens with
  `>` typed, the default path.
- `Tools/ViewRender/README.md` still lists `CommandCenterBox` among the Scripting Studio views.
- Measure Tomb Editor's startup and theme switch now that it registers the full Toolkit theme bridge at startup
  (it merges the code editor, Markdown and docking themes too). If the cost is noticeable, register only the palette's
  part (QuickPick) in Tomb Editor and leave the editor themes until Tomb Editor gets its Lua editor.

## Planned later: Tomb Editor window chrome

- Tomb Editor's window chrome is not its final design. It gets an overhaul like TombIDE's, with the command search
  in the title bar of the chrome. That needs a larger UI pass, so it is not scheduled yet; nothing is built for it
  now, and the command center box stays as it is until then. WadTool is not planned for it (it is not used in a way
  that needs command search).

## Remaining cleanup lanes

Done: phases 1 and 2 (configuration, documentation, deletions, WinForms removal, deduplication, solution file, CI
coverage, test names). Left:

- **L36. Test helper consolidation**: one copy of each test helper (about 25 repository-root finders, five
  `CreateEditor` copies, six STA or dispatcher runners, temp-folder helpers, logger doubles), in `Tests/Shared` or a
  project's `Infrastructure/`. Best done with or after the test sweep, which removes some of those tests.
- **Phases 4 and 5** below. The moves follow the move protocol in `AGENTS.md` ("Moving Files and Types"), one lane at a
  time, and need a Windows build and the regenerated goldens, so they are not cloud work. The `Findings:` ids refer to
  the review notes the plan was written from; the lane text stands on its own.

### Conventions and checks the lanes refer to

The lane text below names conventions C1, C3, C6 and C7 and short check codes. `TombIDE.Wpf` in the lane text is the
project now called `TombIDE` (`TombIDE/TombIDE`), and "section 4" means the move protocol, now in `AGENTS.md`.

Check codes:

- B: `dotnet build "Tomb Editor.slnx" -c Release -p:Platform=x64` with zero errors and a warning
    count no higher than at the lane's base commit.
- T-CI: the five suites CI runs today (TombLib.Tests, TombEditor.Tests, TombIDE.Core.Tests,
    TombIDE.Wpf.Tests, DarkUI.WPF.Tests). T-all: all 12 test projects. T(x, y): the named projects.
- TOOLS: explicit builds of Tools/ViewRender/ViewRender.csproj,
    Tools/ViewRender/StudioViews/StudioViews.csproj, Tools/DarkUiAbRender, Tools/DependencyAudit
    and the IconPipeline tool, none of which the solution build covers.
- OUT: list the clean `Build (x64)` tree (relative path and size) before and after; only the
    intended differences appear.
- GREP: the lane's discovery grep returns no hits except the documented exceptions.
- REGEN: run DarkUI.WPF.Tests with DARKUI_REGENERATE=1, then again without it; regenerated files
    are committed in the same commit as the change that caused them.
- RENDER: Tests/DarkUI.WPF.Tests/Scripts/Compare-DarkRender.ps1 and
    Tools/ViewRender/Compare-ViewRender.ps1 report no pixel differences.
- SMOKE: start the affected app from the build output and open the touched windows; list them in
    the lane report for the owner's hand check.
- Gate: every check the lane names passes, and the Opus reviewer signs off after re-running the
    greps and reading the whole diff against the lane's scope and flags.

#### C1. Features and vertical slices (one rule for the repository)

1. In an application project (TombEditor, WadTool, SoundTool, TombIDE.ScriptingStudio),
    `Features/<Feature>/` is one user-facing feature: a window, a dock panel, a tool pane, a bar.
    It holds that feature's views, view models, commands and feature-private services. There is no
    kind layer: Features/Dialogs and Features/DockableViews go away, because the window kind is a
    property the composition catalog records, not a folder. Reason: one feature was split across
    two or three folders (WadTool Animation Editor), and the kind folders add a namespace segment
    that carries no meaning.
2. A large slice gets sub-folders named by sub-feature (Panels/, NodeEditor/, LevelScript/),
    never by layer (UI/, ViewModel/, Preview/). Reason: layer folders inside a slice recreate the
    by-kind problem one level down.
3. Code used by the editor core, by Commands, by Controls or by more than one slice is not a
    feature. It lives in a top-level domain folder (Controls/, Flyby/, Results/, Problems/).
    Features depends on core; core does not depend on Features. Only Composition/ (catalogs and
    service registration) references every slice. Reason: this removes most of the
    Controls-to-Features cycle in TombEditor and matches how ScriptingStudio already works.
4. Libraries do not have a Features/ folder. A library groups by capability (Folding/, Hover/,
    SemanticTokens/, Documents/) or by reusable component: a shared dialog is a slice under
    `Dialogs/<Name>/` (view, view model, its service and interface), a shared control is under
    `Controls/` (one control folder per library; CustomControls/ merges into it). Reason: in a
    library "Features" was used for unrelated things (session types, highlighting helpers, LSP
    adapters next to core types), and the word suggests an app-level slice. The one domain term
    kept is TombLib.Scripting.Wpf/LanguageFeatures/, because "language feature" is the editor's
    own vocabulary for hover, completion and folding.
5. When the layering rules split a slice across projects on purpose (TombIDE: UI-free view models
    in TombIDE.Presentation, views in TombIDE.Wpf, enforced by architecture tests), both halves
    use the same slice folder name: `TombIDE.Presentation/<Slice>/` and
    `TombIDE.Wpf/Views/<Slice>/`. Reason: the split is deliberate, and matching names keep a
    slice findable without pretending it is one folder.
6. Namespace equals folder, with these documented exceptions: partial-class part folders keep
    the class namespace (TombEditor Controls/Panel3D/MouseHandler); the TombLib.Workbench.Wpf.Hosting
    folders share the Workbench namespace by design (workbench-14); WadTool keeps namespace
    `AnimEditor`, because a namespace named AnimationEditor would shadow the class
    WadTool.AnimationEditor (CS0118, wadtool-5); upstream legacy files keep theirs (C7).
7. Tests mirror the production project and folder of the type under test
    (Tests/<Project>.Tests/<Folder>/). No topic folders. Test infrastructure goes in
    Infrastructure/ inside the test project, or in Tests/Shared/ when two projects use it.
8. Every file move follows the move protocol in section 4.

This rule, the partial-class exception and the move protocol go into AGENTS.md (lane L21)
before any move lane starts.

#### C3. Build configuration baseline

- Directory.Build.props owns every setting that more than one project shares: target framework,
    platforms, output paths, LangVersion, Nullable default, version properties for every package
    used by two or more projects (adds CommunityToolkit.Mvvm, Microsoft.Xaml.Behaviors.Wpf,
    SharpVectors), the SharpDX reference block (moved into a shared props or targets file with one
    HintPath root), and the strict-library settings (EnforceCodeStyleInBuild,
    GenerateDocumentationFile, CS1591 as error) behind an opt-in property such as
    `StrictLibrary=true`. Reason: the props file already claims a one-version rule; the literals
    break it in exactly the shared cases.
- Nullable: `enable` becomes the default in Directory.Build.props; the 11 legacy projects
    (DarkUI, Example, FileAssociation, NgXmlBuilder, SoundTool, TombEditor, TombIDE.REGSVR,
    TombLib.Forms, TombLib.Rendering, TombLib, WadTool) set `disable` explicitly. Reason: the
    exception becomes visible, and new projects get the safe default. Per-file `#nullable enable`
    directives stay where they are (AGENTS.md: removed only in a dedicated later cleanup).
- Remove settings equal to the SDK or props default: ImplicitUsings=disable (17 projects),
    LangVersion copies (4), RootNamespace and AssemblyName equal to the project name, the
    IconPipeline TargetFramework. Keep TargetFramework net10.0 in DependencyAudit and R8Codemod
    (it differs from the net10.0-windows default). Keep `<Using Include="System.IO" />` in WPF
    projects (the WPF SDK removes it from implicit usings).
- LangVersion stays pinned at 12 in Directory.Build.props. Reason: raising it is a language
    upgrade with its own review, not hygiene. Add a one-line comment saying the pin is deliberate.
- global.json: yes, SDK 10.0.100 with rollForward latestFeature, matching CI. Reason: one SDK
    band for local and CI builds, at no cost.
- InternalsVisibleTo: csproj items only (15 projects do this; 4 use attribute files).
- "Direct use means a direct reference": a project declares every package and project whose
    namespace it imports (in C# or as a XAML xmlns) and no package it does not use. The only
    exception is a documented version anchor for the shared output folder (System.IO.Pipelines in
    the projects that Directory.Build.props names), which keeps its comment.
- Tests/Directory.Build.props: yes. It sets UseSharedOutputPath=false, IsPackable=false and
    IsTestProject=true before importing the parent with GetPathOfFileAbove, then adds the test
    PackageReferences (versions as properties in the root props) and the MSTest global using.
    Tools/Directory.Build.props: yes, same import pattern, for the Tools output override. No
    nested TombIDE/Directory.Build.props (it would shadow the root one).
- Central Package Management (Directory.Packages.props with transitive pinning): yes, but as the
    last build lane (L54), after the Tests and Tools props, with NickelonyVersion and
    IrisScriptVersion kept as properties that the Update-*.ps1 scripts rewrite (the Nickelony
    script already handles a Directory.Packages.props). Reason: it is the natural end state of the
    one-version rule, but transitive pinning can change what resolves, so it goes last with an
    assets diff.
- .slnx: yes, optional, last (L55), only after every "find Tomb Editor.sln" root finder has been
    replaced by one shared helper (L35). Reason: it shortens the solution file and removes GUID
    noise, but 35 code references and the CI workflow depend on the .sln name today.
- Editor settings: one root .editorconfig (root=true) with spaces by default and tab sections for
    `TombIDE/**`, `TombLib/TombLib.Scripting*/**`, `Tests/TombIDE.*/**` and
    `Tests/TombLib.Scripting*/**`; the eight nested files are folded into it and deleted. The naming
    rules match AGENTS.md (s_ for private and internal static fields). Reason: the four-space rule
    for most of the repository exists today only in AGENTS.md, which is why files drifted to tabs.
- Asset and catalog folders are shipped with folder wildcards plus CopyToOutputDirectory, not
    per-file lists, as long as the shipped file set does not change (C8).
- BOM: no repository-wide change and no charset rule (534 of 3,653 .cs and .xaml files have a BOM;
    it has no functional effect, and rewriting them is pure churn).
- Line endings: keep `.gitattributes` as is (`text=auto`); fix the 12 files with lone CR bytes
    and add a check that every tracked text file reports `i/lf` in `git ls-files --eol`.
- Every tracked csproj is in the solution. Tools that are not built by default sit in a "Tools"
    solution folder with no Build.0 lines, and CI builds them explicitly.

#### C6. Serialized and path-keyed names

- ConfigurationBase serializes with GetType(): legacy Configuration class names are never
    renamed (namespace moves are fine, class names are not).
- Settings stores, session-state records and anything persisted by type name keep their names;
    a lane that moves such a type checks the serializer first.
- Path-keyed artifacts travel with every move: pack URIs (`component/<path>`), the
    CommandCatalog.txt golden, host-allowlists.json, spacing-ratchet.json, the generated
    darkui-tokens.json consumers and the token table (regenerate with DARKUI_REGENERATE=1, never
    hand-edit or glob), release.yml paths-ignore, test skip lists, and Tools/ViewRender links.

#### C7. Upstream legacy

A file that still exists at the same path on origin/develop is upstream legacy (examples:
TombEditor/Undo.cs, the *ClipboardData.cs files, Controls/Panel3D/MouseHandler, WadTool root
files such as AnimationEditor.cs and the Gizmo*.cs files, TombLib core, LuaApiBuilder, Icons/,
~CLEAN_SOLUTION.bat, the publish profiles). Rules: never move or rename it in this cleanup; skip it
in formatting-only commits if `git diff --quiet origin/develop -- <file>` says it is unchanged;
content edits are limited to deleting dead code, fixing defects and the narrow comment fixes of
lane L10. Everything under */Features and every project born on the rework branch is safe to
reshape. Reason: develop is still active, and moves of its files create merge work for little
gain.

Exception (owner decision, 2026-12-20): TombLib core (`TombLib/TombLib`, and `TombLib/TombLib.Data` that the split
made from it) may be moved, split and cleaned up by the lanes of [tomblib-architecture.md](tomblib-architecture.md). Moves still follow the move protocol (`git mv`, moves
in commits of their own) so rename detection keeps working; conflicts with later fixes on `develop` are resolved by
hand when it is merged.

### Phase 4: moves and namespace changes (move protocol, one lane at a time)

#### L39. TombLib core, Rendering and the icon tool

- Goal: put misplaced files where they belong, mostly without namespace changes.
- Scope: LevelSettingsWatcher (TombLib -> TombEditor, namespace TombEditor), TombEngineTexInfoManager
    (namespace TombLib.LevelData.Compilers.TombEngine), BatchCompileList.cs (file move only), the
    install helpers into TombLib/TombLib/UserData/ (namespace kept), DeviceManager into
    Rendering/Legacy/ (namespace kept), the shader targets and fxc locator into
    TombLib.Rendering/Build/, IconPipeline to Tools/IconPipeline (root finder, CSV paths,
    host-allowlists.json line, README), IconSources static field names (s_ prefix), PrintUsage
    listing all commands, the non-WPF geometry preset service into TombLib/TombLib/Services/
    (namespace already matches).
- Risk: medium [API] [PATH]. Check: B, T(TombLib.Tests, DarkUI.WPF.Tests), TOOLS (IconPipeline
    from its new path), OUT.
- Depends on: L38, L29.
- Superseded in part: the TombLib lanes moved LevelSettingsWatcher, TombEngineTexInfoManager,
    BatchCompileList.cs and the install helpers (TL-03), and DeviceManager, the shader targets and
    the fxc locator went with SharpDX. What is left is the icon tool items and the geometry preset
    service; check its target against [tomblib.md](tomblib.md), which keeps settings and process
    code out of TombLib.
- Findings: tomblib-9, tomblib-10, tomblib-18, rendering-updates-8, rendering-updates-11, icons-5,
    build-config-17, icons-16, icons-10, icons-15, tomblib-wpf-1.

#### L40. Scripting libraries layout

- Goal: apply C1 rule 4 to the scripting libraries.
- Scope: TombLib.Scripting.Wpf/Features -> LanguageFeatures/ (three non-feature files to Editor/,
    SyntaxHighlightingFeature in, ScriptHoverLink split into its own file); IrisScript/Features
    dissolved into Folding/, Links/, Symbols/, SemanticTokens/, Documents/ and Navigation/;
    C# code moved out of the providers' Resources/ folders (Resources/ holds data only); the
    GameFlow resource-path namespace aligned; the remaining single-file folders resolved by the L23
    deletions; tests mirror (IrisScript and GameFlow compiler tests into Compilers/).
- Risk: medium [API] (public namespaces of the scripting libraries; 27 referencing files for
    LanguageFeatures). Check: B, T(TombLib.Scripting.Tests, TombLib.Scripting.Wpf.Tests,
    TombIDE.ScriptingStudio.Tests), TOOLS.
- Depends on: L39, L23.
- Findings: features-layering-17, features-layering-18, scripting-wpf-1, scripting-wpf-2,
    irisscript-12, irisscript-13, tomblib-scripting-verifier-5, scripting-providers-14,
    scripting-base-13, scripting-providers-12, scripting-providers-13, lib-tests-21.

#### L41. Theming, Workbench and DarkUI.WPF layout

- Goal: folders and namespaces agree inside the theming and DarkUI libraries.
- Scope: TombLib.Theming.Wpf Catalog/ and CodeKit/ namespaces (ThemeLoadTests matches
    CodeKitThemeSeam.cs by file name: keep the file name), the VSIX reader split out of
    ThemeFileLoader.cs into Catalog/VsixThemeExtractor.cs, Workbench OptionsPages.cs split into one
    type per file (namespace kept), DarkUI.WPF root files (Watermark pair and Levenshtein leftovers
    into folders with matching namespaces), the VS Code import and export files into
    Theming/VsCode, Styles code-behind class names (WindowStyles, DataGridStyles), the DarkUI
    WinForms file-name casing and the DarkDialogMessageBox designer Name. The Theme and ThemeManager
    root types stay (see Not doing).
- Risk: medium [API] [XAML] (x:Class renames, clr-namespace in consuming XAML). Check: B,
    T(TombLib.Theming.Wpf.Tests, TombLib.Workbench.Tests, DarkUI.WPF.Tests), REGEN, RENDER.
- Depends on: L40.
- Findings: theming-6, theming-9, theming-13, workbench-10, workbench-14, darkui-wpf-7, darkui-wpf-8,
    darkui-wpf-17, darkui-forms-13, darkui-forms-14.

#### L42. TombLib.WPF layout

- Goal: apply C1 rule 4 to TombLib.WPF: shared dialogs as Dialogs/<Name>/ slices, one Controls/
    folder, no Features/.
- Scope: Features/About, AnimatedTextures, ColorPicker, Pickers -> Dialogs/<Name>/; Views/ and
    ViewModels/ (GeometryIOSettings, MaterialEditor, InputBox, LuaPropertyGrid) -> Dialogs/<Name>/
    or Controls/; CustomControls/ merged into Controls/ (namespace TombLib.WPF.Controls);
    Imaging/DrawingColorExtensions namespace; low-fan-out root files into existing folders (the
    broad helpers stay in the root namespace: LocalizeExtension, AppLocalization, WPFUtils,
    BrushHelpers, the extension classes, InputBox, UserDialogs, WindowConfiguration); AGENTS.md
    reference-layout path updated in the same change.
- Steps: CustomControls merge first (cheap and independent), then one slice per commit.
- Risk: high [API] [XAML] (namespaces used by all apps; xmlns in TombEditor and WadTool XAML). Check:
    B, T-all, TOOLS, REGEN, RENDER, SMOKE (color picker, about, material editor, geometry IO).
- Depends on: L41, L33.
- Findings: features-layering-14, cross-cutting-verifier-5, tomblib-wpf-2, tomblib-wpf-6,
    tomblib-wpf-8, tomblib-wpf-9, tomblib-wpf-10, tomblib-wpf-theming-and-workbench-verifier-4.

#### L43. Localization catalogs in their apps

- Goal: app strings live in the app project, as SoundTool already does (decision on wadtool-18 and
    the suite rule): TombLib.WPF keeps Common.json and TombLib.json.
- Scope: TombLib/TombLib.WPF/Resources/Localization/EN/{WadTool,TombEditor,TombIDE}.json, WadTool,
    TombEditor and TombIDE.Wpf csproj files.
- Steps: WadTool first (merge WadToolCommands.json into its catalog or keep both), then TombEditor,
    then TombIDE, each in its own commit; ship each with `TargetPath="Resources\Localization\EN\<name>.json"`
    so the output path and every key stay the same.
- Risk: medium [SET] (keys and output paths must not change). Check: B, OUT (same JSON files at the
    same paths), T(TombEditor.Tests localization key test, WadTool.Tests, TombIDE.Wpf.Tests).
- Depends on: L42.
- Findings: tomblib-wpf-17, wadtool-18, wadtool-soundtool-and-darkui-verifier-5.

#### L44. TombEditor: logic out of Features

- Goal: Features becomes a leaf (C1 rule 3), first for the two known violations.
- Scope: Features/Panel3D/ObjectBrush/{Actions,Helper,Constants}.cs -> Controls/Panel3D/ObjectBrush/
    (renamed ObjectBrushActions, ObjectBrushHelpers, ObjectBrushConstants in a separate commit);
    FlybyTimeline/Preview and Sequence -> TombEditor/Flyby/; FlybyTimeline UI/ and ViewModel/
    dissolved into Features/FlybyTimeline; Features/Panel3D/ToolPalette -> Features/ToolPalette with
    ToolboxView renamed ToolPaletteView; Command.cs constructs Features view models through usings,
    not fully qualified names; each app's AnimatedTextures context adapter and map view into
    Features/AnimatedTextures (folder moves only).
- Risk: medium [XAML] [PATH]. Check: B, T(TombEditor.Tests, DarkUI.WPF.Tests), TOOLS, REGEN, RENDER,
    SMOKE (object brush, flyby timeline), GREP (`using TombEditor.Features` outside Features/ and
    Composition/ lists only the remaining known edges, recorded in the lane report).
- Depends on: L43.
- Findings: te-rest-10, te-features-12, te-features-14, te-features-15, features-layering-7,
    features-layering-11, tomb-editor-verifier-4, features-layering-16.

#### L45. TombEditor: flatten Features/Dialogs and Features/DockableViews

- Goal: Features/<Feature> for all 46 slices (C1 rule 1).
- Scope: TombEditor/Features/Dialogs (33 slices), TombEditor/Features/DockableViews (13 slices),
    EditorDialogs.cs -> Composition/EditorDialogCatalog.cs, DockMinimums.cs, DialogViewTests.cs:22,
    Tools/ViewRender/ViewCatalog.cs:240, the CommandCatalog.txt golden, the darkui manifests.
- Steps: one scripted commit per batch of slices under the move protocol; rename a slice whose
    namespace would shadow a type in the build (for example Options -> EditorOptions, Static ->
    StaticProperties).
- Risk: high [XAML] [PATH] (298 files import TombEditor.Features namespaces; tests read sources by
    path). Check: B, T(TombEditor.Tests, DarkUI.WPF.Tests), TOOLS, REGEN, RENDER, SMOKE (every
    dialog through ViewRender).
- Depends on: L44.
- Findings: features-layering-3, features-layering-19, tomb-editor-verifier-1,
    wadtool-soundtool-and-darkui-verifier-6.

#### L46. TombEditor: controls and sub-slices

- Goal: custom controls in Controls/, large slices split by sub-feature.
- Scope: Features/Map2D -> Controls/Panel2DMap; Panel2DGrid*, SectorTileRenderer, PaletteGrid.cs and
    MainTextureMapView.cs -> Controls/ (this supersedes te-features-11's "into Map2D" proposal, by
    C1 rule 3); EventSetEditor split into NodeEditor/ and LevelScript/ sub-slices; TexturePreview and
    WadPreview under LevelSettings/Previews/; ResourcePreviewViewModel to a shared location; the
    one-file and view-less Features folders moved to their owners.
- Risk: medium [XAML] [PATH]. Check: as L45.
- Depends on: L45.
- Findings: features-layering-6, features-layering-8, features-layering-10, te-features-11,
    te-features-13.

#### L47. TombEditor root (rework-born files) and test layout

- Goal: tidy the rework-born root files and mirror the source in Tests/TombEditor.Tests.
- Scope: rework-born root files only (for example RoomUndoInstances.cs into Undo/ with namespace
    TombEditor; ClipboardHelper.cs into Clipboard/ if rework-born); Undo.cs, the *ClipboardData.cs
    files, EditorAction.cs and MouseHandler stay (C7, C1 rule 6); test moves: loose root test
    classes into Theming/, Updates/, Dialogs/, Xaml/; support helpers into Support/;
    RoomStructureUndo under Undo/RoomStructure/; hotkey tests and HotkeyFixtures into KeyBindings/.
- Risk: low [PATH] (CommandCatalog golden if a moved file appears in it). Check: B,
    T(TombEditor.Tests) with goldens unchanged except paths.
- Depends on: L46.
- Findings: te-rest-11, te-rest-12, te-rest-13, te-rest-14, features-layering-9, te-tests-9,
    te-tests-10, te-tests-11, te-tests-12, te-tests-13.

#### L48. WadTool layout and tests

- Goal: apply C1 to WadTool and mirror it in the tests.
- Scope: Features/Dialogs and Features/DockableViews flattened; the Animation Editor window and its
    nine panels into Features/AnimEditor/ (with Panels/), so the folder matches the existing
    namespace (C1 rule 6); Controls/AnimCommandEditor to namespace WadTool.Controls; the
    WadToolDialogs implementation moved next to the catalog to remove the Services -> Features
    edge; WadToolWindowSlot and PreviewPanelFactory into their own files (rework-born files only);
    Tests/WadTool.Tests root files grouped into Agent/, Settings/, Undo/, Styles/.
- Risk: medium [XAML] [PATH] [SER] (do not rename Configuration or AnimationEditor classes). Check:
    B, T(WadTool.Tests, DarkUI.WPF.Tests), TOOLS, REGEN, RENDER, SMOKE (Animation Editor).
- Depends on: L47.
- Findings: features-layering-4, wadtool-17, wadtool-5, wadtool-7, wadtool-10, st-tests-11.

#### L49. TombIDE Core and Presentation layout

- Goal: shared helpers out of feature folders; single-file folders folded.
- Scope: IFolderRecycler, ShellFolderRecycler, BlockedFileClassifier, the Folder* helpers,
    ProgressMath and CrossProcessFileLock into Utilities/; ProjectFolderNames to Projects/;
    IdeResources and IAppUpdater to Hosting/; Game/ kept as a slice with sub-folders if split;
    Engines/ sub-folders (Images, Trx) with engine-identity files never leaving Engines/; one type
    per file for LauncherIcon*; Presentation Shell sidebar and single-file folders; ShortcutsDialog
    view model stays in TombIDE.Wpf next to the shortcut files.
- Risk: medium [SET] (CrossProcessFileLock: the lock file and mutex names must not change; settings
    stores keep their type names, C6). Check: B, T(TombIDE.Core.Tests, TombIDE.Wpf.Tests) including
    the architecture tests, TOOLS.
- Depends on: L48.
- Findings: tide-core-2, tide-core-4, tide-core-5, tide-core-6, tide-core-7, tide-core-8, tide-core-9,
    tide-small-8, tide-small-10.

#### L50. ScriptingStudio shared services and TombIDE.Wpf Hosting

- Goal: shared infrastructure out of ScriptingStudio Features; Hosting grouped.
- Scope: Features/Results -> Controls/Results (namespace TombIDE.ScriptingStudio.Controls.Results;
    rewrite the four ResultStyles.xaml pack URIs); ProblemsService and ProblemsState to a top-level
    Problems/; ScriptCatalogQuickPickProvider into Features/ScriptCatalog; MotionSettings to
    Hosting/; Hosting/Shortcuts for the shortcut cluster (ShellShortcutSources renamed
    ShellShortcutSourceProvider); the DarkUI.WPF.Tests golden paths that pin TombIDE XAML.
- Risk: medium [XAML] [PATH]. Check: B, T(TombIDE.ScriptingStudio.Tests, TombIDE.Wpf.Tests,
    DarkUI.WPF.Tests), TOOLS, REGEN, RENDER.
- Depends on: L49.
- Findings: tide-studio-5, tide-studio-6, tide-studio-7, features-layering-12, tide-wpf-7, tide-wpf-9,
    tide-wpf-10, tombide-verifier-6.

#### L51. TombIDE.Wpf Views by slice

- Goal: TombIDE.Wpf/Views/<Slice>/ mirroring TombIDE.Presentation/<Slice>/ (C1 rule 5).
- Scope: the 76 files in TombIDE.Wpf/Views; shared sections into Views/Shared/; resource
    dictionaries into Themes/ (or Resources/); x:Class, xmlns, the Program.cs pack URI, the
    TombIDE.Wpf.Tests usings, the DarkUI.WPF.Tests goldens, release.yml paths-ignore and the test skip
    lists.
- Risk: high [XAML] [PATH]. Check: B, T(TombIDE.Wpf.Tests, DarkUI.WPF.Tests), TOOLS, REGEN, RENDER,
    SMOKE (every TombIDE page).
- Depends on: L50.
- Findings: tide-wpf-8.

#### L52. TombIDE tests layout

- Goal: TombIDE tests mirror the source; shared test support in one place.
- Scope: Tests/TombIDE.Core.Tests (Presentation tests under Presentation/{Shell,LevelManager,
    PluginManager,Game}), Tests/TombIDE.ScriptingStudio.Tests (Features/ split to mirror the source,
    helpers into Infrastructure/), the nine support files that TombIDE.Wpf.Tests links from Core
    tests into Tests/Shared/TombIDE/, SourceScanner into Tests/Shared/Architecture with a neutral
    namespace, the scripting test fixtures into Tests/Shared/Scripting/; Tools/ViewRender links
    updated in every commit. TombIDE.Fixtures stays a linked folder, not a project.
- Risk: medium [PATH]. Check: B, T(TombIDE.Core.Tests, TombIDE.Wpf.Tests,
    TombIDE.ScriptingStudio.Tests, TombLib.Scripting.Tests), TOOLS.
- Depends on: L51, L36.
- Findings: tide-tests-8, tide-tests-12, tide-tests-13, tide-tests-14, tide-tests-15, tide-tests-17,
    other-tests-verifier-4, features-layering-13, lib-tests-8.

#### L53. Library tests layout

- Goal: library tests mirror the source.
- Scope: Tests/TombLib.Tests (namespaces TombLib.Test -> TombLib.Tests; 15 loose root files into
    folders named after the production assembly or namespace), Tests/TombLib.Scripting.Wpf.Tests
    (helpers into Infrastructure/; TestTheme.cs renamed to match its class),
    Tests/DarkUI.WPF.Tests (71 root files into Hosts/, Tokens/, Controls/, Theming/).
- Risk: low [PATH] (DarkUI guard tests read paths). Check: B, T(TombLib.Tests,
    TombLib.Scripting.Wpf.Tests, DarkUI.WPF.Tests) with the same test counts.
- Depends on: L52.
- Findings: lib-tests-3, lib-tests-12, lib-tests-13, lib-tests-14.

### Phase 5: optional modernization

#### L54. Central Package Management

- Goal: Directory.Packages.props with transitive pinning (C3).
- Scope: Directory.Build.props, Directory.Packages.props (new), every csproj including Tools,
    Libs/Update-NickelonyPackages.ps1, Libs/Update-NGScripterPackages.ps1.
- Steps: move every version into PackageVersion items; keep NickelonyVersion and IrisScriptVersion
    as properties the scripts rewrite; cover IconPipeline's SharpVectors reference and the
    PackageDownload; shorten the transitive-version comment only once pinning replaces it.
- Risk: medium (transitive pinning can change what resolves). Check: restore the solution and every
    Tools csproj, diff all project.assets.json files before and after, B, T-all, OUT.
- Depends on: L29, L53.
- Findings: build-config-2.

#### L55. .slnx (done)

Done: the solution is `Tomb Editor.slnx`.
