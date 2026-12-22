# GF-10B: Command.cs retired, the command table classes renamed to Interactive

Branch `agents/GF-10B`, cut from `7308d285d`. The second half of item GF-10 of `docs/god-files.md` section 5, plus the
owner-approved rename of the classes of the command table from `Legacy*` to `Interactive*`. A pure move, delete and
rename: no command id, name, friendly name, type, key, menu entry, setting, claim, table order or body changed, no core
was added and no agent command changed (`docs/agents/tombeditor-commands.md` is unchanged;
`dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check` reports every reference current). The set and
order of the 346 registered commands is the same as at the base commit, checked by a script that expands the
`AddTo` calls of the table, sorted by type and in raw order (`cmdorder.py`, adapted to the new file names).

## What was built

Commits, in order:

1. **Move the command table types out of Command.cs and delete it.** `git mv TombEditor/Command.cs
   TombEditor/CommandHandler.cs`: `CommandHandler` keeps the lookup (`GetCommand`, `Commands`), the static constructor
   that makes the one `InteractiveCommandTable` and passes it to every `<Family>InteractiveCommands.AddTo`, and the
   bodies that open windows of feature slices (`EditObjectTransform`, `RemapTexture`, `SearchTextures`,
   `EditAmbientLight`, `ApplyRoomProperties`, `Search`, `EditLevelSettings`, `EditOptions`). `CommandType`,
   `CommandObj` and `CommandArgs` move to `TombEditor/Commands/CommandType.cs`, `CommandObj.cs` and `CommandArgs.cs`
   (namespace `TombEditor.Commands`, one type per file); ten test files that used them without that namespace import
   it. Everything that named Command.cs follows: the two Command.cs measures of `GodFileRatchetTests` go with the file
   (only the two EditorActions.cs measures remain), the source scans of `CommandCatalog` and `CommandIdSourceTests` no
   longer skip it (CommandHandler.cs has no `GetCommand("...")` call, so the golden does not change), the family tests
   (`LegacyClaim.ReadOneLineEntries`, `LegacyCommandFamilyTests`, `RoomGroupTests`) no longer assert that Command.cs
   declares no entry of the type (each entry is still proven one line of its block), and a comment of
   `MainWindow.xaml.cs` names the Windows block.
2. **Delete the call count of the god file scan.** `GodFileScan.CountCalls` counted the `AddCommand` entries of
   Command.cs, its only measure; with the file gone only its own test called it, so both are deleted.
3. **Delete LegacyCommandContributor.** It declared the entries that no group claims, and every one of the 346 is
   claimed (by fifteen groups and the undo contributor), so it declared nothing. Its registration in
   `AddTombEditorCommandHost` is gone, and the docs that named it (the groups that claim no entry, `ICommandGroup`,
   `CommandGroupContributor`, the descriptors, the key contributor, the composition) say which group declares a
   command instead. Tests:
   - `EveryLegacyCommandIsClaimedByAGroup_SoTheLegacyContributorDeclaresNone` becomes
     `EveryInteractiveCommandIsClaimedByExactlyOneGroup` (now the guard that matters: an unclaimed entry would be in
     no catalog).
   - `TheLegacyContributorLeavesOutWhatAGroupClaims` and `TheContributorResolvesOnceBeforeTheEditorExists` are deleted
     with the contributor; the catalog test still builds the host before the editor exists.
   - `CommandGroupSeamTests`: the stand-in group claims everything that the Shell group claims (the types Windows and
     Settings and its General commands), so the catalog of the stand-in rig is the catalog of the editor plus the
     stand-in cores; `AcrossTypesGroup` claims the types View, Windows and Settings plus the General commands of the
     View and Shell groups, minus `DrawPortals`, and the test checks that the excluded command is in no catalog of
     that rig. `LegacyClaim.Verify` no longer checks the contributor.
   - `AmbientAccessRatchetTests`: the EditorAccessor ceiling of TombEditor drops from 87 to 85.
