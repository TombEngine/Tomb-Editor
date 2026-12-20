# AG-13: text views of a room

Branch `agents/AG-13`, cut from `9ca71faa` (the integration commit with AG-00 and wave 1). Built and tested on Linux only.

## What was built

Two Queries for agents, both on the allow-list in `TombEditor/Agent/TombEditorAgentRules.cs` (they read the level and change
nothing), in a command group of their own (`TombEditor/Commands/TextViews/`, contributor `text-views`, palette category Rooms,
claims no legacy command):

| Id | Arguments | What it answers |
|---|---|---|
| `rooms.map` | `room`, `area?` (a `SectorRect` window), `layers?` (plan, floor, ceiling, objects, flags), `objectKinds?` | The room seen from above, one cell per sector, north (+z) up and east (+x) right. Each grid is a list of text rows (column names first, then one row per z from the highest) with a legend of exactly the symbols it holds. Also: the size, y (units) and type of the room, the area drawn, `cut` (why less was drawn, or null), `reading` (how to read the grids), the portals of the area by letter (side, destination slot, sectors, traversable), the objects of the area with their symbol, sector and address (`index` plus `objectListFingerprint`, which `objects.get` takes), `objectsLeft`, and a fingerprint. |
| `rooms.section` | `room`, `axis` (x: through a row, seen from the south; z: through a column, seen from the east), `at`, `from?`, `to?` | A vertical cut as a text grid: one column per sector, one row per click (labels are heights in clicks relative to the room), with its legend; `bottom`, `top`, `clicksPerRow`, `cut`, `reading`, the portals of the cut by letter, and a fingerprint. |

The grids:

- **plan**: `#` wall, `.` floor, `F` `7` `L` `J` a diagonal wall by the corner it fills (north-west, north-east, south-west,
  south-east; the semantics were read from `RoomGeometry.BuildDiagonalSplitFace`), a letter for a wall portal or a floor that opens
  into the room below.
- **floor** and **ceiling**: heights in clicks of 256 units relative to the room: `h` flat, `a>b` `a<b` `a^b` `avb` a plane that
  rises from a to b toward east, west, north or south, `a~b` any other uneven surface (diagonal step, raised corner, two-axis slope);
  a fraction of a click is written with up to two decimals; `#` wall; a letter for an opening (floor or ceiling portal whose heights
  meet the other room, per `Room.GetFloorRoomConnectionInfo`, or a wall portal). A portal whose heights do not meet is drawn as the
  surface it is.
- **objects**: `L` Lara, `M` moveable, `S` static, `*` light, `C` camera, `F` flyby, `K` sink, `O` sound source, `P` sprite, `V`
  volume, `G` imported geometry, `N` memo, a digit 2-9 for several in a sector, `+` for more.
