# GF-10A: the Geometry, Sectors and Textures families out of Command.cs

Branch `agents/GF-10A`, cut from `b5cb9fb1c`. The first half of item GF-10 of `docs/god-files.md` section 5, with the
rest of CMD-TEX: the last three families of the legacy table move out of `TombEditor/Command.cs` through the shared
`LegacyCommandTable`, as GF-02 to GF-09 did. A pure move of behaviour: no command id, title, type, key, menu entry,
claim, table order or body changed, no core was added, and no agent command was added or changed
(`docs/agents/tombeditor-commands.md` is unchanged; `dotnet run --project Tools/AgentReference -p:Platform=x64 --
--check` reports every reference current).

## What was built

Commits, in order:

1. **Move the Geometry and Sectors commands out of Command.cs.**
   - `GeometryLegacyCommands.AddTo(LegacyCommandTable)` (`TombEditor/Commands/GeometryLegacyCommands.cs`) declares the
     70 entries of the type Geometry, one line each, in the order of Command.cs: `AddPortal`, the 40 raise and lower
     keys (`RaiseQA1Click` ... `LowerUJ4Click`, the smooth ones included), `SmoothRandomFloorUp` ...
     `SharpRandomCeilingDown`, `RealignFloorToStepHeight`, `RealignCeilingToStepHeight`, `ConvertFloorToQuads`,
     `ConvertCeilingToQuads`, `SmoothFloor`, `SmoothCeiling`, `AverageFloor`, `AverageCeiling`, `FlipFloorSplit`,
     `FlipCeilingSplit`, `DetachFloorHalves`, `DetachCeilingHalves`, `JoinFloorHalves`, `JoinCeilingHalves`,
     `GridWallsIn3`, `GridWallsIn5`, `GridWallsIn3Squares`, `GridWallsIn5Squares`, `FlattenFloor`, `FlattenCeiling`,
     `ResetGeometry`.
   - `SectorLegacyCommands.AddTo(LegacyCommandTable)` (`TombEditor/Commands/SectorLegacyCommands.cs`) declares the 17
     entries of the type Sectors: `SetFloor`, `SetCeiling`, `SetWall`, `SetBox`, `SetDeath`, `SetMonkeyswing`,
     `SetClimbPositiveZ`, `SetClimbPositiveX`, `SetClimbNegativeZ`, `SetClimbNegativeX`, `SetNotWalkable`,
     `SetDiagonalFloorStep`, `SetDiagonalCeilingStep`, `SetDiagonalWall`, `SetBeetleCheckpoint`, `SetTriggerTriggerer`,
     `ToggleForceFloorSolid`.
   - Every body was already one call of a method of these two classes (CMD-GEO); it stays that call, and a body that
     took only the arguments of the command is now that method (`AddPortal`, `Reset`, which `ResetGeometry` calls,
     and `ToggleForceFloorSolid`), as GF-03 did. The claims are unchanged: Geometry claims its type, Sectors its type and the four commands of the
     selected portal.
   - Tests: `SectorGroupTests.TheGroupsDeclareTheLegacyIdsOfTheirTypes_...` checks each group with the shared
     `LegacyClaim.Verify` (it had its own copy of that loop); `SectorGroupTests.TheEntryOfEveryLegacyCommandOfTheGroupsIsOneCallOfItsLegacyCommands`,
     which read the entries from Command.cs, is replaced by two rows of `LegacyCommandFamilyTests` (Geometry, Sectors).
   - Command.cs 420 -> 332 lines, 115 -> 28 `AddCommand` entries (`GodFileRatchetTests` lowered).
2. **Move the Textures commands out of Command.cs.**
   - `TexturingLegacyCommands.AddTo(LegacyCommandTable, remapTexture, searchTextures)`
     (`TombEditor/Commands/Texturing/TexturingLegacyCommands.cs`) declares the 28 entries of the type Textures:
     `SwitchBlendMode`, `SetBlendModeNormal`, `SetBlendModeAdd`, `SetBlendModeSubtract`, `SetBlendModeExclude`,
     `SetBlendModeScreen`, `SetBlendModeLighten`, `SetTextureDoubleSided`, `SetTextureInvisible`,
     `ChangeTextureSelectionTileSize`, `RotateTexture`, `MirrorTexture`, `AddTexture`, `RemoveTextures`,
     `UnloadTextures`, `ReloadTextures`, `ConvertTexturesToPNG`, `RemapTexture`, `SearchTextures`, `TextureFloor`,
     `TextureCeiling`, `TextureWalls`, `ClearAllTexturesInRoom`, `ClearAllTexturesInLevel`, `EditAnimationRanges`,
     `ToggleNoOpacity`, `ToggleOpacity`, `ToggleOpacity2`.
   - 23 bodies were one call of a method of the class (CMD-TEX) and stay that call. The three portal opacity toggles
     are their one call of `EditorActions.SetPortalOpacity`, in the block, claimed by Sectors as before.
     `RemapTexture` and `SearchTextures` open windows of feature slices (`Features/Dialogs/TextureRemap`,
     `Features/Dialogs/FindTextures`), which `Commands/` does not reference, so Command.cs passes their bodies in, as it
     does for `EditObjectTransform`, `Search`, `EditAmbientLight`, `ApplyRoomProperties`, `EditLevelSettings` and
     `EditOptions`. The remap body lost a pair of braces and a local (`var vm = ...; DialogHost.Show(vm, ...)` is now
     `DialogHost.Show(new ...(args.Editor), args.Window)`); nothing else in a body changed.
   - Command.cs drops the `TombLib.LevelData.SectorEnums` using that only these entries needed.
   - Tests: a Textures row of `LegacyCommandFamilyTests` (each entry one line, the opacity toggles one call of
     EditorActions). The claim test `TexturingCommandTests.TheGroupClaimsTheTexturesCommands_...` already uses
     `LegacyClaim.Verify` and is unchanged.
   - Command.cs 332 -> 194 lines, 28 -> 0 `AddCommand` entries (`GodFileRatchetTests` lowered to 194 and 0).
