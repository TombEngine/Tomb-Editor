# AG-25: rooms from a text blueprint

Branch `agents/AG-25`, cut from `a0cdf22c` (the integration commit with AG-00, wave 1 and wave 2). Built and tested on Linux only.

## What was built

One Action for agents, on the allow-list in `TombEditor/Agent/TombEditorAgentRules.cs` as recommended (it is one undo step), in a command group of its
own (`TombEditor/Commands/Blueprints/`, contributor `blueprints`, palette category Rooms, claims no legacy command):

| Id | Arguments | What it does |
|---|---|---|
| `rooms.build` | `blueprint`, `room?`, `x?`, `y?`, `z?`, `name?`, `slot?`, `portalRooms?` | Builds a new room (without `room`) or reshapes a room (with `room`) from a text blueprint, as one undo step. Answers the slot, name, size and position of the room, `built`, `resized`, `sectorsChanged` (the sectors of the plan and of the new portals), the new portals (the letter of the blueprint, the letter they have now, side, destination slot, sectors), and the plan, floor and ceiling grids of the result over the area of the blueprint (the same grids and legends as `rooms.map`), the portals of that area and a fingerprint. |

The blueprint format is the text map of AG-13 (`rooms.map`): one or more of the plan, floor and ceiling grids, each starting with a line that names it
(`plan`, `floor` or `ceiling`, a trailing colon allowed), then the rows as the map answers them: `z\x` and the x of each column, then one row per z from the
highest down, each starting with its z. Cells are split on spaces, so alignment does not matter. So an agent reads a room with `rooms.map` (layers plan,
floor, ceiling), edits the rows, and passes them back.

The rules (all in `RoomBlueprintPlanner`, described for the model in the command description):

- **Only what differs changes.** A cell equal to what `rooms.map` draws there keeps the sector as it is, so shapes the text cannot spell (uneven
  surfaces, diagonal floor steps, split directions, fractions beyond two decimals, extra splits, portals that do not open) survive a round trip. Writing back an
  unchanged map makes no change and no undo step.
- **Kinds come from the plan** (`.` floor, `#` wall, `F 7 L J` diagonal walls), **heights from the floor and ceiling grids** (`h`, `a>b`, `a<b`, `a^b`, `avb`
  in clicks relative to the room y; `a~b` is kept where drawn but cannot be built). A grid that is left out keeps what it would draw: a sector turned into a
  wall keeps its heights (as the editor's Set wall does), a diagonal wall turned into a floor keeps the height of its free half, a sector turned into a
  diagonal wall is flat at the height of the corner its free half keeps.
- **Agreement between grids** for a changed sector: the border is `#` or a portal letter, the same in every grid; a floor opening has the same letter in the
  plan and the floor grid; a wall has `#` in the floor and ceiling grids; a diagonal wall has one flat height.
- **Size.** A blueprint inside the room reshapes those sectors; one that covers the whole room and reaches beyond it grows the room to its size (new sectors
  start at the lowest floor and highest ceiling of the room, as the editor's crop does; the room moves when it grows west or south, objects keep their world
  places). A room never shrinks by a blueprint (`rooms.crop` does that); a room with a flip room keeps its size; growing past a wall portal is refused. A new
  room starts at x 0, z 0 and needs a plan grid; without floor and ceiling grids its floors are at 0 and its ceilings at 12 clicks (`Room.DefaultHeight`).
- **Portals.** Existing portals stay where the map draws them: a blueprint cannot remove, move or open one (`objects.delete` removes one). A letter that no
  portal of the room has marks a new portal on a rectangle of sectors: on the border a wall portal (no corners), inside an opening in the floor (plan and
  floor grids) or in the ceiling (ceiling grid). The editor finds the room on the other side with `EditorActions.FindPortalCandidates` (the same search as
  `geometry.add-portal`), filtered to the side the blueprint gives; `portalRooms` chooses when several rooms fit. A new floor or ceiling opening takes the
  heights of the other room there, so it opens and the map draws its letter; `Room.AddObject` copies the portal into the flip room of the room, and that
  copy's sectors are lifted the same way. The views hear an object Add for every portal that `AddObject` made (the portal, its flip copy and the portals
  back), as `EditorActions.CreatePortal` does.
- **Extra splits.** They cannot be written, so they are kept, but after a sector's floor or ceiling is set (by the blueprint or by a new opening) the
  builder calls `Sector.FixHeights` for that surface, as the editor does after its own height edits: a lowered floor pushes the floor splits down with it,
  a raised ceiling pushes the ceiling splits up.
- **Checks.** The floor must not rise above the ceiling of a changed sector. A new or growing room must be below the engine limit `RoomDimensions` of the editor's
  engine catalog (`TombLib/TombLib/Catalogs/Engines/<engine>/Limits.xml`: 32 for TR1 to TR5, unlimited for TombEngine; the same limit the editor warns about
  when rooms are merged, `EditorActions.MergeRoomsHorizontally`). A reshape that keeps the size is not checked, so a room that is already over the limit
  (an old level, or a merge the user confirmed) can still be edited. Heights in a cell are bounded to 1024 clicks up or down and a blueprint to 256 sectors a
  side; both are sanity bounds of the parser, not engine numbers. No number here comes from engine source code.
