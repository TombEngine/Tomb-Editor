# NOTES-WT-GOD-0

Slice WT-GOD-0 of docs/wadtool-architecture.md (section 4.5): the guards of the WadTool rework. No agent command was
added or changed; `docs/agents/wadtool-commands.md` is current (`Tools/AgentReference --check`).

## What was built

Commits, in order:

1. **Move only**: `GodFileScan.cs` and `AmbientAccessScan.cs` from `Tests/TombEditor.Core.Tests/Infrastructure` to
   `Tests/Shared` (namespace `TestSupport`, linked by `TombEditor.Core.Tests`).
2. **A rule table per app**: the shared scans keep only what any application needs, and each application keeps its
   measures and rules in its ratchet test class, beside its ceilings.
   - `GodFileScan`: `CountLines`, `CountCalls(source, method)`, `CountMethods(source, class)`,
     `CountNestedTypes(source, class)`, `AssertAtCeiling`, `AssertEveryCeilingNamesAMeasure`. A `GodFileMeasure` whose
     file name holds `*` sums the files it matches (the eight parts of `AnimationEditorWindowViewModel`).
   - `AmbientAccessScan`: `FindMemberUses(source, type, member)` (`Editor.Instance`, `DialogHost.Current`),
     `FindNames(source, name)`, `FindSubscriptions(source, event)` (`+=` only), `FindMutableStaticState`,
     `AssertProjectIsRead`, `AssertAtCeiling`, `AssertEveryCeilingNamesAProjectAndARule`.
   - `ProjectSources` (new, `Tests/Shared`): folder, project file and C# sources of a project; `EditorProjects` keeps
     only Tomb Editor's project names.
   - Tomb Editor's `GodFileRatchetTests` and `AmbientAccessRatchetTests` hold their measures and rules; ceilings
     unchanged (1785, 337, 4294, 157; 85, 83, 101, 24 and four zeros). The scan tests in
     `Tests/TombEditor.Core.Tests/Infrastructure` cover the two new finders (nested types, subscriptions).
3. **WadTool ratchets** in `Tests/WadTool.Tests/Architecture` (equal-to-ceiling, read the sources, start no WPF):
   `WadToolGodFileRatchetTests` and `WadToolAmbientAccessRatchetTests`. `WadTool.Tests` now references
   `Microsoft.CodeAnalysis.CSharp` and links the four scan files.
4. **Container checks**: `WadTool/Program.cs` builds with `ValidateScopes` and `ValidateOnBuild` in Debug (the
   `ValidateServices` constant of Tomb Editor) and ends the container with `ServiceProviderExit.DisposeAtExit`, also on
   the early return when the engine catalogs are missing. Every registration made by a constructor resolves (checked by
   reading each constructor: the window slot, dialogs, preview factory, tree focus, shortcut texts, host commands,
   bindings, reporters, shell, file and content services, the three contributors, run activity, user request, dialog
   host, message box, preset and colour services), so no registration changed and no late resolution needed a comment.
   The dialogs still take `Func<AgentToolController>` (the startup-cycle fix of bc8e27739). New test:
   `WadToolCompositionTests.TheServicesOfTheProgram_PassTheChecksOfADebugBuild_WhenTheContainerIsBuilt`, the
   counterpart of Tomb Editor's; it loads WPF types, so it is Windows only and added to the Linux baseline.
5. **Dead members deleted**, ceilings lowered.

### Ceilings at the final commit

| Ratchet | Key | Ceiling (design) |
|---|---|---|
| God file | `WadTool/WadToolClass.cs: lines` | 396 (419) |
| God file | `WadTool/WadToolClass.cs: nested event types` | 21 (23) |
| God file | `WadTool/WadActions.cs: lines` | 1011 (1170) |
| God file | `WadTool/WadActions.cs: methods` | 20 (25) |
| God file | `WadTool/Features/Dialogs/MeshEditor/MeshEditorWindowViewModel.cs: lines` | 1552 |
| God file | `WadTool/Features/Dialogs/AnimationEditor/AnimationEditorWindowViewModel*.cs: lines` | 2621 |
| Ambient | `WadTool: WadToolClass` (identifier mentions, not lines) | 128 (133 before the deletions) |
| Ambient | `WadTool: EditorEventRaised subscriptions` | 13 |
| Ambient | `WadTool: ServiceLocator` | 13 (the design counted 12; `Program.cs` configures it once more) |
| Ambient | `WadTool: DialogHost.Current` | 3 |
| Ambient | `WadTool: Mutable static state` | 3 (`Settings.Designer.cs` default instance, `WadToolSettingsStore.s_logLevels`, `WadActions.ReferenceWadPath`) |

WadTool.Core does not exist yet; its zero ceilings come with the project (WT-GOD-1 adds it to the project list of
`WadToolAmbientAccessRatchetTests`).

### What was deleted, and where its tests went

