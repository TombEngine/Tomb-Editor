# NOTES TL-SPLIT: TombLib.Compilers and the pinned project graph

Item TL-SPLIT (TombLib layering), on branch `agents/TL-SPLIT` from `7e48c1633`. No agent commands: the item adds no
command, query, argument or setting.

## What was built

Commits, in order:

1. `Move the level compilers of TombLib into TombLib.Compilers` (moves and project files only): `git mv` of the 97
   files of `TombLib/TombLib/LevelData/Compilers` to `TombLib/TombLib.Compilers/LevelData/Compilers`, every rename 100%.
   New `TombLib.Compilers.csproj` with the settings of TombLib (`net10.0`, `AnyCPU`, `AllowUnsafeBlocks`, `Nullable`
   disable, `InternalsVisibleTo TombLib.Tests`) plus root namespace `TombLib`; it references `TombLib.Data` alone and
   takes the packages only the compilers use (DirectXTexNet, Microsoft.IO.RecyclableMemoryStream,
   System.IO.Hashing). `TombLib.csproj` drops those three and keeps SkiaSharp and the System.IO.Pipelines anchor.
   `TombLib.Data` gives `InternalsVisibleTo` to `TombLib.Compilers` in place of `TombLib` (the compilers use `TextGrid`
   and `QuantizationHelper.ConvertAlpha`; nothing else of TombLib needs internals of the data). Solution entry.
2. `Reference TombLib.Compilers where the compilers are used`: `TombEditor.csproj` and `TombLib.Tests.csproj` get the
   reference (the only two projects that use the compilers); the layering map places the compilers in
   `TombLib.Compilers` and the source scan reads the three projects; the hygiene test's comment allow list follows
   the moved file.
3. `Pin the project graph of TombLib to its layers`: `Tests/TombLib.Tests/Architecture/TombLibProjectGraph.cs` (every
   project of the `TombLib` folder, its layer, its pinned references, and what each layer may use) and
   `TombLibProjectReferenceTests.cs` (4 tests, read the project files, no build needed, run on Linux):
   - `EveryTombLibProject_IsInTheGraph`: a new project under `TombLib/` must be placed, a gone one removed;
   - `EveryTombLibProject_ReferencesThePinnedProjects`: direct references equal the pins (unpinned and stale both fail);
   - `PinnedReferences_FollowTheLayers`: a pin stays in its layer or goes to a layer that `ProjectLayer.MayUse` lists,
     so a pin cannot be edited to add an upward edge;
   - `NoTombLibLibrary_ReachesTheCompilers`: no project of the folder reaches `TombLib.Compilers`, directly or
     transitively; the failure prints the path (checked by hand: adding the compilers to `TombLib.Rendering` fails it
     with the paths through `TombLib.WPF` and both workbench WPF projects, and fails the pin test).
4. `Describe TombLib.Compilers and the project graph in the TombLib docs`: `docs/tomblib.md` (three projects, layer
   table, new section "The project graph" with a picture, the image decoder and internals notes), compiler source
   paths in `compiler-fixes.md`, `detail-geometry.md`, `diagonal-halves.md`, `level-building-guide.md`,
   `pathfinding.md`, `portals.md`; `work-plan.md`; status of TL-34 in `tomblib-architecture.md`; `agents.md` names
   `TombLib.Data` for the seam check (it said `TombLib`).
5. These notes and the Windows checks.
6. Review fixes: `docs/tomblib.md` says after the layer table that the rank is a total order for the source scan and
   that the project graph keeps `TombLib` off the compilers, and the Tests paragraph is rewrapped at 120 columns; these
   notes list the fourth duplicate reader of project references and the proposed AGENTS.md text.

## The graph now

```
applications   TombEditor, WadTool, SoundTool, TombIDE, NgXmlBuilder
                  |                           |
WPF               | (Tomb Editor only)        TombLib.WPF, TombLib.Workbench.Wpf(.Hosting),
                  |                           TombLib.Scripting.Wpf, TombLib.Theming.Wpf, TombLib.Icons
                  |                           |
rendering         |                           TombLib.Rendering, TombLib.Rendering.Graphics
                  |                           |
compilers and     TombLib.Compilers           TombLib, TombLib.Updates
support           |                           |
data              TombLib.Data <--------------+

beside the layers, without user interface: TombLib.Scripting and its languages, TombLib.Workbench
```

Before: `TombLib` held the compilers, and `TombLib.Rendering`, `TombLib.WPF`, `TombLib.Workbench.Wpf`, `TombEditor.Core`,
WadTool, SoundTool, TombIDE and NgXmlBuilder all linked them through it. Now only TombEditor (and through it the tests and
tools that reference it) and `TombLib.Tests` do. The dependency manifests of WadTool, SoundTool and TombIDE no longer
list `TombLib.Compilers` or DirectXTexNet; Tomb Editor's lists both.

