# AG-22: building blocks for Tomb Editor

Branch `agents/AG-22`, cut from `a0cdf22c`. Built and tested on Linux only.

## What was built

A new command group, Building (`TombEditor/Commands/Building/`), with seven Actions, all on the allow-list in
`TombEditor/Agent/TombEditorAgentRules.cs` (not off by default). Each run is one undo step, named after the command,
like every core run (`TombEditorUndoContributor` groups the pushes of a run). A run that fails does not roll back, so
every block checks all of its arguments and plans the whole change before the first edit; a refusal leaves the level as
it was and answers why, with the numbers and the limit that was crossed.

| Id | Arguments | What it does and answers |
|---|---|---|
| `build.corridor` | `from`, `to`, `width` (1), `height` (1024), `floor?`, `at?` | Makes a new room between two rooms that are apart on one axis, with a flat floor and ceiling, and a wall portal at each end. Made with the editor operations of `rooms.create-adjoining` (`EditorActions.CreateAdjoiningRoomOrRefuse`), `SmartBuildGeometry` and `CreatePortal`. Answers the room as `rooms.get` reads it, both portals with their addresses, the openings, whether Lara crawls, and the step at each end. |
| `build.connect-rooms` | `from`, `to`, `area?` | Adds the portal between two rooms that touch: a wall portal where they overlap by the two border columns, or a floor/ceiling portal where one sits on the other. Refuses where a portal is already, and where the editor's own test (`PortalCandidates.Find`) would not take it. Answers both sides of the portal, the opening or gap, and notes. |
| `build.door` | `room`, `x`, `z`, `blocks`, `itemId`, `opener` (`trigger`, `switch`, `key`), `triggerArea?`, `openerRoom?`, `openerX?`, `openerZ?`, `openerWall?`, `openerItemId?`, `oneShot` | Places a door turned so that it closes the doorway on the side `blocks`, and what opens it: trigger sectors (the door's own sector by default), or a switch / key hole on a wall with its Switch or Key trigger plus a Trigger for the door, in the order the editor's own trigger dialog makes them. The moveables must be of their kind by the catalogs (`PlaceableCategories`). Answers the door, the opener, the triggers, the rotation and the sector that the door closes. |
| `build.stairs` | `room`, `area`, `up`, `rise`, `base?` | Flat rows that rise toward `up`; each step must be a walkable step, the rise must split into whole clicks, and the headroom over every row must be enough to stand. |
| `build.slope` | `room`, `area`, `up`, `rise`, `slide`, `base?` | A plane rising toward `up`; walkable (`slide: false`) must stay at or under two clicks per sector, a slide must be steeper. Same headroom rule. |
| `build.pit` | `room`, `area`, `depth`, `deadly`, `escapable` | Lowers the area below the lowest floor around it. Refuses a pit that cuts into a room below; `escapable` refuses a depth Lara cannot climb out of; `deadly` sets the death flag on the bottom. Answers whether she can climb out and whether the fall hurts. |
| `build.ledge` | `room`, `area`, `height`, `reachable` | Raises the area; `reachable` refuses a ledge higher than Lara climbs; the room over the top must be enough to stand or (where the engine has it) to crawl, and the answer reports whether Lara crawls on top. |

The ramp, pit and ledge answers carry the fingerprint of the area as `sectors.get` gives it, the movement limits they
were checked by, and notes (the step onto and off the block, an uneven approach, objects that keep their heights).

### The movement profile

All the blocks read the limits of Lara through one call, `BuildingServices.ProfileOf(Level)`, which is
`level.Settings.MovementProfile.ForGame(level.Settings.GameVersion)`: the movement profile of the level (AG-23), with
crawling dropped where the engine has none. The planners take the profile as an argument and never read it themselves.
The numbers in the descriptions (a step of 384, a climb of seven clicks, a headroom of 762) are the defaults; `rules.get`
answers the limits of the level, and every answer carries the limits it was checked by.

### Pure planning in TombLib

`TombLib/TombLib/LevelData/Building/` (namespace `TombLib.LevelData.Building`, no editor or UI state): `RampPlanner`,
`HeightBlockPlanner` (pits and ledges), `CorridorPlanner`, `ContactPlanner` (portals between touching rooms),
`DoorPlanner`, their plan records, `BuildSite` (shared checks and words), `FloorChanges` (how a change of floor
height reads for Lara: level, step, climb, too high, drop, hurting drop) and `BuildRefusedException`. The commands
turn `BuildRefusedException` into `CommandRefusedException`, so a refusal is Unavailable with the message.

### Numbers from the engines and the compiler

- Door rotation: a door closes the neighbor sector its rotation points to: 0 closes -Z, 90 closes -X, 180 closes +Z,
  anything else +X. Read from `InitializeDoor` in `TombEngine/Objects/Generic/Doors/generic_doors.cpp` (TombEngine) and
  `Door_Initialise` in `src/trx/game/objects/general/door.c` (TRX). Cited in `DoorPlanner`.
- Switch and key hole rotation: the engine lets Lara use one only when her heading is close to the object's rotation and
  then turns her to it (`TestLaraPosition` and `AlignLaraPosition` in `TombEngine/Game/collision/collide_item.cpp`), so
  the object gets the heading of Lara facing the wall. Cited in `DoorPlanner`.
- Heights in clicks for the classic engines: the floor data of the compiler rounds heights to clicks
  (`Clicks.FromWorld` in `TombLib/LevelData/Compilers/FloorData.cs`), so outside TombEngine every height a block writes
  is a multiple of 256. Cited in `BuildSite.HeightGrainOf`.
- Slide slopes: more than two clicks across a sector, the rule of `SurfaceShape.IsSteep` (`SectorSurface.HasSlope`).
- The step, climb, crawl, headroom and safe-drop numbers are those of `MovementProfile` (AG-12), which cites its sources.

### Shared files touched (only the lines needed)

- `TombEditor/Composition/TombEditorServiceCollectionExtensions.cs`: a using and three lines that register the group.
- `TombEditor/Agent/TombEditorAgentRules.cs`: a using, a remarks paragraph and the seven ids at the end of the list.
- `TombLib/TombLib.WPF/Resources/Localization/EN/TombEditor.json`: a `Building` block (category "Building blocks",
  titles and descriptions).
- `Tests/TombEditor.Tests/Composition/Goldens/AgentCommands.txt`: the seven blocks, generated by calling
  `CommandDescriptor.Create` on the built assembly; the same tool reproduces the `lights.relight` block byte for byte.
- `Tests/TombEditor.Tests/Composition/TombEditorAgentRulesTests.cs`: three lines that take the runs of
  `BuildingCommandTests.AgentRuns()`.

### Review fixes

- `FloorPlan.ApplyTo` calls `Sector.FixHeights(SectorVerticalPart.QA)` after it writes the floor, as
  `geometry.flatten` (`EditorActions.FlattenRoomArea`) does, so a pit, stairs or slope that lowers a floor keeps the
  extra floor splits of a sector at or below the new floor instead of leaving them above it.
- `build.door` also refuses a switch or key hole on the sector that the door blocks (in the door's room): the engine
  makes that sector impassable while the door is shut, so Lara could not reach the opener.
- At the wave 3 merge: under a ceiling portal `BuildSite.Clearance` has no limit, so a ledge, stairs or slope could be
  planned above the portal plane, and `FixHeights` then clamped it while the answer reported the plan. The planners now
  refuse a floor corner above the ceiling of a ceiling-portal sector (`BuildSite.RequireBelowCeilingPortal`), so what is
  answered is what is built. Stairs and slopes with a low `base` run the room-cut check of pits
  (`BuildSite.RequireNoRoomCut`, moved from `HeightBlockPlanner`), so they cannot lower a floor into a room below.

## Tests

On Linux (`Tools/CloudSession/run-tests-linux.sh TombLib.Tests -- --filter "FullyQualifiedName~LevelData.Building"`),
31 tests, all pass; the whole TombLib.Tests run has no failures outside the baseline:

- `RampPlannerTests`: stairs that the route finder walks without a climb, with the top at the rise and the drop off the
  end noted; stairs that rise west; the base from the floor before them; steps that are climbs refused; a rise that is
  not whole clicks refused in TR4 and taken in TombEngine; a low ceiling refused with the level untouched; a wall in the
  area refused; walkable against slide slopes; stairs under the pool's ceiling portal (`SpatialLevels.BankAndPool`)
  refused where a step would rise above the portal; stairs from a base that reaches into a room below refused.
- `HeightBlockPlannerTests`: an escapable pit and the route out; a pit too deep to escape refused, a deadly pit flags
  only its bottom; a pit into a room below refused; a ledge too high refused unless not reachable; a climbable ledge
  climbed on the route; a low ledge top crawled in TR4 and refused in TR2; a pit over a sector with an extra floor
  split leaves the split at or below its bottom (fails without the `FixHeights` call in `FloorPlan.ApplyTo`); a ledge
  under the pool's ceiling portal refused above the portal and built as planned below it.
- `CorridorPlannerTests`: corridors along X and along -Z with width and `at`, walked by the route finder between the
  rooms; rooms whose border walls lie on one another get a corridor one sector long; touching rooms and rooms that do
  not face each other refused; a room in the way refused unless the corridor
  passes over it; low, high and wide corridors refused.
- `ContactPlannerTests`: a wall portal and a floor portal planned and walked; an existing portal and rooms that do not
  touch refused.
- `DoorPlannerTests`: the four door rotations and the sectors they close; a door before a wall portal; a door against a
  wall refused; a switch needs a wall; trigger sectors must be free; the catalog category check; a flip room refused.

Windows only (not run here, compiled):

- `Tests/TombEditor.Tests/Composition/BuildingCommandTests.cs`: the table of the group (kinds and English texts),
  stairs then one undo restores the floor, a refused stair run leaves the floor alone, a corridor adds a room joined at
  both ends and one undo removes it, a door with its trigger and one undo removes both.
- `TombEditorAgentRulesTests` with the new runs (in the annex, a fresh room "Pier" added at (20, 0, 0) for the
  corridor) and the golden `AgentCommands.txt`.

## What to check on Windows

- Run `TombEditor.Tests` (`BuildingCommandTests`, `TombEditorAgentRulesTests`, `LocalizationKeyTests`). The agent-rule
  runs have not been executed: if a run does not complete on the fixture, its arguments in
  `BuildingCommandTests.AgentRuns()` are the place to fix (the connect-rooms run uses hall rows 5 and 6 beside the
  existing wall portal to the annex; the door run uses annex sector (5, 5) with the first TombEngine door id of the
  catalog).
- In the editor: the command palette shows the category "Building blocks" with the seven titles; each run is one
  "Agent ..." undo step.
- In game: a built door closes the doorway on the side given, and a switch built with it opens it.

## Not verified

- No command was run in the editor (WPF): only the planners ran, on Linux.
- The corridor room takes the room type, ambient light and flags of the first room, as `rooms.create-adjoining` does
  (a corridor from a water room is water). The answer says so in the field description.

## Left out

- Corridors that slope or turn: a corridor is straight with one flat floor; join rooms at different heights with a
  corridor and then `build.stairs` inside it.
- Doors and moveables in flip rooms (the editor refuses moveables there too).
- Stairs or slopes over diagonal steps and portals: such sectors are refused rather than reshaped.
