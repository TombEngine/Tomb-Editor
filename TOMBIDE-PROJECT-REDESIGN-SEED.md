# TombIDE project and template redesign (seed)

> Superseded by `TOMBIDE-WPF-REWRITE-PLAN.md` (2026-11-26). Where they differ, the plan wins.

Status: seed for a future plan, not a plan. Written 2026-11-20 next to `SCRIPTING-STUDIO-REDESIGN-PLAN.md`
(decision T25 there). The next step is to turn this into a phase plan with checkboxes, in the same style.

## Why

- The game project model in `TombIDE/TombIDE.Shared/NewStructure` (about 2.3k lines) has one class per engine
  (`TR1XGameProject`, `TR2GameProject`, `TR2XGameProject`, `TR3GameProject`, `TR3XGameProject`,
  `TR4GameProject`, `TRNGGameProject`, `TENGameProject`) that mixes project data (folders, levels, languages)
  with engine behaviour (executables, script paths, plugin support).
- Files: the live `.trproj` format is XML 1.0 (`LegacyTrprojFile`, `[XmlRoot("Project")]`); `GameProjectBase.Save`
  writes it. A 2.0 format (`TrprojFile`, `[XmlRoot("GameProject")]`) exists in code but never shipped: nobody
  has 2.0 files, so its classes and the 2.0 branches can be deleted rather than migrated (owner, 2026-11-21).
  `.trlvl` is XML (`TrlvlFile`, format 1.0, `LevelName`, `StartupFileName`).
- Templates ship inside the application: `TIDE/Templates` is about 317 MB.
  - `Presets/*.zip` bundle each engine's runtime with the project skeleton and defaults: TR3X 42 MB, TR2X
    37 MB, TR3 25 MB, TR1 24 MB, TR2 19 MB, TEN 7 MB, TRNG 2 MB, TR4 0.4 MB.
  - `Shared/` (PLAY.exe, `TEN External DLLs.zip`, `TEN Resources.zip`, splash.xml), `Extras/FLEP.zip`,
    `Sounds/`, `Defaults/` (game icons, TR4 resources).
- Behaviour is spread over `TRVersion.Game` switches: the new-project wizard
  (`TombIDE/TombIDE/Forms/FormProjectSetup.cs`, 665 lines, one `Install<Engine>Engine` method per engine),
  engine updates (`TombIDE.ProjectMaster/Services/EngineUpdate`: `TombEngineUpdateService`,
  `TRXUpdateService`), archive creation and the ProjectMaster settings services.
- Users of the model: TombIDE only (TombIDE forms, ProjectMaster services, TombIDE.Shared helpers, the
  Scripting Studio). Tomb Editor does not read `.trproj` or `IGameProject` today.

## Goals

1. Separate the concerns that are bundled today:
   - project manifest (what this project is),
   - engine package (runtime files, versioned),
   - project template (starting skeleton),
   - engine description (folders, script layout, language bindings, capabilities).
2. A small, declarative project file in the spirit of an SDK-style project: engine id and version, folders,
   levels, languages. Relative paths only, a schema, versioned upgrades.