## What moved where, and why

- **The compilers** (`LevelData/Compilers`, 97 files): to the new `TombLib.Compilers`. Same folder inside the project
  and the same namespaces (`TombLib.LevelData.Compilers...`), root namespace `TombLib`, as `TombLib.Data` did. So no
  `using` changed anywhere, the layering map, its exception lists and every doc path relative to a project
  (`LevelData/Compilers/...`) stay valid. The namespace rename to `TombLib.Compilers`, and with it the flattening of
  the folder to the project root, is the separate scripted change.
- **Everything else stays in `TombLib`**, which keeps its assembly name. Choice: after the compilers left, `TombLib`
  holds exactly the code that rendering and the WPF libraries need from it (Graphics: animation poses, bones, frustum,
  gizmo base, picking; Input: keys, pointer and drag events, viewport motion) plus the application support that the
  tools share (Undo, Logging, Configuration, RecentFileList, PopupEnums, ShellLauncher, SingleInstanceManagement,
  UserData, WadSoundPlayer, the SkiaSharp image decoder, `IWindowOwner`). It is therefore already the "small core"
  the item allowed as a new project, with no compilers in it. Moving Input and Graphics into a further new project
  would leave `TombLib` with only application support and would add a project and a reference to every consumer
  for no layering gain: every user of Input and Graphics (TombLib.Rendering, TombLib.WPF, TombEditor.Core, the apps)
  already references `TombLib`, and none of them needs the compilers. `TombLib.Data` would be the wrong home: Input
  and the gizmo are viewport interaction, not level or wad data, and `TombLib.Data` stays the data model usable alone.
  `TombLib.Rendering.Graphics` cannot take Graphics: it references nothing of the suite, and the animation types use
  the wad model. Keeping `TombLib` also keeps the assembly name stable for anything that loads it by name: the
  `version` resource of `Logging` (executing assembly), `SuiteUserData.GetToolOfAssembly` (entry assembly, unaffected),
  the packaging (`Pack-Suite.ps1` copies every `*.dll`, so `TombLib.Compilers.dll` ships with no script change). No
  TombIDE plugin or loader path names TombLib assemblies.
- **`TombLib.Compilers` references `TombLib.Data` only**, not `TombLib`: the compilers use none of the support code.
  The graph is two columns on the data, which is clearer than stacking the compilers on application support.
- In the layer map of the sources (`TombLibLayerMap`), the ranks stay Compilers 3, TombLib 4: the rank is a total
  order for the source scan; the project graph test is what keeps `TombLib` off the compilers. `docs/tomblib.md`
  says so right after the layer table.

## Behaviour

No behaviour change in the applications. One difference for hosts that use the compilers without `TombLib`: the
SkiaSharp decoder (JPEG and GIF) registers itself from a module initializer of the `TombLib` assembly. Before, running a
compiler ran `TombLib` code and so registered it; now a program with only `TombLib.Data` and `TombLib.Compilers` reads
JPEG and GIF only once some `TombLib` code has run. Tomb Editor touches `SuiteUserData` (TombLib) at the start of
`Main`, as before. `docs/tomblib.md` says so.

## What was checked (Linux)

- Full solution build, Debug x64: 0 errors (also after each commit's state that is meant to compile: TombLib and
  TombLib.Compilers alone after commit 1, the solution after commit 2).
- Warnings: `TombLib.Data`, `TombLib.Compilers` and `TombLib` built with `--no-incremental` give the same 138 unique
  warnings as `TombLib.Data` and `TombLib` at the base, with paths read relative to the project. No new warnings in
  the touched test files.
- Tools outside the solution: `Tools/AgentReference` and `Tools/DependencyAudit` build with 0 errors;
  DependencyAudit over TombEditor, WadTool and SoundTool: 0 forbidden dependencies.
- Tests, no new failure against `Tools/CloudSession/linux-test-baseline.txt` (newfail.sh):
  - TombLib.Tests: 951 passed, 99 failed (all baseline), 0 new. All compiler goldens pass byte for byte where they run
    on Linux: ClassicCompiledOutput (16, the 16 Windows goldens not run), TombEngineCompiledOutput (16, 17 not run),
    TombEngineCollision 16, RoomVertex 16, RoomGeometry 9, TexturePacking 17, CompiledObjectTables 2, Pathfinding 14,
    PathfindingPreview 19, the layering tests 12 and the new project graph tests 4.
  - TombEditor.Core.Tests: 260/309 passed, 0 failed; with Lavapipe (`VK_DRIVER_FILES=.../lvp_icd.json
    TOMBEDITOR_VK_VALIDATION=1`): 309/309 passed, so every render test passes.
  - TombEditor.Tests 223 passed, 0 new; TombIDE.Core.Tests 1191 passed, 0 new; WadTool.Tests 116 passed, 0 new;
    TombLib.Workbench.Tests 252 passed, 0 new.
  - `dotnet test Tests/TombLib.Data.Tests`: 86/86 passed.

