# NOTES: AG-26, playability check

## What was built

### The play-through (pure analysis, `TombLib/TombLib/LevelData/Analysis/Playability`)

- `PlayabilityAnalysis.Run(Level, maxPlaces = 100000)` plays the level through from Lara's start and answers a
  `PlayabilityReport`. It reads the level with the route rules of `LevelData/Analysis/Spatial` (`LevelSpace`,
  `MovementRules`, `RouteFinder`; base rooms only, every flip map off) and the movement setting of the level
  (`level.Settings.MovementProfile.ForGame(level.Settings.GameVersion)`), never the defaults. `RouteFinder.StepsFrom` became
  public for this; nothing else of the spatial code changed.
- The play goes in steps. In a step Lara reaches every place she gets to without opening a door (a flood over the route
  moves); a move into a sector that a shut door blocks waits at the door. Then the step settles: she picks up the visible
  items in the places she reached, and the triggers she reaches fire (repeated, since a trigger can show an item and an
  item can let a key trigger fire). A door whose code bits add up to all five opens in the next step and lets the places
  that waited at it in. The step number of each place, item, trigger and door is in the report, so "reached at step 2"
  means "after two doors opened".
- Engine rules followed, with the source named in the comments:
  - Which sectors a door shuts: the sector one step behind the door by its rotation, and the sector at the door in the
    room beyond when that is a wall portal (`Door_Initialise` in TRX `game/objects/general/door.c`, `InitializeDoor` in
    TombEngine `Objects/Generic/Doors/generic_doors.cpp`; rotations compared in 65536ths as
    `LevelCompilerClassicTR.PrepareItems` writes them). `DoorBlock.SectorsOf`.
  - An item with all five code bits starts active, so such a door starts open (`Item_Initialise` in TRX
    `game/items/manager.c`, `Item_IsTriggerActive` in `game/items/utils.c`). Triggers OR their code bits into the door.
  - Interactive doors (push-pull, kick, double, underwater) are opened by Lara herself (`door_interactive.c`), so they do
    not shut her out.
  - Trigger firing as `M_ReadTrigger` / `M_TestSectorTrigger` in TRX `game/rooms/floor_data.c`: the switch, key and pickup
    setups take the first object as their device; heavy triggers are counted as fired; anti and dummy triggers never fire.
    The setup trigger of a sector is the one `TriggerInstance.SortTriggerList` puts first, as `FloorData.BuildFloorDataForSector`
    writes it.
  - Keys and puzzle items pair with holes by the number in their slot names (`Object_FindReceptacleKey` in TRX
    `game/objects/common.c`), through the catalog of each engine (`QuestItem.Of`: the TombEngine slot of the object, or its
    catalog name). Two puzzle pieces make the puzzle item. A key trigger fires only when Lara holds the item.
- `PlayRoles.Of` sorts the objects (pickup, key item, puzzle item, key hole, puzzle hole, switch, door, interactive door)
  from the quest names first and then from the placeable categories; trapdoors are not doors here.
- The report answers: every place and the step it is reached at; per room its places, the places reached and whether a
  chain of portals joins it to the start at all; every pickup, key item, puzzle item and secret with where and when it is
  picked up (or that it starts hidden); every door (starts open, its openers with the sectors of each trigger and how many
  Lara reaches, when it opened, its problem); every key and puzzle hole (the item it takes, the placed items of that kind,
  its openers, when it is used, its problem); the secrets and finish triggers and when they fire; shortages (more holes
  than items of one kind); the number of steps and whether the place limit stopped it.
- The problems: not reached, no trigger, trigger not reached, item missing, item not reached, code bits missing, not
  judged (when the place limit stopped the play). `PlayabilityText` words each one with a suggestion (where the switch
  is and that Lara does not reach it, that the key lies behind the door it opens, that no item of that kind is placed,
  and so on), with rooms and sectors named.
- Keys are counted as kept: one key opens every hole of its kind in the play, and the shortage of items is reported on
  its own (the engines take the item, `Inv_RemoveItem`). That keeps the play order-free; the shortage says when the
  order matters.

### For AG-17 (level checks)

`PlayabilityCheck` (`TombLib/TombLib/LevelData/Analysis/Checks`, id `playability`) joined `LevelChecks.All`, after the
seam check. Without Lara it finds nothing (the Lara check says that already). Errors: a key or puzzle hole that cannot be
used, a shortage, a door that stays shut and has a switch or key, a finish trigger Lara does not reach ("so the level
cannot be finished"). Warnings: a shut door that no trigger opens, a key or puzzle item Lara does not reach, a secret
she does not find, a room joined to the start by portals that she does not get into, and a level-wide warning when the
place limit stopped the play. `level.check` and the counts of `level.compile` list them.

The portal-chain search of `ReachabilityCheck` moved to `RoomConnections.JoinedTo(start, passableOnly)` so both checks use
it; `ReachabilityCheck` behaves as before.

### Agent query

- `level.playability` (Query, `TombEditor/Commands/Playability`, group `playability`, Level build category of the
  palette, "Check playability"): the play-through as a list. Arguments: `kinds` (lock, door, finish, keyItem, puzzleItem,
  pickup, secret, room, sector; all but sector by default), `reached` (only reached or only not reached), `room` (one
  room), `offset`, `limit` (1 to 200, 50 by default). The answer: Lara's start, `allOpen` (every door and hole can be
  opened), `finishable` (null when the level has no finish trigger), the number of steps, counts per kind (total and
  reached), shortages (at most 50), the entries sorted by kind, not reached first, room, x, z, each with room name and
  slot, sector, the object summary and the object list fingerprint, reached and step, problem, message and suggestion,
  the item a hole takes, the sectors of a room, and up to 10 openers per door or hole (room, sector area, trigger type,
  device, sectors reached, step); then `total`, `offset`, `remaining`, `exhausted`, the movement limits of the level and a
  fingerprint.