4. **Rename the classes of the command table from Legacy to Interactive** (names only, the files keep their names):
   `LegacyCommandTable`, `LegacyCommandDescriptors`, `LegacyCommandStates` -> `InteractiveCommandTable`,
   `InteractiveCommandDescriptors`, `InteractiveCommandStates`; `RoomLegacyCommands`, `ObjectLegacyCommands`,
   `LightLegacyCommands`, `LevelFileLegacyCommands`, `EditLegacyCommands`, `ViewLegacyCommands`,
   `WindowLegacyCommands`, `SettingsLegacyCommands`, `GeneralLegacyCommands`, `GeometryLegacyCommands`,
   `SectorLegacyCommands`, `TexturingLegacyCommands`, and also `ClipboardLegacyCommands` and
   `NavigationLegacyCommands` (the bodies of the Edit entries that the Clipboard and Navigation groups claim, the same
   kind of class) -> `<Family>InteractiveCommands`. Tests: `LegacyClaim` -> `InteractiveClaim`,
   `LegacyCommandFamilyTests` -> `InteractiveCommandFamilyTests`, `LegacyCommandContributorTests` ->
   `InteractiveCommandHostTests` (the contributor is gone; the class tests the interactive commands in the host).
   Members and locals named after them: `LegacyCommandIds` (undo contributor, LevelSetup) -> `InteractiveCommandIds`,
   `RunLegacy` -> `RunInteractive`, `LegacyUndoId`/`LegacyRedoId` -> `InteractiveUndoId`/`InteractiveRedoId`,
   `s_legacyIds` (palette rows) -> `s_interactiveIds`, `RefusingLegacyContributor` -> `RefusingInteractiveContributor`,
   the locals `legacy`, `legacyNames`, `legacyId` that hold table commands. Test methods whose names say
   `LegacyCommand(s)`, `LegacyIds`, `LegacyBody`, `LegacyWrappers`, `LegacyUndoAndRedo` or `LegacyName(s)` of the
   table entries (38 of them) say `Interactive...`. Comments, XML docs and assertion messages: "legacy table" ->
   "command table", "legacy command(s)/id(s)/wrapper(s)/body(ies)" -> "interactive ...", and in the characterization
   tests the run of the table without the host ("legacy run/driver/test") -> "direct run/driver/test", as the code
   there already called it (`RunDirect`, `directSteps`).
5. **Rename the files** (git mv, rename detection 100% but the family test, 82%, whose paths change): the 17 class
   files and the three test files. The tests that read a block by its path follow, and the path-keyed last section of
   `CommandCatalog.txt` now names `Commands/CopyPaste/ClipboardInteractiveCommands.cs: Copy`, regenerated by a
   script that reproduces `CommandCatalog.ScanSources` (the rest of the section and of the golden is byte-identical).
6. Docs: `docs/god-files.md` (title note, status line, section 1 rewritten: the command table, how an entry reaches
   the host, the interactive bodies; the section 2 note and the All row, 337 / 346; section 4; the GF-10 row done;
   section 6, the measures and the group tests), class names in `docs/editor-state.md`, `docs/selection-mask.md`,
   `docs/wpf-apps.md`, `docs/wadtool-architecture.md` (one class name) and `docs/windows-checks.md` (old sections
   name the renamed classes and tests, a GF-10B section), the Linux test baseline, and this file.

## Where CommandHandler went, and why

The item allowed `CommandHandler` "where it fits best" as long as the bodies that open feature windows stay reachable
without a new `Commands/` -> `Features/` reference. Its static constructor names eight view models of feature slices,
so it cannot go under `Commands/` without that reference, and splitting the bodies into another class only to put the
lookup in `Commands/` would add a seam whose one job is to hide the reference. It stays at the root of the project,
namespace `TombEditor` unchanged (so none of its callers changed), beside `Editor.cs` and the other older code that
names feature slices; `docs/god-files.md` section 1 says so. The three data types have no such reference and go to
`Commands/`, as section 4 planned.

## Nullability

`CommandType.cs`, `CommandObj.cs`, `CommandArgs.cs` and `CommandHandler.cs` have `#nullable enable` at the top
(TombEditor has `Nullable` disabled). Command.cs only had a `#nullable enable` ... `#nullable restore` pair around its
usings; `CommandHandler.cs` now has the single directive. Enabling it on the moved files raised these warnings, all
fixed in a commit after the move (an earlier draft of this note said it would spread warnings to many callers; the
compiler reports only these):

- CS8618 on `Name`, `FriendlyName` and `Execute` of `CommandObj`: they are `required` (`AddCommand` sets all three).
- CS8618 on `CommandArgs.Editor`: it is a `required` field, and the two-argument constructor has
  `[SetsRequiredMembers]`. Every `new CommandArgs` of the suite and the tests already sets `Editor`.
- CS8601 at `InteractiveCommandDescriptors.Run`, which stores an owner that is `null` on purpose: `CommandArgs.Window`
  is `IWindowOwner?` (no owner is a real case: the tests and the characterization run without one).
- The two callers that then passed a maybe-null window to a non-null parameter: `KeyboardDialogLauncher.ShowAsync`
  takes `IWindowOwner?` (it hands the owner to `DialogHost.Show`, which accepts `null`), and
  `EditorActions.SetStaticMeshesColor` takes `IWindowOwner?` (it does not use the owner).
- CS8600 at `CommandHandler.GetCommand`: the `FirstOrDefault` result is `CommandObj?`, checked just after.

No new warning is left in a touched file.

## Tests run on Linux

