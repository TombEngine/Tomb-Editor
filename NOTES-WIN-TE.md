# NOTES: WIN-TE, the Tomb Editor and TombLib failures of the first Windows run

The first Windows run (report `docs/windows-report.md` on `claude/windows-checks`, tested at `e566aae4a`) listed the
failures that do not come from the display scale. This branch fixes items 1 to 6 and 13 to 15 of that list, adds the
`Delete.map-object` characterization case of #821, and fixes the Linux test baseline. No agent command was added; four
argument records of existing commands changed shape (item 1).

## What was built

One commit per item (`git log e93c82470..agents/WIN-TE`):

1. **Optional arguments that may be left out** (`TombEditor/Commands/Texturing/TexturingArguments.cs`). The command
   framework binds with `RespectRequiredConstructorParameters`, so a nullable record parameter without a default is
   required. `textures.apply` and `textures.clear` (`area`), `textures.copy-room` (`sourceArea`) and
   `animatedSets.add` (`name`) now default to null; each moved after the required parameters, so the order of the
   properties in their schemas changed. Every other argument record of Tomb Editor was checked by the new test below:
   these four were the only ones. The reference `docs/agents/tombeditor-commands.md` is regenerated, and the four
   lines of `Tests/TombEditor.Tests/Composition/Goldens/AgentCommands.txt` were written from the same catalog on
   Linux (the golden test needs WPF; the rest of the golden is byte-equal to what the reference catalog gives).
2. **Group categories.** `Seams`, `Pathfinding`, `TextViews`, `Blueprints`, `LightingAssistant`, `Playability` and
   also `LevelGuide` (same pattern, not in the report) got a `Category` key in
   `TombLib/TombLib.WPF/Resources/Localization/EN/TombEditor.json`, with the English text that the group showed
   before (Sectors, Rooms, Rooms, Rooms, Lights, Level build, Rules), and each contributor reads its own key. Nothing
   that the user or an agent sees changes.
   Linux tests (`Tests/TombEditor.Tests/Agent/TombEditorAgentReferenceTests.cs`, over the reference catalog that is
   composed without WPF): `EveryArgumentThatMayBeNullCanBeLeftOut` (uses the new
   `JsonSchemaCheck.FindRequiredNullableMembers` in `Tests/Shared/JsonSchemaCheck.cs`) and
   `EveryCommandHasItsEnglishTitleDescriptionAndCategory` (a text that the English file lacks shows as its key, such
   as `Seams.Category`).
3. **Agent end-to-end test.** The app cannot hit it: `Program.cs` builds the services from
   `WPFInitializer.InitializeWPF`, which registers `ILocalizationService` before `AddTombEditor`, and the bridge resolves
   it lazily. The test rig composed the editor without it; it now registers it as `TombEditorCompositionTests` does
   (fix in the test rig, not in the product). The summary of `TombEditorServiceCollectionExtensions` names the
   language service among what `WPFInitializer` provides.
4. **Walkthrough.** `docs/first-level-walkthrough.md` asks `level.check` for `["seams"]`; the answer now lists the
   seams check only, which is what the command answers. The full `level.check` later in the page keeps all five.
5. **Redo of an added trigger (product bug).** `AddSectorBasedObjectUndoInstance` (`TombEditor/Undo.cs`), which the
   legacy AddTrigger and the agent's `triggers.add` push, had no redo instance, so its undo cleared the redo list:
   the add of a trigger could never be redone, and an agent step that adds a trigger was not reversible. The redo now
   records the trigger before the undo deletes it, with the deletion record that the delete of a trigger uses
   (`ObjectsDeletionUndoInstance.Capture(EditorUndoManager, TriggerInstance)`), so it comes back at its place in the
   trigger lists of its sectors. New test `Tests/TombEditor.Tests/Undo/TriggerAddUndoTests.cs` (Windows only).
6. **Model removal count (test bug).** The fixture's hall has a flip room made by cloning the hall, and imported
   geometry is copied to flip rooms (`CopyToAlternateRooms`), so the level holds the crate twice.
   `importedGeometry.remove` counts the objects of every room, so 2 is right. The test now expects 2 and checks that
   the copy in the flip room lost its model too.