3. Engines as data: an engine package manifest describes the executable, folder layout, script layout,
   language bindings (this is where the Scripting Studio's `ScriptEngineProfile` can come from), capabilities
   (plugins, custom script paths) and install steps. Adding an engine should not need a new C# class.
4. Templates like `dotnet new` templates: a manifest plus content, parameter substitution, versioned, and
   installable or updatable without a TombIDE release.
5. Transparent migration: old `.trproj` 1.0 and `.trlvl` files open and convert without data loss (2.0 never
   shipped and needs no support);
   the original is kept.
6. A UI-free model library (net8.0) with tests, usable by TombIDE and by other tools if they need project
   awareness later.

## Contract with the Scripting Studio

The studio reads the project only through `IScriptingStudioProjectSource` (defined in its hosting contract
project, implemented by TombIDE; Scripting plan T40), `ScriptWorkspaceFactory` and the contract table in
`SCRIPTING-STUDIO-REDESIGN-PLAN.md` section 2.7 (project root and name, script roots, engine folder and
executable, engine profile id, binding override, game languages, plugins folder, level list, change
notifications). The new model must provide every row of that table; the swap is then a new implementation
of that interface in TombIDE and nothing else in the studio.

The studio also keeps its per-project state in a `.tide` folder at the project root, next to the `.trproj`
(Scripting plan T46): `settings.json` (shareable project-scope settings and the language binding override) and
`state\` (machine-local, git ignored). The new model must keep the project root as that folder's parent, because
a project rename moves the root and the state moves with it, and must not scan, copy or ship it: the release
archive takes only engine subfolders today and must stay that way, and a custom script folder that equals the
root must not pull `.tide` into compiler staging. The model must also keep exposing the project's main script
file (`MainScriptFilePath` today), which the studio opens when a session has no tab to restore.

## TombIDE.Shared breakup

`TombIDE.Shared` (about 50 files, WinForms enabled) is part of this sweep (Scripting plan T27). It holds
unrelated concerns, and the name says nothing about any of them:

| Concern | Examples today | Destination |
| --- | --- | --- |
| Project model | `NewStructure/*`, `GameProjectIdentifier`, `Prj2Helper`, `TRXVersionHelper`, `LegacyProjectLevel` | The UI-free model library (goal 6) |
| App-wide shell state | `IDE` singleton and its event bus (including `ScriptEditor_*` events), `IDEConfiguration`, `Plugin`, `Enumerations` | TombIDE's shell, behind DI services instead of `IDE.Instance` |
| WinForms UI | `SharedForms/FormLoading`, `IProgressReportingForm`, `ImageHandling` | TombIDE or a TombIDE UI library |
| Scripting concerns | `DefaultLayouts`, `Docking/LegacyDockLayoutTypes`, `Messaging/Scripting`, `ScriptGenerator`, `TENApiService`, the `LuaApiBuilder` reference, the LuaLS extraction build target | The Scripting Studio or the language libraries (mostly moved during the studio work, T27) |
| Engine knowledge in helpers | `PathHelper.GetScriptFilePath` / `GetLanguageFilePath`, `GameVersionHelper` | Engine descriptions (goal 3) |
| General helpers | `PathHelper.RemoveIllegalPathSymbols`, `SharedMethods`, `XmlHandling`, `VSCodeUtils`, `LevelNameHelper` | TombLib, Toolkit equivalents, or the owning feature |
| Localization | `Resources/Localization`, `Strings` | TombIDE (or `TombLib.WPF` localization) |

Rules for the breakup:

- Start by extracting the project model into its own library; most other moves follow from that.
- Replace `IDE.Instance` with DI services one concern at a time (project selection, level selection,
  program close, script requests). The Scripting Studio already talks to TombIDE through its host contract and
  request API (T27), so it is not touched.
- Dependents to update: `TombIDE`, `TombIDE.ProjectMaster`, `TombIDE.REGSVR`, `Tests/TombLib.Tests`
  (`ScriptGeneratorTests`). The goal is an empty `TombIDE.Shared` that is deleted, not a renamed one.
- Pick names for the new assemblies by what they contain (for example `TombLib.Projects` for the model);
  avoid another catch-all "Shared" or "Common".

## Ideas to evaluate

- Engine package format: a folder or ZIP with an `engine.json` manifest; a small bundled set plus download and
  update (generalising the current engine update services); cached in user data.
- Project file: keep the `.trproj` extension with a v3 JSON format, or a new extension; schema-validated.
- Level projects: keep per-level files next to the `.prj2`, or list levels in the project file.
- TRNG plugins as package references in the project file.
- Reuse sister-library pieces: `Nickelony.Toolkit.Settings` (`JsonDocumentStore<T>` with upgrades and conflict
  policy), `AtomicFiles`, `FileOperations`, `LocalPaths`, `WorkspaceState`.

## Open questions

- Where engine packages come from (bundled, downloaded, both), and how they are trusted (signatures, hashes).
- Do projects pin an engine version (reproducible builds) or follow updates by default?
- Keep `.trproj` as the name and extension?
- How archive creation (`GameArchiveServiceBase`) and the ProjectMaster settings (launcher, splash screen,
  icons, logo) map onto engine packages and manifests. `.tide` never ships (Scripting plan T46).
- How the upcoming ClassicScript + Lua engine (Scripting plan D9) and TRX + Lua (T26) are described as engine
  packages.
- Where the library lives (`TombIDE.Shared`, or a new `TombLib.Projects` that other tools could reference).

## Sequencing

- Not a prerequisite for the Scripting Studio work (T25). It can start in parallel once the studio's
  project boundary exists (Scripting plan phase 5), or after the studio reaches parity.
- When it lands, replace TombIDE's implementation of the studio's `IScriptingStudioProjectSource` (Scripting
  plan T40) and, if needed, `ScriptWorkspaceFactory`; move the engine profile JSON files from
  `TombLib.Scripting.Engines` (Scripting plan T34) into engine package manifests.
- The `TombIDE.Shared` breakup runs in the same sweep; the studio-side groundwork (T27) happens during the
  studio work, so by then the studio depends only on its host contract and the adapter.

## Follow-ups

- TEN API stubs on project open (from Scripting plan T32): the Scripting Studio never generates the `.API`
  stubs or `.luarc.json`; engine install and update do (`TENApiService.InjectTENApi`). TEN projects created
  before that existed have neither and get no TEN API completion. When a TEN project opens, ProjectMaster
  checks for `<script folder>/.API` and `<script folder>/.luarc.json` and generates whichever is missing
  (never overwriting an existing `.luarc.json`), as the current studio did at start-up. Scheduled in the
  Scripting plan (phase 9, T45); it is a TombIDE change, not a studio change.

## Starting points

- `TombIDE/TombIDE.Shared/NewStructure/` (model, `.trproj`, `.trlvl`)
- `TombIDE/TombIDE/Forms/FormProjectSetup.cs`, `FormStart.cs` (new project, open project)
- `TombIDE/TombIDE.ProjectMaster/Services/EngineUpdate/`, `ArchiveCreation/`, `Settings/`
- `GlobalPaths.cs` (`TemplatesDirectory`, `PresetsDirectory`)
- `TIDE/Templates` in the build output (presets and shared files)