- **flags**: `T` trigger, `D` death (fire, lava, electricity), `M` monkey swing, `C` climbable, `B` box, `N` not walkable, `+` several.
- **section**: `#` solid, `.` open, `~` open in a water or quicksand room, `/` `\` a floor or ceiling that rises or falls to the right
  inside a row, `_` `-` a flat floor or ceiling inside a row, `%` a diagonal wall, a letter for the space behind a wall portal, below a
  floor portal or above a ceiling portal. Surfaces are read where the cut crosses the middle of the sector, triangle by triangle as the
  room geometry builds them.

Bounds: a map draws at most 32 x 32 sectors (a larger area is cut from its lowest corner and `cut` says what was drawn) and lists at
most 100 objects (`objectsLeft` counts the rest); a section draws at most 64 sectors along the cut, and a room taller than 64 clicks
gets several clicks per row (said in `reading` and `clicksPerRow`). The `area`, `layers` and `objectKinds` arguments are the filters.

Layering:

- The rendering is pure analysis over the level model in `TombLib/TombLib/LevelData/Analysis/TextViews/` (namespace
  `TombLib.LevelData.Analysis.TextViews`): `RoomTextMap`, `RoomTextSection`, `SurfaceShape` (height of a surface at a point, by
  triangle, and the height cell), `TextGrid` (aligned rows), `PortalLetters`, `ClickText`, and the plain records `TextLayer`,
  `LegendEntry`, `MapPortal`, `RoomMapView`, `RoomSectionView`. No UI, graphics, compiler or editor dependency; the TombLib
  layering tests pass. The records that go into the answers carry `[Description]` so the schema describes every field.
- The commands in `TombEditor/Commands/TextViews/` only check the arguments (with the agent-facing messages of the other groups),
  call the renderers, add the object addresses (`ObjectAddressBook`) and the fingerprint (`QueryFingerprint`).
- The grid format is meant to be the one AG-25 reads back (rooms from a text blueprint).

Shared files touched (one or a few lines each): `TombEditor/Agent/TombEditorAgentRules.cs` (two ids in a new "Text views" block at
the end, and the list of queries in the remarks), `TombEditor/Composition/TombEditorServiceCollectionExtensions.cs` (registration),
`TombLib/TombLib.WPF/Resources/Localization/EN/TombEditor.json` (a new `TextViews` block at the end of `Commands`),
`Tests/TombEditor.Tests/Composition/TombEditorAgentRulesTests.cs` (the two ids in the query set) and
`Tests/TombEditor.Tests/Composition/Goldens/AgentCommands.txt` (two blocks appended).

## Tests

Run on Linux (`Tools/CloudSession/run-tests-linux.sh TombLib.Tests`):

- `Tests/TombLib.Tests/LevelData/Analysis/TextViews/RoomTextMapTests.cs` and `RoomTextSectionTests.cs` (27 tests, all pass), on a
  level built with `LevelBuilder` (`TextViewFixture.cs`): the plan north up with walls, a diagonal wall and the portal letters; the
  symbol of each diagonal wall orientation and the floor of its free half; height cells of each slope direction, a diagonal step,
  a fraction of a click; a floor portal whose heights do not meet drawn as floor; objects counted per sector and filtered by kind;
  flags; a legend that covers every symbol of every grid and nothing else; the layer selection; a window and the cut of a large
  room; the section profile of a slope, the portal letters beside a wall portal and below a floor portal, a diagonal step read where
  the cut crosses it, water and a diagonal wall, the rows of a tall room, the cut of a long one, and refused arguments.
- The whole of TombLib.Tests: no failure outside `Tools/CloudSession/linux-test-baseline.txt` (the architecture and repository
  hygiene tests pass).
- The whole of TombEditor.Tests: no failure outside the baseline except the three new `TextViewQueryTests` below, which start WPF.

Need Windows:

- `Tests/TombEditor.Tests/Composition/TextViewQueryTests.cs` (new): the group table and English texts, the map of the fixture hall
  (east wall portal letter in row z 3, object address resolved by `objects.get`), the refusals (missing room, area outside the room,
  empty layer list, cut outside the room, reversed range) as InvalidArguments, the ceiling portal letter in the top row of a section
  and the fingerprint following a floor change. The fixture facts these tests rely on were checked on Linux by drawing the fixture
  hall through `RoomTextMap` and `RoomTextSection` directly, not through the host.
- `TombEditorAgentRulesTests` (the golden `AgentCommands.txt`, the query set, the strict run of every listed id). The two new golden
  blocks were generated on Linux with a scratch test that calls `CommandDescriptor.Create` for the two ids (the call the contributor
  makes) and appended; the earlier blocks are unchanged. If `TheListOfTheCommandsOfAnAgentIsPinned...` fails, regenerate with
  `TE_UPDATE_GOLDENS=1` and review the diff.

## Check by hand on Windows

1. Run `Tests/TombEditor.Tests` (at least `TextViewQueryTests`, `TombEditorAgentRulesTests`, `CommandGroupSeamTests`,
   `LegacyCommandContributorTests`, `TombEditorCompositionTests`) and `Tests/TombLib.Tests`.
2. Open Tomb Editor: the queries have no menu items and nothing visible should change. The command palette should treat them as it
   treats `rooms.get` and the other queries with required arguments.
3. Once AG-10 starts the bridge: call `rooms.map` and `rooms.section` on a real level and compare with the 2D map and the 3D view,
   in particular the diagonal wall letters, the slope arrows, and wall portals between rooms that overlap by two columns.

## Not verified

- Nothing ran through the real command host or the MCP bridge; the TombEditor side is compile-checked only.
- The section reads a wall portal column from the sector of the room behind it (`Room.GetSectorTryThroughPortal`); checked on the
  fixtures only.

## Left out

- Extra floor and ceiling splits (floor2, ceiling2 and so on) and ghost blocks are not drawn; `sectors.get` reads them. The
  descriptions say so.
- Sector-based objects other than portals and triggers (ghost blocks) have no symbol; triggers appear in the flags grid, not the
  objects grid. Beetle and trigger-triggerer flags are not marked.
- No absolute-height option: heights are relative to the room, and the answer gives the room's y.
- The status table in `docs/agents.md` was not updated; that file belongs to the coordinator.

## Library candidates (IDEKit)

- **Text attachments as text blocks.** `CommandContext.Attach` with a `text/*` media type is sent by
  `CommandMcpToolResultFactory.ToBlock` as a base64 blob resource, which a model cannot read as text, and a JSON string answer
  escapes every line break. A text view reads best as plain text. The wanted API: an attachment whose media type is `text/*` (or a
  `CommandContext.AttachText(name, text)`) becomes a `TextContentBlock` (or an embedded `TextResourceContents`) after the JSON
  answer. It is general purpose: any app whose commands draw text (tables, trees, diffs, ASCII diagrams) wants it. The suite
  side today answers each grid as a list of rows (`TextLayer.Rows`), which reads well in compact JSON; with the feature, the
  commands could attach each grid as text and keep only the legend and the data in the JSON answer.