3. Docs: `docs/god-files.md` (status line, section 1 on the legacy table and the legacy bodies, the Geometry, Sectors
   and Textures rows of section 2, the Geometry, Sectors and Textures rows and the example paths of section 4, the
   GF-01, CMD-TEX and GF-10 rows of section 5, three "Wrapped by" cells of section 8 that named the old
   `SectorCommandWrappers`), `docs/windows-checks.md` and this file.

Command.cs now holds no `AddCommand` entry. It keeps the static constructor of `CommandHandler` (one
`LegacyCommandTable`, passed to the `AddTo` of each of the twelve families, then the stable sort by type), the bodies it
passes in (`EditObjectTransform` and seven lambdas that open windows of feature slices), the types (`CommandType`,
`CommandObj`, `CommandArgs`) and the lookup (`GetCommand` and its two `ICommand` overloads), and the private `AddCommand`
that the table wraps. GF-10B moves those, deletes Command.cs and `LegacyCommandContributor`, and renames the classes.

The order of the registered commands was checked by a script (the `cmdorder.py` of the GF-07-08 merge, extended to
compare the titles too): the 346 commands after the stable sort by type are the same, in the same order, with the same
titles, as at the base, after each of the two moves.

## Decisions to review

- **The Geometry and Sectors blocks stay in `Commands/`, not in a `Commands/Geometry` folder.** The two groups, their
  service (`SectorServices`, `ISectorServices`), their ids, arguments and the classes of their bodies all sit directly in
  `Commands/` (as the Rooms group does), and the block of a family goes in the folder of the group that claims it.
  The GF-01 row of god-files.md planned a move of those files into `Commands/Geometry`; it never happened, and it would
  change the namespace of about fifteen files that parallel lanes touch (UNDO-GAPS works near `EditorActions` and the
  portal windows), for no change of behaviour. A move of the group files, when it is wanted, is its own commit.
- **The blocks are the existing body classes.** `GeometryLegacyCommands`, `SectorLegacyCommands` and
  `TexturingLegacyCommands` already held the bodies under the `<Family>LegacyCommands` name; their `AddTo` joined them,
  as `RoomLegacyCommands` and `ObjectLegacyCommands` hold both. No new class was needed.
- **The Textures block sits with Texturing.** Texturing claims 25 of the 28 entries; the three portal opacity toggles
  are claimed by Sectors and stay their one call of `EditorActions.SetPortalOpacity`, as the Edit block holds entries of
  four groups. The remarks of `TexturingLegacyCommands` name the exception.
- **The ratchet keeps a ceiling of 0 for the `AddCommand` entries** until GF-10B deletes Command.cs and its two
  measures; a new `AddCommand` call would fail it.

## Characterization

- Goldens not regenerated and not changed. `CommandCatalog.txt`: no moved body calls `GetCommand("Name")`, so its
  path-keyed last section does not change either.
- The bodies are the same delegates over the same methods, wrapped by the same `AddCommand` (which appends the log
  line), so both drivers (the legacy table and the host) run what they ran before.

## Tests run on Linux

- Full solution build (`dotnet build "Tomb Editor.slnx" -c Debug -p:Platform=x64`): 0 errors; no warning in a touched
  file.
- `TombLib.Data.Tests` (`dotnet test`): 86 passed.
- `TombEditor.Core.Tests` (`dotnet test`): 344 passed, 49 skipped (Vulkan), 0 failed; the ratchets
  (`GodFileRatchetTests`, `AmbientAccessRatchetTests`) included.
- `Tools/CloudSession/run-tests-linux.sh --new TombLib.Tests TombEditor.Tests`: no failure outside the baseline
  (`RepositoryHygieneTests` included). Passed on Linux: the seven rows of
  `LegacyCommandFamilyTests.EveryEntryOfTheFamilyIsOneLineOfItsBlock_AndAnEditorActionsBodyIsOneCall` (the Geometry,
  Sectors and Textures rows are new), and the one-line tests of `ModesGroupTests` and `ViewGroupTests`.