- `dotnet build "Tomb Editor.slnx" -c Debug -p:Platform=x64`: 0 errors, no new warning in a touched file.
- `TombEditor.Core.Tests` (`dotnet test`): 335 passed, 49 skipped, 0 failed (`GodFileRatchetTests`,
  `AmbientAccessRatchetTests`, `GodFileScanTests` included).
- `TombLib.Data.Tests` (`dotnet test`): 88 passed.
- `TombLib.Tests` (`run-tests-linux.sh --new`, it needs the runtime trick): no failure outside the baseline
  (`RepositoryHygieneTests` included).
- `TombEditor.Tests` (`run-tests-linux.sh --new`): no failure outside the baseline. The tests of the moved and renamed
  code that need no WPF pass: `InteractiveCommandFamilyTests` (7 rows), the five `TheEntryOfEveryInteractiveCommand...`
  tests of the Rooms, General, View, Windows and Settings blocks, and the three `CommandIdSourceTests`.
- The claims of the rewritten seam tests were checked on Linux with a throwaway test (not committed): the stand-in
  group claims exactly what `ShellCommandContributor` claims, and `AcrossTypesGroup` claims the View and Shell claims
  minus `DrawPortals`. The tests themselves need WPF.
- `Tools/AgentReference --check`: every reference current.
- Command order: the 346 commands, by type and in raw declaration order, equal the base commit.

## Check on Windows

- Tests that need WPF and are renamed or rewritten here (baseline lines updated): `InteractiveCommandHostTests` (all,
  in particular `EveryInteractiveCommandIsClaimedByExactlyOneGroup`,
  `TheCatalogHoldsOneUniqueIdForEveryInteractiveCommand_AndTheIdsAreTheNamesOfTheGoldenCatalog`,
  `ARunThroughTheHostHasTheEffectOfARunOfTheInteractiveCommand`), `CommandGroupSeamTests` (all, in particular
  `AGroupDeclaresItsInteractiveIdsItself_SoTheCatalogHoldsEachIdOnce_WithTheDescriptorOfItsEntry` and
  `AGroupClaimsByTypeAndByName_SoALaneCanTakeACommandOfAnotherType`), every group test of `Composition/*` (they use
  `InteractiveClaim.Verify`), `Undo/UndoBridgeHostTests`, `Surfaces/*`, `CommandPalette/*` and
  `Agent/TombEditorAgentReferenceTests`.
- The characterization goldens, with no change and no regeneration: `CommandCatalogTests` (only the path-keyed line
  changed), `CommandEffectsTests`, `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests`,
  `UndoRoundTripThroughTheHostTests`, `DialogSkippedCommandTests`, `HotkeyLoaderTests` and `KeyBindings/*`.
- By hand: the menus (items, shortcut texts, a run of each family), the toolbar (buttons and toggles), a few keys of
  each family, the keyboard layout dialog (same order, titles, keys), the command palette (lists and runs), and the
  windows whose bodies `CommandHandler` passes in (Level settings, Options, Remap texture, Search textures, Search,
  Room properties, the object transform). `docs/windows-checks.md` has the list.

## Not verified, left out, kept

- Nothing of the WPF tests above ran here.
- Kept on purpose (real legacy formats, the old WinForms behaviour or old events): the settings and theme importers,
  the undo bridge (`LegacyUndoBridge`, `LegacyRun`, `LegacyBatch`, ...), the WinForms oracles of the tests, the legacy
  editor events and the test names about them, `Selection.Legacy` (the TR2 fixture), the legacy keys and hotkeys of
  the key bindings, `ToLegacy` of `ObjectServices` (the old rotation axis enum).
- Kept, ambiguous: the test-only ids `standin.legacy-caught` and `standin.legacy-escaped` of
  `RefusingInteractiveContributor` (strings of a stand-in, not names of the table); the words "legacy table" in
  `docs/wadtool-architecture.md` (lines 115, 204, 367, about Tomb Editor's table; left so this lane does not touch
  WadTool's doc beyond one class name while the WadTool lanes edit it). The stale baseline line
  `TheCoresHaveTheirKindsAndEnglishTexts_AndOnlyTheLevelSetupGroupClaimsLegacyCommands` (no test had that name) is
  deleted.
- Historical references are not rewritten: the `NOTES-*.md` files of earlier lanes, `docs/windows-report*.md`, the
  line references to Command.cs in `docs/diagonal-halves.md`, `docs/selection-mask.md`, `docs/editor-state.md` and
  `docs/work-plan.md`, and the Command.cs tables of `docs/god-files.md` section 2, which now say the file is retired.
- `ICommandGroup` and its registration stay: the claims are what puts each entry in the host, and the guard test reads
  them through it.

## Library candidates (IDEKit)

None: nothing here needed the library.
