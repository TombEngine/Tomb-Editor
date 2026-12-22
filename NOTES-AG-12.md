# AG-12 Spatial queries

## What was built

Pure logic in `TombLib/TombLib/LevelData/Analysis/Spatial/` (level model, Types and math only; no Graphics,
Compilers or WinForms):

- `MovementProfile` - one immutable record with the engine defaults: step 384, climb 1792 (7 clicks), crawl 400,
  headroom 762, swim 400, safe drop 2560 (10 clicks), water exit 511 (under 2 clicks), landing gap 2 sectors,
  grab gap 3 sectors, jump landing rise 256, jump grab rise 512. `ForGame` turns crawling off for TR1 and TR2.
  Each default cites the engine file and function it comes from (TRX and TEN sources). No level setting, settings
  UI or PRJ2 change.
- `SurfaceShape`, `RoomCell`, `LevelSpace`, `ColumnSpan`, `PointProbe` - collision surfaces (ghost blocks and
  diagonal splits included), heights at any point of a sector, and the vertical column at a world point through
  floor and ceiling portals (base rooms only; flip maps are not followed).
  Changed by W2-CLEAN: `SurfaceShape` is now `TombLib.LevelData.Analysis.SurfaceShape` (one folder up, shared with the
  text views of AG-13), and its tests are `Tests/TombLib.Tests/LevelData/Analysis/SurfaceShapeTests.cs`.
- `MovementRules`, `Move`, `MoveKind` - what Lara can do across each side of a sector: walk, crawl, climb, ladder,
  drop, swim, enter or leave water; or wall, too high, too low, fall, deadly, slope, no surface.
- `JumpReach` - lands / needs grab / cannot reach, with gap and rise margins, what blocks the jump and where.
- `RouteFinder` - cheapest walkable route between two sectors (Dijkstra over sector moves plus straight jumps up to
  the grab gap), with the closest place reached when there is none. A search stops after 50000 places
  (`DefaultMaxPlaces`, said in the answer as `exhausted`): it runs on the editor thread at about 20 microseconds a
  place, so an unreachable goal costs about a second at most. The command description says so.
- `LineOfSight` - segment test against walls, floors and ceilings through portals, listing the rooms crossed. An end
  of the line exactly on a side of a sector is taken in the sector the line runs through there (a probe alone would
  take the sector on the positive side), so a line from a wall face going toward -X or -Z is followed correctly.
- `RoomConnections` - direct portals between two rooms, the shortest room chain through traversable portals, and a
  chain through any portals when there is no traversable one.
- `SectorReport` - stance, floor, ceiling, clearance, slope, deadly and the moves on each side of one sector.

Thin commands in `TombEditor/Commands/Spatial/` (all queries, all on the agent allow-list):

| Id | Answers |
| --- | --- |
| `space.at` | what is at a world point: room, sector, floor and ceiling height, whether the point is open, in a wall, below the floor or above the ceiling |
| `space.sector` | headroom, stance and the step height and move across each side of a sector |
| `space.connection` | whether two rooms connect, through which portals, directly or through a chain of rooms |
| `space.route` | a walkable route between two sectors, merged into legs, with step, climb and jump limits |
| `space.jump` | whether a jump from one sector to another lands, needs a grab or cannot reach, with margins and a basis text saying it is a rule of thumb |
| `space.line-of-sight` | whether two world points see each other, and what blocks the line |

Every answer that uses limits echoes them (`MovementLimits`). Arguments name rooms by slot; a flip room is refused
with the slot of its base room by every query that takes a room (`space.sector`, `space.connection`, `space.route`,
`space.jump`). Answers name a sector with `SectorRef` (or `PlaceInfo`); `SectorAddress` is for arguments and the
echo of them.

Shared files touched: `TombEditor/Composition/TombEditorServiceCollectionExtensions.cs` (two lines),
`TombEditor/Agent/TombEditorAgentRules.cs` (six ids and a remark), `TombEditor.json` (a new `Spatial` block),
`TombEditorAgentRulesTests.cs` (ids and sample arguments) and `Goldens/AgentCommands.txt` (six blocks).

## Tests

- Linux, passing: `Tests/TombLib.Tests/LevelData/Analysis/Spatial/` (SurfaceShape, MovementRules, JumpReach,
  LevelSpace, RouteFinder, LineOfSight, RoomConnections; built on `Tests/TombLib.Tests/Infrastructure/SpatialLevels.cs`),
  plus the layering and repository hygiene tests: 67 passed (after the review fixes, with three new LineOfSight
  cases for a line starting on a side of a sector, along X and Z; the wall and floor cases fail without the fix). The full TombLib.Tests run shows only the failures
  already in `Tools/CloudSession/linux-test-baseline.txt`.
- Windows only (they need WindowsBase): `Tests/TombEditor.Tests/Composition/SpatialQueryTests.cs` (each query
  through the host on the fixture level, including the refusal of a flip room by `space.connection`),
  `TombEditorAgentRulesTests` (allow-list, sample arguments and the
  `AgentCommands.txt` golden) and `LocalizationKeyTests`.

## Check on Windows

- Run TombEditor.Tests. The six `space.*` blocks in `AgentCommands.txt` were written by a small tool calling
  `CommandDescriptor.Create` on the built assembly (the same code path as the golden test), not by
  `TE_UPDATE_GOLDENS`; if the golden test fails, regenerate it and compare. The review fixes changed two
  descriptions in it by hand: the `blockedIn` sector of `space.line-of-sight` (now `SectorRef`) and the `from`/`to`
  slots of `space.connection` (they now say a flip room is not taken).
- The facts asserted in `SpatialQueryTests` were checked on Linux against the fixture level through the pure layer,
  not through the host.
- In the editor, check where the six commands show (category text "Space") and that their titles and
  descriptions read well.

## Not verified

- Whether the rule-of-thumb numbers match the game in edge cases: jump rise limits, the landing and grab gaps for
  a lower target (the engines reach a little further) and the run-up needed before a jump.
- Triangular floor portals at sector level: a sector with an open triangle is treated by its whole-sector rules
  (moves fall through only where the whole floor is open); point queries do follow the triangle.

## Left out

- Monkey swings, ropes, poles, crawlspace exits into climbs (TR3 climb to crouch), quicksand (a quicksand room is treated as dry floor:
  only water rooms count as water).
- Objects: doors, pushable blocks, bridges, trapdoors and other moveables or statics that change collision.
- Flip maps: only base rooms are used.
- Jump reach from Lara's animations ("slightly over 3 sectors" with a grab): the profile has the place for it, the
  numbers come later.
- A per-level movement profile, its settings UI and PRJ2 storage.
- docs/agents.md status table was not changed.