- `dotnet run --project Tools/AgentReference -p:Platform=x64 -- --check`: every reference current.
- `Tools/CloudSession/linux-test-baseline.txt` is unchanged: no new test needs WPF, the changed claim test
  (`TheGroupsDeclareTheLegacyIdsOfTheirTypes_AsInteractiveWrappersWithTheTitlesOfBefore`) keeps its name and is listed
  already, and the removed `TheEntryOfEveryLegacyCommandOfTheGroupsIsOneCallOfItsLegacyCommands` was not listed.

## What is not verified

- Everything that needs WPF or Windows: the characterization drivers, the claim tests, the seam tests, the surfaces and
  the editor itself.

## Check on Windows

- Run with no golden change, and without `TE_UPDATE_GOLDENS`: `CommandCatalogTests`, `CommandEffectsTests`,
  `CommandEffectsThroughTheHostTests`, `UndoRoundTripTests`, `UndoRoundTripThroughTheHostTests`,
  `DialogSkippedCommandTests`, `HotkeyLoaderTests` and `KeyBindings/*`. A golden difference is a bug to report, not a
  golden to regenerate.
- Run `Composition/SectorGroupTests` (the claim test now goes through `LegacyClaim.Verify` for each group),
  `TexturingCommandTests`, `LegacyCommandFamilyTests`, `CommandGroupSeamTests`, `LegacyCommandContributorTests`,
  `Surfaces/*` and `Agent/TombEditorAgentReferenceTests`.
- Keyboard layout dialog: the Geometry, Sectors and Textures commands are listed in the same order, with the same
  titles and keys.
- By hand (QWERTY defaults), geometry mode with sectors selected: Q, A, W, S, E, D, R, F with and without Shift and Alt
  (raise and lower; Alt smooths), Y, H, U, J (the diagonal steps), P (Add portal; with two candidate rooms the room
  chooser asks), Ctrl+3 and Ctrl+5 (grid walls), Ctrl+Alt+A to Ctrl+Alt+H (the random floors and ceilings),
  Ctrl+Alt+I and Ctrl+Alt+J (average). Q and A with an object selected move the object. The Geometry menu: every entry
  from Smooth random floor up to Grid walls in 5 (squares), Detach and Join halves, Flatten floor and ceiling, Reset
  all geometry. Undo each.
- By hand, the Sector Options panel (the Sectors entries have no default keys): floor, ceiling, wall, the diagonal
  floor and ceiling steps and the diagonal wall, box, death, monkeyswing, the four climb sides, not walkable, beetle
  checkpoint, trigger triggerer, force solid floor.
- By hand, face edit: Shift+1, Shift+2, Shift+3 (blend mode, double-sided, invisible), the rotate and mirror keys of the
  selected texture, Ctrl+Alt+T, Ctrl+Alt+V, Ctrl+Alt+W (texture floor, ceiling, walls), Ctrl+Alt+R (Remap texture:
  the window opens), and the Textures menu: Add texture, Remove all, Unload all, Reload all, Convert all to PNG, Remap
  texture, Texture floor, walls and ceiling, Clear all textures in room and in level, Search textures (the tool
  window opens, and a second click brings it to the front), Edit animation ranges.
- By hand, the toolbar's three portal opacity buttons on a selected portal (one Ctrl+Z each).

## Left out

- Everything GF-10B does: the types and the lookup to files of their own, the deletion of Command.cs and
  `LegacyCommandContributor`, the renames, and the deletion of the two Command.cs measures of `GodFileRatchetTests`.
- The move of the Geometry and Sectors group files into a `Commands/Geometry` folder (see Decisions).
- `EditorActions.SetPortalOpacity` stays where it is; GF-22 moves it with the sector flags and portals.

## DRY notes

- The Geometry and Sectors claim test used its own copy of the loop that `LegacyClaim.Verify` holds; it calls
  `LegacyClaim.Verify` now, and takes the portal opacity ids from `SectorsCommandContributor.PortalOpacityCommandIds`
  instead of a second list.
- The one-line check of the two blocks is a row each of the shared `LegacyCommandFamilyTests`, not a third copy of that
  check in `SectorGroupTests`.

## Library candidates (IDEKit)

None. The legacy table and its families are Tomb Editor's own.

## Review fixes

- docs/god-files.md, section 1: the counts were stale. The blocks declare 336 entries, one line each (337 `table.Add(`
  lines, one of them inside the `SwitchLayout` loop), and the loop adds `SwitchLayout1` to `SwitchLayout10`, so the
  table holds 346 entries at run time, the count in the first line of `CommandCatalog.txt`. The paragraph is rewrapped.
- docs/god-files.md, section 5: the P3P-5 dependency now says that `SectorCommandWrappers` became the blocks
  `GeometryLegacyCommands` and `SectorLegacyCommands`.
- These notes name the method `Reset` (the body of `ResetGeometry`) instead of the command id.
- Docs only; no code changed, so no test was rerun beyond the full solution build.
