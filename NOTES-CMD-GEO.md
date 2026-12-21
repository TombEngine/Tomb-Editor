# CMD-GEO: the Geometry and Sectors commands out of Command.cs and EditorActions.cs

Branch `agents/CMD-GEO`, cut from `aeb98b08c`.

## What was built

Commands and their ids are unchanged:
- The legacy ids, titles, command types and the order of the `CommandHandler` table are unchanged. A script compared
  all 336 entries of the table with the base (name, title, type, order) and found them equal, so the keyboard layout
  dialog lists the commands in the same order. Menu, toolbar and key bindings were not touched.
- The agent cores are unchanged: `geometry.*` and `sectors.*` on `ISectorServices`, with the same arguments and
  results. `Tools/AgentReference` regenerates every reference with no change.

Commits, in order:
1. **Rename SectorCommandWrappers to GeometryLegacyCommands.** A `git mv` of the file and the rename of the type and its
   references (Command.cs, `SectorGroupTests`, the docs), with no other change, so history follows the file.
2. **Move the Geometry and Sectors legacy commands out of Command.cs.**
   - The bodies of the 70 Geometry and 17 Sectors entries moved to `TombEditor/Commands/GeometryLegacyCommands.cs`
     and `TombEditor/Commands/SectorLegacyCommands.cs`, following the pattern of `ObjectLegacyCommands`.
   - The class became static, and the Sectors commands moved on to `SectorLegacyCommands.cs`.
   - The selection reading moved to `SectorSelectionArguments.cs`.
   - Each table entry is now one line that calls its legacy command.
   - `ChoosePortalDestination` stays in EditorActions (see below), and `GeometryLegacyCommands.AddPortal` passes it.
   - `SectorGroupTests` now checks that every entry of the two groups is one call of its legacy command class.
3. **Share the selection steps of the Geometry and Sectors legacy commands.** `SectorSelectionArguments.Run` holds the
   read, run and report steps that each command repeated. `RunWithStepHeight` does the same for the four step-height
   commands.
4. **Move the sector edits of the Geometry and Sectors cores out of EditorActions.**
   - The sector edits the cores call are now WPF-free static classes in `TombEditor.Core/SectorEditing`:
     - `SectorRegionRaise`: the former `EditSectorGeometry`;
     - `SurfaceHeightEdits`: smooth, random, average, flatten, realign and quads;
     - `SectorShapeEdits`: splits, diagonal steps and walls, wall/floor/ceiling;
     - `SectorFlagEdits`: sector flags and force floor solid;
     - `WallGrid`: grid walls in three or five parts, and the squares variant.
   - Each edit changes the sectors only. `SectorServices` keeps the editor glue in the same order as before:
     - push the undo step;
     - run the edit;
     - `EditorActions.SmartBuildGeometry`;
     - raise the change events.
   - The bodies were moved verbatim. The only changes were taking the editor reads as parameters (the step height,
     the configuration flags, the random source).
   - `SectorServices.EditGeometry` and `SectorServices.FlipSplitDirection` replace the two EditorActions calls of the
     3D view (drag, brushes, the Q/A keys of the 3D view, the click on a split). The view creates them with
     `SectorServices.For(editor)`.
   - The Cut command and `CreateAdjoiningRoom` call the Core edits directly.
   - The portal message constants moved to `SectorServices`.
5. **Test the sector edits that moved to TombEditor.Core.** Linux tests in
   `Tests/TombEditor.Core.Tests/SectorEditing/` cover:
   - the corner guess of the diagonal step and its quarter turn, and the diagonal wall following the floor step;
   - the flip rules, and border walls staying as they are;
   - the majority rule of a flag toggle, and force solid;
   - the wall grid in thirds and in fifths, the squares variant, and a floor sector that is not gridded;
   - smooth corner, smooth random (shared corners), average, flatten and realign;
   - a plain raise against a smooth raise.
6. **Merge the floor and ceiling copies of the moved sector edits.** This commit does not change behaviour:
   - the floor and ceiling flips are one method, and so are the floor and ceiling diagonal steps;
   - the diagonal step and the diagonal wall share one corner guess;
   - the two wall grids share their helpers.
   - The order of the corner guess and its strict comparisons are kept. The loop order of the wall grid is kept too,
     because each wall reads the heights of the walls before it.
7. **Note the Geometry and Sectors command move and its Windows checks.** This file and `docs/windows-checks.md`.
8. **Review fixes** (see "Review fixes" below).

Sizes on the base and now:

| File | Base (lines) | Now (lines) |
| --- | --- | --- |
| `EditorActions.cs` | 6399 | 5218 |
| `Command.cs` | 2210 | 1873 |

## What is left in EditorActions, and why

- **`SmartBuildGeometry`**: the generic rebuild, with the SuspendRendering, RoomGeometryChange and ResumeRendering
  events. Many other commands use it.
- **`CreatePortal`**: `BuildingServices` shares it. `ISectorServices` is the agent-core interface, and portal creation
  is not one of its cores.
- **`SmoothSector`, `ShapeGroup`, `ApplyHeightmap`, `RotateSectors`**: the Geometry and Sectors commands do not call
  them. The tools of the 3D view and other families do. `SmoothSector` now calls `SurfaceHeightEdits.SmoothCorner`.
- **`GridWallsOfNewRoom`**: new. It is the new-room glue: the squares wall grid at the editor step height, then
  `room.Rebuild`. It has four callers:
  - `MakeNewRoom`;
  - `CreateAdjoiningRoom`;
  - the `Editor` constructor;
  - `LevelFileServices.CreateLevel`.