- **Refusals.** A bad blueprint throws `RoomBlueprintException` with the line and the column (counted from 1) of the first problem; the command answers it
  as InvalidArguments with the text "The blueprint cannot be built. Line L, column C: ...". A new portal that leads to no room or to several (without
  `portalRooms`) is refused as Unavailable, and the step puts the level back (the `RoomStructureUndoInstance` records the room and every room that a new
  portal could lead to before anything changes, and rolls back when the scope ends without a push).
- **Selection.** Left alone, except that a selection of sectors in a room that grew west or south moves with its sectors (listed with the other fix-ups in the
  remarks of `TombEditorAgentRules`).

Layering:

- Pure logic in `TombLib/TombLib/LevelData/Blueprints/` (namespace `TombLib.LevelData.Blueprints`). It edits the level model, so it is not in
  `LevelData/Analysis/`, which section 7 of `docs/tomblib-architecture.md` keeps for read-only analysis; it uses the map of `Analysis/TextViews`
  (`MapCells`, `PortalLetters`, `ClickText`, internal to the assembly) to compare with what the map draws, so editing depends on analysis and not the
  other way. Files: `RoomBlueprint` (the parsed grids, `BlueprintGrid`, `BlueprintCell`), `RoomBlueprintParser` (syntax, labels, cell syntax per grid), `BlueprintHeight`
  (height cells to surfaces), `RoomBlueprintException`, `RoomBlueprintPlanner` (what changes, every rule above, no mutation), `RoomBlueprintPlan` (plain
  records, and `CountChangedSectors`, the number that the answer reports), `RoomBlueprintBuilder` (create a room, reshape and grow a room, add a
  portal and meet the other room). No UI, editor or graphics dependency; the
  TombLib layering tests pass.
- The cell logic of the plan, floor and ceiling grids moved out of `RoomTextMap.MapGrid` into `MapCells` so the planner compares with exactly what the map
  draws; the map output is unchanged (the AG-13 tests pass). `PortalLetters` gained `PortalOf(letter)`, and `DescribeSide` became non-private;
  `RoomTextMap.PortalLetter(room, portal)` gives the letter of a portal to the editor.
- `TombEditor/Commands/Blueprints/BlueprintServices` is the thin command: arguments, the size limit, the free slot, the destinations of new portals, the undo
  step, rebuild and events, and the answer.

Shared files touched (one or a few lines each): `TombEditor/Agent/TombEditorAgentRules.cs` (the id in a new "Blueprints" block at the end of the list, and
`rooms.build` in the list of selection fix-ups in the remarks), `TombEditor/Composition/TombEditorServiceCollectionExtensions.cs` (registration after the
text views), `TombLib/TombLib.WPF/Resources/Localization/EN/TombEditor.json` (a `Blueprints` block after `TextViews`),
`Tests/TombEditor.Tests/Composition/TombEditorAgentRulesTests.cs` (a run of `rooms.build` in `Runs()`), `Tests/TombEditor.Tests/Composition/RoomGroupTests.cs`
(`rooms.build` joins the `rooms.*` ids of other groups) and `Tests/TombEditor.Tests/Composition/Goldens/AgentCommands.txt` (one block before `edit.undo`).

## Tests

Run on Linux (`Tools/CloudSession/run-tests-linux.sh TombLib.Tests`):

- `Tests/TombLib.Tests/LevelData/Blueprints/RoomBlueprintTests.cs` (all pass) on the level of `BlueprintFixture.cs` (a hall with an inner wall, the
  four diagonal walls, slopes in two directions, heights below zero and between clicks, a sloped ceiling, a west wall portal to an annex and a floor portal
  to a cellar): map, blueprint, new room, map again gives the same grids, portals included; an unchanged map of the AG-13 hall (uneven cells, flags,
  objects) changes nothing; an edited map written back gives the edited map (wall, a diagonal wall turned and raised, a slope flattened, a flat floor
  sloped, a ceiling slope); a part of a room changes only its sectors; a blueprint beyond a room grows it and moves it west with Lara staying in place; a
  new letter in the plan and floor grids opens the floor into the room below and counts its sector as changed; a new floor opening also opens in
  the flip room; a lowered floor and a raised ceiling push the extra splits along (both checked to fail without the fix); a plan-only new room; 9 parse refusals and 11 rule refusals each checked at
  their line and column; growing past a wall portal is refused.
- The whole of TombLib.Tests: no failure outside `Tools/CloudSession/linux-test-baseline.txt` (the AG-13 text view tests, the architecture and repository
  hygiene tests pass).
- The whole of TombEditor.Tests: no failure outside the baseline except the new `BlueprintCommandTests`, which start WPF.
- The golden block of `rooms.build` in `AgentCommands.txt` was generated on Linux with a scratch test, not committed, that calls
  `CommandDescriptor.Create<BuildRoomArguments, BuildRoomResult>` (the call the contributor makes); the earlier blocks are unchanged.

