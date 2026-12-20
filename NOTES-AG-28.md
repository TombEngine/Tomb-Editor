# NOTES: AG-28, enemy pathfinding preview

## What was built

The editor runs the unified pathfinding generator (`TombLib/TombLib/LevelData/Compilers/Pathfinding/`) on demand,
without a compile, and answers where each kind of enemy can walk and whether one place reaches another.

TombLib, `LevelData/Compilers/Pathfinding/Preview/`:

- `PathfindingPreview.Build(level)` runs `PathfindingGenerator.Generate` on the rooms in the order the engine's compiler
  numbers them (`GetRearrangedRooms()` for the classic engines, `level.Rooms` for TombEngine) with
  `PathfindingRules.ForGame`, so the boxes, overlaps and zones are the ones the level file gets. It reads zones by kind
  (`EnemyZone`: skeleton, basic, crocodile, water, amphibious, human, flyer; each engine has its own five or six),
  the box of a sector, a box's floor in world units, overlaps, and whether an overlap keeps to a zone's rule.
- `PathfindingPreviewCache` keeps the preview until the level changes, holding each level weakly
  (`ConditionalWeakTable`, as `SeamCache` and `TileAnalysisCache` do), so a closed level goes with its preview: it
  builds again when the room list, or a stamp (`PathfindingInputStamp`, XxHash64 over every value the generator reads: game version, room
  size, position, type, exclusion flag, flip links, and per sector type, flags, floor and ceiling corners and splits,
  ghost blocks and portals) differs.
- `EnemyArea` counts the zones of a kind (boxes, sectors, rooms) in one flip state.
- `EnemyZoneMap` draws a zone kind as a layer on the grid of the text map (`TextGrid`, the same `z\x` frame and room
  cut as `RoomTextMap`): one letter per zone, `#` wall, `:` wall portal, `-` no box, `?` past the letters; each letter
  comes with its rectangles, floor range, slope, water and Lara flags.
- `EnemyReach.Find` answers whether an enemy of a kind at one place reaches Lara (`LaraOf`) or another place, searched
  as the engine searches for the kind (`EnemySearch`, `EnemySearches.Of`): for most kinds the same zone decides, and a
  breadth-first path over the overlaps of that zone shows the boxes on the way with rises, drops, jumps and monkey
  swings (capped at 200 boxes). Where the engine ignores the zone (flyers, and in the classic engines swimmers, from TR3
  on and in TombEngine: TRX `LOT_CreateZone` and `Box_SearchLOT`, TombEngine `CreateZone` and `CanExpandToBox`), the
  answer is a chain of overlaps over every box that exists in the flip state, without jumps (those enemies have no
  `can_jump`) and within the 20-sector step the engines give them; no chain is the outcome `NotConnected`. A kind whose
  zone no enemy of the engine searches (crocodile before TR4, human in TR1) gets no answer: `Find` throws and
  `pathfinding.reach` refuses with the engine note. The summary, each map layer and the reach answer carry `search`
  (`zone`, `everyBox` or `noEnemy`) so the model knows when the zones limit an enemy.
- `EnemyZoneNotes` gives, per engine and kind, the zone rule of the generator and what the engine checks on top.
- The only change to the generator classes: `PathfindingRules.WorldUnits(height)` (classic boxes store clicks,
  TombEngine world units), appended at the end of the three rules classes so the line references in
  `docs/pathfinding.md` stay valid. The generator output is unchanged; the pathfinding goldens pass.

TombEditor, `TombEditor/Commands/EnemyPathfinding/` (queries, on the allow-list, no undo step, no dialogs):

| Id | What it answers |
| --- | --- |
| `pathfinding.summary` | per kind: how the engine searches it, the zone rule, the engine's own limits, its zones (boxes, sectors, rooms), Lara's zone, warnings and limits |
| `pathfinding.map` | the `rooms.map` plan of a room (or area) and one zone layer per kind aligned with it |
| `pathfinding.sector` | the box of a sector (rectangle, floor, flags), its zone per kind, its overlaps |
| `pathfinding.reach` | whether a kind at one place reaches Lara or another place, searched as the engine does, the zones of both ends, the path |

All places are by room index and sector x/z; heights are world units, Y up. Every capped list has a count of what is
left (`warningsLeft`, `levelRoomsLeft`, `roomsLeft`, `zonesLeft`, `overlapsLeft`, `pathLeft`). The map has a `reading`
of its own: its grids hold no heights, and the floors of its zones are absolute. Shared files touched with the lines needed
only: `TombEditorServiceCollectionExtensions.cs` (registration), `TombEditorAgentRules.cs` (ids on the query
allow-list, one remarks line), the EN `TombEditor.json` (a `Pathfinding` block), `TombEditorAgentRulesTests.cs` (query
set and strict runs) and the `AgentCommands.txt` golden (four blocks, generated with `CommandDescriptor.Create` as the
existing blocks are).

`docs/pathfinding.md` has a new paragraph on the preview and a section "Slopes and steps for each kind of enemy": which
steep floors each engine leaves to which kind, the step rules of each zone, and the engines' own step and drop per
enemy from TRX `LOT_Setup` (`pathing/lot.c`), `Box_GetSetupZone` and `Box_SearchLOT` (`pathing/box.c`) and TombEngine
`InitializeSlot` and `CreateZone` (`Game/control/lot.cpp`) and `CanExpandToBox` (`Game/control/box.cpp`). Sources read
at TRX 674c77e and TombEngine ca19e7d.