- **`CheckForRoomAndSectorSelection`**: other families use it.
- **`ChoosePortalDestination`**: the room chooser dialog of Add portal. `Commands/` is core and must not reference a
  `Features` slice (AGENTS.md, Feature Slices), and EditorActions already does, so the dialog stays there until a
  prompt seam replaces it. `GeometryLegacyCommands.AddPortal` takes the chooser as a `Func`, so tests give an answer.

No one-line forwarders were left behind for the deleted methods. All of their callers were migrated.

## What was checked (Linux)

- **Full solution build:** 0 errors. Touched files have no new warnings; the only warnings in them were already there
  (Panel3DMouseUp 77/83, Editor.cs 625/627, EditorActions 1129).
- **`newfail.sh` over TombLib.Tests, TombEditor.Core.Tests and TombEditor.Tests:** no new failures.
- **`TombLib.Data.Tests`:** 85/85 passed.
- **TombEditor.Core.Tests on Lavapipe, with validation:** 241/241 passed.
- **`AmbientAccessRatchetTests`:** passed, so the counts are unchanged. The one `EditorAccessor` mention moved from
  the wrappers to `SectorServices.For`. No `Editor.Instance` or locator use was added, and `Editor` was not extended.
- **`SectorGroupTests.TheEntryOfEveryLegacyCommandOfTheGroupsIsOneCallOfItsLegacyCommands` and the matching
  `RoomGroupTests` check:** passed.
- **`Tools/AgentReference`:** no change.
- **After the review fixes:** full solution build with 0 errors (the only warning in a touched file is the old one in
  EditorActions, now at line 1128); `newfail.sh` over TombEditor.Tests and TombEditor.Core.Tests: no new failures
  (TombEditor.Core.Tests 192 passed, 49 Vulkan tests skipped without a device, 0 failed; in `SectorGroupTests` only the
  table check runs on Linux, the rest need WindowsBase and are in the baseline).

## What is not verified

- The characterization goldens. `CommandEffectsTests`, `UndoRoundTripTests` and the host variants need WindowsBase,
  so they cannot run on Linux. The glue keeps the exact event order of the base. The goldens must stay
  byte-identical; do not regenerate them.
- The 3D view by hand: drag, brushes, Q/A keys, the click on a split, the Cut of sectors, new rooms and digging.

## Check on Windows

- Run these with no golden change, and without `TE_UPDATE_GOLDENS`:
  - `CommandEffectsTests` and `CommandEffectsThroughTheHostTests`;
  - `UndoRoundTripTests` and `UndoRoundTripThroughTheHostTests`;
  - `CommandCatalogTests`, `HotkeyLoaderTests` and `RandomCommandTests`.
- Run `SectorGroupTests` and `RoomGroupTests` in `TombEditor.Tests`.
- Keyboard layout dialog: the Geometry and Sectors commands are listed in the same order, with the same titles and
  keys.
- By hand, check that each of these is one Ctrl+Z:
  - Q/A/W/S raise and lower, plain and smooth (Alt);
  - the Drag tool on a selection;
  - the height brushes;
  - Alt+click flip of a floor split, and the same on a ceiling split;
  - Ctrl+X (Cut) of a sector area;
  - Smooth, Average, Flatten, Reset, Realign, Convert to quads and Random (smooth and sharp);
  - Grid walls in 3 and in 5 parts, and the squares variant;
  - Set floor, ceiling and wall, and the diagonal floor step, ceiling step and wall;
  - the sector flags, and Toggle force floor solid.
- Also by hand:
  - Add portal: the room chooser comes up when there are several candidate rooms, and the messages are shown when the
    area is at a corner or has no candidates.
  - A new room, an adjoining room and a new level get their walls gridded as before.
  - The 3D view repaints after each edit.

## Review fixes

- The rename of `SectorCommandWrappers.cs` is now its own commit with only the rename (AGENTS.md, Moving Files and
  Types); the content changes follow in the next commit. The branch was rebuilt from the base for this; the trees of
  the later commits are those of the first round apart from the fixes listed here.
- `ChoosePortalDestination` went back to EditorActions, so `TombEditor/Commands` gained no reference to
  `TombEditor.Features` and no dialog code.
- EditorActions lost two unused `using` directives (`TombLib.LevelData.SectorEditing` and
  `TombLib.LevelData.SectorServices`).
- `docs/selection-mask.md` names `SectorRegionRaise.Apply`, `SectorRegionRaise.RoomsTouched` and
  `Room.RaiseSectorStepWise` where it still named `EditSectorGeometry` with old EditorActions lines.
- `Randomize` shares the read, the step-height guard and the report of `RunWithStepHeight`, which now has an overload
  that hands the core the selection and the step height.

## DRY notes

- Every geometry core now goes through one `EditRoomGeometry` helper in `SectorServices`, which does the undo step,
  the edit and the rebuild.
- Each legacy command is one call over `SectorSelectionArguments.Run`.
- The floor and ceiling copies of the flip and of the diagonal step were merged, and so was the corner guess.
- The two wall grids share their helpers.

## Library candidates (IDEKit)

None. These are Tomb Editor sector edits.

## Left out

- `ShapeGroup`, `ApplyHeightmap`, `RotateSectors` and `SmoothSector` stay in EditorActions. They belong to the tools of
  the 3D view and the Transform family, not to the Geometry and Sectors commands.
- `CreatePortal` stays in EditorActions for the reason given above.
- The Textures parts were not touched; another change edits them in parallel.
- `docs/god-files.md` does not exist on the base, so there were no ceilings to lower.