13. **Lua property script line endings.** `LuaPropertyScriptBuilder` ends every line with LF instead of
    `AppendLine`, so a TombEngine level compiles to the same file on every platform. Linux output and the portable
    goldens are unchanged; `docs/compiler-fixes.md` has the entry. The dump in `CompiledOutput.cs` is left as it is.
14. **TombLib.Data.Tests.** `PngWriterGoldenTests` is two tests: the portable golden `PngWriter.txt` holds the chunks
    without the compressed data, the filtered scanlines and the decoded pixels (plus the decode round trip); the
    compressed bytes (file size and checksum, IDAT length and CRC) are in `PngWriter.<platform>.txt` through
    `Golden.VerifyForPlatform`. `PngWriter.Linux.txt` holds exactly the bytes of the old golden. The cause of the
    `TombLibDataReferenceTests` failure was not the shared output folder: the test loaded each reference and read the
    platform of the implementation that the runtime loads, and on Windows the shared framework implementations
    (System.Console, System.IO.Compression and the like) and the Windows build of System.Drawing.Common are built for
    Windows. It now skips assemblies of the shared framework and package builds loaded from the `runtimes/<rid>`
    folder of the output, so it judges what TombLib.Data references the same way on every platform.
15. **UserPipes.** `Nickelony.Toolkit.UserPipes` is a net10.0 package that makes a per-user named pipe on Windows and
    a Unix socket elsewhere (IDEKit `src/Toolkit/Nickelony.Toolkit.UserPipes`). It is neutral and belongs with the
    agent bridge in the net10.0 workbench, so `WorkbenchArchitectureTests` allows it. The test failed on Linux too
    (it was missing from the baseline); it passes now.

Also:

- **#821 characterization case**: `Add("Delete", "map-object", ...)` in
  `Tests/TombEditor.Tests/Characterization/CommandCases.cs`, as NOTES-QW-TE1 gave it. Its golden does not exist yet.
- **Linux test baseline**: `Tools/CloudSession/run-tests-linux.sh` gains `--failures` (prints the failed tests as
  baseline lines, `<project> <method name>`, with the whole method name from the results file, never a display name)
  and `--new` (only the failures the baseline does not list). The lines that were the first word of a data-row display
  name (`A`, `An`, `No`, `The`, `Two`, `French`, `German`, `dropped`, `sharing`, `a`, `an`, `not`, and
  `ERROR_VIRUS_INFECTED`) are replaced by their methods, and the Tomb Editor lines were generated again from a
  run at the base commit, with the method names that `--failures` prints: one line per method, which drops the display names of the DynamicData rows (`AddBoxVolume`
  and the like, whose methods were listed already) and adds the WPF-bound
  `TheCoresOfTheGroupHaveTheirKindsAndEnglishTexts_AndTheGroupClaimsNoLegacyCommand` that the list missed. The other
  projects' lines were not regenerated (only the named lines changed).

## Tests run on Linux

- `TombEditor.Tests`: `TombEditorAgentReferenceTests` (the two new tests and `TheCommittedReferenceIsCurrent` pass;
  `TheReferenceDescribesTheCommandsAsTheProgramDoes` needs WPF, in the baseline);
  `FirstLevelWalkthroughTests.EveryCallIsACommandOfAnAgent...` (schema check of the walkthrough calls).
- `TombLib.Data.Tests`: the whole project (`dotnet test`), including both PngWriter tests and `TombLibDataReferenceTests`.
- `TombLib.Scripting.Tests`: `WorkbenchArchitectureTests` (12 pass).
- New-failure check against the baseline: `TombLib.Tests` (875 of 1013 pass, no new failure), `TombEditor.Core.Tests`
  (no failure), `TombEditor.Tests` (222 of 1580 pass; the one new failure is the new `TriggerAddUndoTests`, which needs
  user32 like every editor undo test and is added to the baseline), `TombLib.Scripting.Tests` (no new failure;
  `WorkbenchArchitectureTests` now passes), `TombLib.Data.Tests` (86 of 86 pass).
- `dotnet run --project Tools/AgentReference -p:Platform=x64`: Tomb Editor reference written, the other three current.

## Check on Windows

Everything below needs WPF or Windows and was not run.