- Refuses a flip room (and names its base room: the play reads every flip map off), a room that does not exist, a limit
  out of range and a negative offset. It only reads, makes no undo step, and is on the allow-list as recommended
  (`TombEditorAgentRules`).
- Shared lists touched with the lines the query needs: `TombEditorAgentRules.cs` (id and remarks),
  `TombEditorServiceCollectionExtensions.cs` (registration), `TombEditor.json` (the `Playability` block, and the level
  check description names playability), the golden `AgentCommands.txt`, `TombEditorAgentRulesTests.cs`,
  `LevelBuildCommandTests.cs` and `Tools/CloudSession/linux-test-baseline.txt`.

## Tests

Ran on Linux after a full build (`dotnet build "Tomb Editor.slnx"`, 0 errors):

- `TombLib.Tests`: the new `LevelData/Analysis/Playability/PlayabilityAnalysisTests` (16 tests on a TombEngine level of
  two rooms joined by a doorway, a door at the doorway): a switch opens the door in the next step; a door without trigger
  keeps Lara out and its room is a warning; the doorway without door is open; all code bits set starts open; a key behind
  its own door (hole and door say so); a key on Lara's side opens and a missing key is its own problem; two puzzle pieces;
  a shortage; code bits that add up only together; an invisible item shown by a trigger; secrets and the finish ("cannot be
  finished"); a door inside a room by rotation; the movement setting decides a climb; the check is in `LevelChecks.All`
  and silent without Lara; a door beside a wall portal shuts both sides; quest pairing across TR1, TR4 and TombEngine
  names. All pass. The whole project has no failure outside `Tools/CloudSession/linux-test-baseline.txt`.
- `TombEditor.Tests`: no failure outside the baseline. The new query tests need WPF; the three new names joined the
  baseline (the other two share their names with tests already in it).

Need Windows (run them there):

- `Composition/PlayabilityQueryTests` (new, 5 tests): the group row and English text; without Lara every room says why;
  from the hall of the shared fixture (Lara at 7,7): the hall and annex reached, the water room above not reached "though
  portals join it", the island "no chain of portals", sector paging and fingerprints; the refusals; no undo step. The
  answers were checked on Linux with a throwaway test that drove `PlayabilityServices` directly.
- `Composition/TombEditorAgentRulesTests`: `level.playability` joined the queries and the runs. The golden
  `Goldens/AgentCommands.txt` was written on Linux with `CommandDescriptor.Create` (the same code reproduced the existing
  `level.check` block byte for byte); if it differs on Windows, regenerate with `TE_UPDATE_GOLDENS=1`.
- `Composition/LevelBuildCommandTests`: the fixture with Lara now has five findings, the fifth a playability warning for
  the upper room ("A ceiling portal joins the water of the upper room to the hall, but Lara does not get up into it."),
  and the first page counts change with it. Checked on Linux with the same fixture, in TombEngine and TR2.
- The localization and command seam tests (`LocalizationKeyTests`, `CommandGroupSeamTests`) for the new group.

By hand on Windows: the palette shows "Check playability" under Level build; running it on a real level answers in
reasonable time (measured on Linux, Debug: about 100 microseconds a place, 2.8 s for 50000 places); the level check list
in the compile panel shows the playability findings.

## Not modelled (left out)

- Flip maps (the play reads every flip map off; flip effects and flip triggers do not change rooms), monkey swings,
  ropes, poles, pushable blocks and bridges, volumes, event sets and scripts (TombEngine), crowbar and other special
  doors beyond the interactive families, timed triggers that close again, items carried by enemies, and the validity of
  TRNG triggers (`NgParameterInfo.TriggerIsValid` is not consulted). The text of a not-reached answer says that such
  moves are not part of the play.
- Heavy triggers count as fired once Lara reaches them (an enemy or pushable may never step there).
- Order of key use is not played (keys are kept; shortages are reported apart).
- The TR1 catalog maps its puzzle items and slots to `PUZZLE_ITEM_1` and `PUZZLE_HOLE_1` (with a separator), names the
  TombEngine catalog does not know, so they get no TombEngine slot, and their own names ("Puzzle 1", "Slot 1 empty") are
  not quest names. TR1 puzzle items and slots are therefore not recognized: such a slot is not judged and its key trigger
  fires once Lara reaches it. TR1 keys and locks pair ("Lock 3" is `KEY_HOLE3`). The catalog files were not changed; a fix
  there (the `ten` names `PUZZLE_ITEM1`, `PUZZLE_HOLE1`) should make TR1 puzzles work without code changes (not tried).
- `docs/agents.md` ("Where it stands") was not updated.

## Library candidates (IDEKit)

None.