Need Windows:

- `Tests/TombEditor.Tests/Composition/BlueprintCommandTests.cs` (new): the group table and English texts; a TR2 room of 33 sectors can be reshaped
  (sectorsChanged 1) but not grown (refused, level unchanged); a new room and a reshape are one undo step each,
  and undo and redo restore the level dump; a new room lands in a free slot at the given place and the answer draws it; the hall's own map written back
  changes nothing and makes no step; a new letter on the east border of the fixture hall connects it to the annex; refusals (an unknown symbol with its line
  and column, a position given with `room`, a floor portal over no room) leave the level dump and the undo history as they were. The last one is the check
  of the rollback: the floor changes first, the portal then finds no room, and the step must put the floor back.
- `TombEditorAgentRulesTests` (the golden, the strict agent run of every listed Action, which now builds a 3 by 3 room at x 60, z 60 and checks the selection),
  `RoomGroupTests` (the `rooms.*` filter), `CommandGroupSeamTests`, `LegacyCommandContributorTests`, `TombEditorCompositionTests`.

## Check by hand on Windows

1. Run `Tests/TombEditor.Tests` (at least the tests above) and `Tests/TombLib.Tests`.
2. Open Tomb Editor: the command has no menu item; the command palette lists "Build room from blueprint" under Rooms like the other cores with required
   arguments.
3. With the agent bridge: `rooms.map` a room with layers plan, floor and ceiling, change a few cells, `rooms.build` it back, and compare the 2D map and the 3D
   view; undo it from the editor (one step named after the command). Build a room next to an existing one with a letter on its border and check the portal
   in the 3D view, and a floor opening into a room below (the floor of the opening should sit on the ceiling below with no gap or step).
4. Grow a room west with a blueprint whose columns start at -1 while a sector selection is on it: the selection should stay on the same sectors.

## Not verified

- Nothing ran through the real command host or the MCP bridge; the TombEditor side is compile-checked only. In particular the rollback of a refused new
  portal (`RoomStructureUndoInstance` disposed without a push) and `FindPortalCandidates` on a room built in the same step are covered by Windows tests only.
- Lighting: the rooms are rebuilt with the editor's relight setting, as the crop does; how the lighting looks after a build was not checked.

## Left out

- The objects and flags grids are refused with a message that names the commands for them (`objects.add`, `sectors.set-flag`): objects and triggers cannot
  be read back from one character.
- A blueprint does not remove, move, resize or open an existing portal, does not shrink a room, and does not resize a room with a flip room; each refusal
  names the command that does it.
- Uneven surfaces (`a~b`), diagonal floor steps, extra floor and ceiling splits and ghost blocks cannot be built from text; they are kept where the map draws
  them. A new portal cannot sit on a diagonal wall (a triangular opening).
- A new floor or ceiling opening copies the corners and the split direction of the other room's surface, but not a diagonal split of it. Its flip
  room's copy takes the surface of the base room of the other side, not of that room's flip room.
- The new room does not get the "grid walls of a new room" option of the editor's own new room (`Editor_GridNewRoom`), which is a setting of the user's UI.
- The status table in `docs/agents.md` was not updated; that file belongs to the coordinator.

## Library candidates (IDEKit)

None. The command uses the existing command, undo-group and refusal API as the other groups do.

## Review fixes (round 1)

- `sectorsChanged` counted only the sectors of the plan, so a blueprint that only added a portal answered 0 though it made a step. It now counts the
  union of the plan's sectors and the sectors of the new portals (`RoomBlueprintPlan.CountChangedSectors`); the field description says what counts.
- The builder set floors and ceilings without `Sector.FixHeights`, so a lowered floor could leave an extra split above it. Fixed in `Apply` and for new
  openings.
- The size limit refused any reshape of a room already over the limit. It is now checked for a new or growing room only.
- The blueprint code moved from `LevelData/Analysis/TextViews/` to `LevelData/Blueprints/` (namespace `TombLib.LevelData.Blueprints`), tests with it.
- Nits: every portal that `Room.AddObject` makes is announced to the views, and a new floor or ceiling opening is shaped in the flip room too.
- `Comments_DoNotCitePlansOrHistory` (repository hygiene) failed on the first round: comments said "of the plan" and "(plan" for the plan grid, which
  the test reads as a citation of a work plan. Those comments were reworded.

Run on Linux after these fixes: the whole of TombLib.Tests (no failure outside `Tools/CloudSession/linux-test-baseline.txt`), including the new
`ANewFloorOpeningOpensInTheFlipRoomToo` and `ALoweredFloorAndARaisedCeilingPushTheExtraSplitsAlong`, which were checked to fail with the fix taken out.
The new `ARoomOverTheEngineSizeLimitCanBeReshaped_ButNotGrown` and the `sectorsChanged` assert in `BlueprintCommandTests` need Windows (WPF); the planner
side of the first was checked on Linux with a scratch test, not committed.