- `TombEditor.Tests`, the failures of the report, which must pass now: `TombEditorAgentRulesTests`
  (`EveryCoreOnTheListRunsWithStrictDialogs_AndShowsNothing`, the two `NoListedActionTouchesTheSelection...` tests and
  `TheListOfTheCommandsOfAnAgentIsPinned...`, whose golden `AgentCommands.txt` has four lines written on Linux),
  `TexturingCommandTests.ApplyTexturesTheFloorsThatTheRuleTakes_AndOneUndoTakesTheRunBack`, the
  `TheCore...EnglishText(s)_AndTheGroupClaimsNoLegacyCommand` tests of `SeamQueryTests`, `PathfindingQueryTests`,
  `TextViewQueryTests`, `BlueprintCommandTests`, `LightingAssistantQueryTests` and `PlayabilityQueryTests`,
  `TombEditorAgentEndToEndTests`, `FirstLevelWalkthroughTests` (the full walkthrough),
  `LevelDataCommandTests.EachEditIsOneUndoStep_AndTheUndoAndTheRedoRestoreTheLevel` and
  `LevelDataCommandTests.ARemovedModelLeavesItsObjectsWithoutAModel_AndTheListFilterAndFingerprintCoverEveryPage`,
  `TombEditorAgentReferenceTests.TheReferenceDescribesTheCommandsAsTheProgramDoes`.
- New Windows-only test: `Undo/TriggerAddUndoTests`. Also run `Undo/*`, `RoomStructureUndo/*`, `UndoRoundTripTests`
  and `UndoRoundTripThroughTheHostTests` (no golden should change: no characterization case adds a trigger).
- `Delete.map-object`: run `CommandEffectsTests` with `TE_UPDATE_GOLDENS=1` once to write
  `Characterization/Goldens/Commands/Delete.map-object.txt`; review it (the light of the hall is deleted, no room is
  deleted, no confirmation), commit it, then run `CommandEffectsTests`, `CommandEffectsThroughTheHostTests` and
  `ThereAreNoGoldensOfCommandsThatAreNotRun` without the variable.
- `TombLib.Data.Tests`: write `Utils/Goldens/ImageCodecs/PngWriter.Windows.txt` with `TE_UPDATE_GOLDENS=1`
  (`TheCompressedBytesOfTheFilesAreWhatTheGoldenOfThePlatformSays` is inconclusive until then) and commit it;
  `TheFilesOfFixedPicturesHaveTheChunksAndScanlinesOfTheGoldenAndDecodeToThePictures` and
  `TombLibDataReferenceTests` must pass without the variable.
- `TombLib.Tests`: `TombEngineCompiledOutputGoldenTests.TheCompiledSectionsAreWhatTheGoldenSays` (13 rows) must pass.
  The `*.tombengine.windows.txt` goldens written on `claude/windows-checks` were written with the CR LF script, so
  after that branch is merged they differ in the size and checksum lines of the compiled file: write them again with
  `TE_UPDATE_GOLDENS=1` and the `WindowsGolden` filter, and check that only the TombEngine goldens changed
  (`Objects.tombengine.compressed.windows.txt` included); the `*.classic.windows.txt` goldens must not change.
- `TombLib.Scripting.Tests`: `WorkbenchArchitectureTests`.
- `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check` reports all four current.
- By hand in Tomb Editor: add a trigger with the trigger dialog, Ctrl+Z, Ctrl+Y: the trigger comes back; with two
  triggers on one sector, the trigger list keeps its order after undo and redo. In the 2D map, select the room of a
  light, pick the light in Objects in room and press Delete: the light goes, the room stays. The command palette shows
  the seams, pathfinding, text view, blueprint, lighting assistant, playability and level guide commands under the
  same categories as before.
- By hand, TombEngine: compile a level with Lua properties on Windows and run it: the properties apply as before.

## Library candidates (IDEKit)

None needed. The check that every nullable argument can be left out is a test of the suite over the schemas that the
framework already exposes (`CommandDescriptor.ParameterSchema`), not a rule of the library: WadTool's
`LuaPropertyValue.Value` is required and nullable on purpose (an agent sends null to remove a value), so the framework
must keep allowing that shape.

## Left out

- WadTool, SoundTool and TombIDE argument records were not changed (other lanes). A source scan found only
  `WadTool/Commands/WadObjectArguments.cs` `LuaPropertyValue.Value` as a nullable argument without a default, which is
  deliberate. `JsonSchemaCheck.FindRequiredNullableMembers` can be called from their reference tests if wanted.
- Items 7 to 12 of the report and the display-scale failures belong to other items.