| Deleted | Callers | Tests |
|---|---|---|
| `WadToolClass.SelectedObjectEdited()` and `SelectedObjectEditedEvent` | none | none |
| `WadToolClass.AnimatedTexturesChanged()` and `AnimatedTexturesChangedEvent` | none raised it; the branch for it in `WadToolAnimatedTexturesContext` never ran and went too | none |
| `WadToolClass.ReferenceLevelChanged()` (the event stays: the `ReferenceLevel` setter raises it) | none | none |
| `WadToolClass.Dispose()` (empty) and `IDisposable` | tests only (`using var tool`, `ToolScope`, the theme picker harness) | the tests no longer dispose the tool object |
| `WadActions.ConvertSelectedObjectLighting`, `ConvertSelectedObjectUVMapping`, `ConsolidateSelectedObjectTextures` | tests only | `ConvertLighting_*`, `ConvertUvMapping_*`, `ConsolidateTextures_*` and `AfterConsolidateTextures_RoundTripIsLossless` now run `WadToolShell.ConvertLighting` / `ConvertUvMapping` / `ConsolidateTextures` (the path of the commands: `WadObjectOperations` inside `WadHistory.RunRecorded`) through `ToolScope.Shell`, with strict fake dialogs; goldens unchanged |
| `WadActions.ImportModelAsStaticMesh` | tests only (coverage list) | `ImportMesh_ObjFileAsStatic` now runs `WadContentService.ImportStatic` (the core of `static.import`) through `ToolScope.Content`, which runs the import step of `WadActions.ImportMesh` (`WadMesh.ImportFromExternalModel` through `WadMeshFiles.Import`); golden unchanged (see below) |
| `WadActions.UpdateBoneAbsolutePositions` (private) | none | none |

`ConsolidateTextures_WithNothingSelectedChangesNothing` asserted the message of the deleted method; on the live path a
consolidation without objects packs nothing and reports no change of the wad, which the test now asserts. The message
the user sees comes from `ConversionResultReporter`, whose tests are unchanged.

## Review fixes

- `ImportMesh_ObjFileAsStatic` built the static by hand (a copy of the deleted `ImportModelAsStaticMesh`). It now
  calls `WadContentService.ImportStatic(path, null, "Metasequoia MQO unscaled")`: `ToolScope` gives a `Content`
  service over its tool and the same history as `Shell`. The preset is the one at scale 1 whose other settings do not
  touch an untextured file (its only difference from the dialog defaults is the V flip of UVs the faces do not use), so
  the golden is unchanged and the case still reads the import step at the settings it had. The default preset
  ("Normal scale to TR scale", scale 1024) would change the golden only by that scale.
- Observed while checking that (pre-existing, not changed): for this .obj, which has no normals, the vertex normals of
  the mesh that `WadMesh.ImportFromExternalModel` returns have the length of the scale of the settings (1024 at the
  default preset, 1 at scale 1). The golden hash of the normals shows it. Not investigated whether a later step normalizes them.
- `TheServicesOfTheProgram_PassTheChecksOfADebugBuild_WhenTheContainerIsBuilt` now also registers the two services
  that `Program` registers itself (`ICustomGeometrySettingsPresetIOService`, `IColorPickerService`), so it builds the
  same constructor-made set that `Program` validates.

## Tests run on Linux

- `TombEditor.Core.Tests`: all pass (ratchets with unchanged ceilings, scan tests with the new rows); no new failure.
- `WadTool.Tests`: the two ratchets, the characterization (`Characterization/*`) and the coverage guard pass; no new
  failure against the baseline (the only new Linux failure is the composition test above, added to the baseline).
- `TombLib.Tests`: no new failure.
- Full solution build: 0 errors; no new warning in the touched files (`WadActions.cs` lost one).

## Check on Windows

Appended to `docs/windows-checks.md` ("WadTool guards: ratchets, container checks, dead members"):

- Start WadTool in Debug: the container builds with both checks; the window opens; Options > AI agents opens; close:
  the process ends. With the agent bridge on, closing withdraws the instance from the list of running instances.
- Run `WadToolCompositionTests` (the new Debug-checks test), `WadToolStartupGraphTests`, `OptionsThemePickerTests` and
  `OptionsLocalizationTests`.
- By hand: Tools > Animated textures still follows a change of the destination wad; the Selection menu conversions
  behave as before.

## Not verified

- That `ValidateOnBuild` passes in the real program: worked out by reading every constructor-made registration and
  covered by the new composition test, which can only run on Windows.
- `DisposeAtExit` at the real exit of WadTool (the agent bridge stopping within the ten-second cap).

## Notes for the merge

- `AG-GAPS-SUITE` adds commands in `WadTool/Commands` and `WT-EXPORT` changes `ExportMesh` in `WadActions.cs`: either
  can move a WadTool ceiling. After merging, run the two WadTool ratchets; a failing one names the new count, and the
  merge sets the ceiling to it (raising one needs a reason).

## Duplicates and choices

- TombIDE has its own reading of a project's sources (`NewProjects.SourcesOf` over `SourceScanner.EnumerateSources`
  in `Tests/TombIDE.Core.Tests/Architecture`, paths relative to the project) beside the new `ProjectSources`. Not
  merged here: TombIDE's tests are outside this slice and its scanner has other rules; a later change can point it at
  `ProjectSources`.
- Tomb Editor disposes `AppThemeService` after the container at exit; WadTool did not and still does not, to keep the
  exit as it was apart from `DisposeAtExit` (the process exits right after; worth aligning when the startup moves).
- The ratchet assertions moved into the shared scans so Tomb Editor and WadTool share one implementation of the
  equal-to-ceiling rule instead of two copies of the test bodies.

## Library candidates (IDEKit)

None.

## Left out

Nothing of the slice. The design's own counts in section 4.6 are kept as the design measured them; the ceilings
above are the current ones.