## Check on Windows

- Build Debug and Release x64; run every test project. In particular TombLib.Tests (the `WindowsGolden` compiled
  output goldens must be unchanged: do not regenerate), TombEditor.Tests and TombLib.Data.Tests.
- Output check: the Release output is the same file set as before plus `TombLib.Compilers.dll`, `.pdb` (and
  `.deps.json` if libraries get one); `DirectXTexNet.dll` and its native `runtimes/win-x64` files still in the output.
  Run `Installer/Velopack/Pack-Suite.ps1 -SkipPack` for the required-files check.
- Smoke Tomb Editor: compile a classic (TR4/TRNG) and a TombEngine level (DirectXTexNet BCn compression runs from the
  new assembly), the enemy pathfinding preview, a level with JPEG and GIF textures. Start WadTool, SoundTool and TombIDE
  once (they no longer list the compilers in their dependency manifests).
- `Tools/ViewRender` and `Tools/ViewRender/StudioViews` were not built here (they need WPF rendering); build them.

## Not done, and follow-ups

- **AGENTS.md is not edited (review finding, left for the owner).** The review rightly found that AGENTS.md is now
  stale: it still says TombLib is two projects with the compilers in `TombLib`. It was left again in the review fix,
  because AGENTS.md is the agent rules file of the repository and a workflow message is not the owner's approval to
  change it. Proposed text, ready to apply in its own commit:
  - Architecture and Composition, replace the bullet "TombLib is two projects: ..." with: "TombLib is three projects:
    `TombLib.Data` (the level and wad data, plain .NET, usable alone), `TombLib.Compilers` (the classic and TombEngine
    level compilers and the pathfinding generators, on `TombLib.Data` alone) and `TombLib` (the native image decoders,
    and the renderer and application support, on `TombLib.Data`; it does not reference the compilers). Put new
    TombLib code in the layer and project that `docs/tomblib.md` names for it; the layering and project graph tests in
    `Tests/TombLib.Tests/Architecture` enforce the map."
  - Namespace exceptions: "`TombLib.Data` sets its root namespace to `TombLib`" becomes "`TombLib.Data` and
    `TombLib.Compilers` set their root namespace to `TombLib`", and "keep the namespaces they have in `TombLib`" becomes
    "keep the namespaces they had in `TombLib`", and "between the two projects" becomes "between the three projects".
    The new project already follows the rule (root namespace `TombLib`, folder `LevelData/Compilers`), so this only
    completes the list.
- The namespace rename `TombLib.LevelData.Compilers` -> `TombLib.Compilers` and flattening `LevelData/Compilers/` to
  the project root: the separate scripted change. It must also update `TombLibLayerMap` entries and placement rules
  (`LevelData/Compilers/...`), `TombLibLayerExceptions` paths, the test folders `Tests/TombLib.Tests/LevelData/Compilers`
  and the doc paths.
- Candidates to leave `TombLib` later (not needed for this layering; docs/tomblib.md already says settings, processes
  and UI code go to `TombLib.Workbench` or the applications): `Configuration`, `RecentFileList`,
  `SingleInstanceManagement`, `ShellLauncher` and `UserData` are application support; `PopupEnums` is UI vocabulary.
  Moving them is a design decision for the owner, since `ConfigurationBase` is persisted by type name (namespace move
  fine, name kept).
- Duplicates seen, not merged (outside this lane): reading `ProjectReference` items from a project file now exists in
  four test projects, `Tests/TombIDE.Core.Tests/Architecture/NewProjects.cs` (`ProjectReferencesOf`),
  `Tests/TombLib.Theming.Wpf.Tests/ThemingArchitectureTests.cs`,
  `Tests/TombLib.Scripting.Tests/Architecture/ScriptingProjects.cs` (`ReadProjectFile`, which also reads the package
  references) and the new `TombLibProjectGraph.ReadProjectReferences`. Each parses with `XDocument`, replaces `\` by
  `/` and takes the file name without extension; one shared helper in `Tests/Shared` (for example
  `Tests/Shared/ProjectFiles.cs`, linked like the other shared files) would serve all four.
- The architecture-plan picture of a facade `TombLib` that references all lower libraries is not followed on purpose:
  a facade would make every consumer of `TombLib` link the compilers again.