## Names from the decompile

No file, type, field or method is named after the decompile (`Decompiled`, `dec_`): searched across the code. So there
is no rename commit. What remains is prose: the comments in `PathfindingRules.cs` and `PathfindingGenerator.cs` saying
the logic was decompiled from the original tools, the history in `docs/tomblib-architecture.md`, and two stale mentions
of the deleted `PathfindingDecompiled.cs` in `docs/diagonal-halves.md` (lines 73 and 291), plus
`Dec_CanSectorBeReachedAndIsSolid` in `NOTES-AG-17.md`. Left as they are; the diagonal-halves lines could point at
`PathfindingGenerator.cs` instead.

## Design choices

- The zone layer renderer lives in TombLib (`Compilers/Pathfinding/Preview`), with the preview: the Compilers layer may
  use `Analysis.TextViews`, and this way the layer is tested on Linux against the generator. Section 7 of
  `docs/tomblib-architecture.md` now says so.
- A search over every box keeps to the boxes that exist in the flip state. The engines do not test this for flyers,
  but no enemy flies through a room that is not there.
- `pathfinding.map` is its own query returning the `rooms.map` plan plus the layers, rather than a new layer option of
  `rooms.map`, to keep the shared text-view files untouched.
- A flip room is read in the flipped state; asking for it unflipped is refused. The base room can be read in either.

## Tests

Run on Linux (`Tools/CloudSession/run-tests-linux.sh`):

- `PathfindingPreviewTests`: for all 14 golden pathfinding levels and every game version, the preview's boxes, floors,
  overlap counts, zones and sector boxes equal what the compiler writes (parsed from `CompiledPathfinding.Dump`); the
  cache builds again only when something the generator reads changes; the preview keeps its room order.
- `EnemyZoneMapTests`: steps and slopes per kind on TR2, TR4 and TombEngine; the layer matches the text map grid.
- `EnemyReachTests`: steps, the pit jump, places in no box, Lara's place, a flipped base room; a TombEngine flyer that
  reaches a water room from a dry one although its zone keeps them apart (while a basic enemy does not); a flyer that
  searches every box takes no jump and needs a chain of overlaps (`NotConnected` between rooms with no portal); a
  zone no enemy searches (TR2 crocodile, TR1 human) gets no answer, while TR2 flyers search their zone.
- `PathfindingPreviewTests.TheCacheDoesNotKeepAClosedLevelAlive`: a level held only by the cache is collected.
- 62 tests pass with the pathfinding, layering, architecture and hygiene filters (after the review fixes); the whole of TombLib.Tests and TombEditor.Tests
  shows no failure outside `linux-test-baseline.txt` except the six new WPF tests below.
- Full solution build: 0 errors, no warnings in the touched files.

Need Windows (WPF): `Tests/TombEditor.Tests/Composition/PathfindingQueryTests.cs` (rows and text, summary, hall map,
flip room map, sector, reach before and after raising a row of the hall, a flyer reaching the water room above the
hall although its zone does not, refusals, no undo step) and the golden,
query-set and strict-run checks in `TombEditorAgentRulesTests`. They compile on Linux.

## Check on Windows

- `PathfindingQueryTests`, `TombEditorAgentRulesTests` (golden, allow-list, strict runs), `TombEditorCompositionTests`,
  and the room group tests (the `pathfinding.` prefix is new, `rooms.` is untouched).
- On a real level: compile it and compare a few boxes and zones with `pathfinding.sector`; edit a floor and see
  `pathfinding.summary` change without a compile.

## Not verified

- No real level was compiled; the equality with the compiler is checked on the golden test levels only.
- The engine notes come from reading the sources, not from running the games.

## Left out

- The drawn viewport layer: waits for the renderer rewrite.
- A zone layer inside `rooms.map` itself (see design choices).
- Simulating each enemy's own step and drop: the queries say where the zones join and quote the engine's limits, but
  a path is not checked against them.

## Review fixes

- `pathfinding.reach` gave a zone verdict for kinds whose zone the engine does not read: fixed as above (`EnemySearch`).
  Checked against the sources: TRX `LOT_CreateZone` and `Box_SearchLOT` (`use_fixed_fly_zone` from TR3 on, flyer
  setup without `can_jump`, step and drop of 20 sectors) and TombEngine `CreateZone`, `CanExpandToBox` and
  `InitializeSlot` (flyers: every box, no zone test, `CanJump` false, 20 sectors). The flyer and fly zone notes now
  say that these searches take no jumps, and that a TombEngine flyer keeps above water.
- The cache held the last level strongly from a singleton service: it now holds levels weakly.
- `warningsLeft` (summary) and `levelRoomsLeft` (map zones) added.
- The map's `reading` no longer quotes the click heights of `rooms.map`; the reach `flipped` and place `room`
  descriptions say that a flip room needs flipped true; the new prose of `docs/pathfinding.md` is wrapped at 120.
- The `AgentCommands` golden blocks of the four queries were regenerated on Linux with `CommandDescriptor.Create` (a
  throwaway test, not committed); the unchanged `pathfinding.sector` block came out byte-equal, which checks the method.

## Library candidates (IDEKit)

None.
