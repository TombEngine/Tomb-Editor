# NOTES: AG-23, level rules as data

## What was built

### The movement profile as a level setting

- `MovementProfile` moved from `LevelData/Analysis/Spatial` to `TombLib/TombLib/LevelData/MovementProfile.cs` (namespace
  `TombLib.LevelData`), as section 7 of `docs/tomblib-architecture.md` places it; the move is its own commit.
- `LevelSettings.MovementProfile` (default `MovementProfile.Default`). `ForGame(game)` is now an instance method: the
  profile a game version uses, with crawling dropped for TR1 and TR2 (and TR1X, TR2X). `FindProblems()` names values
  that do not fit together (heights 0 to 8192 units, gaps 0 to 8 sectors, step, headroom and swim at least 1, climb
  not below step, crawl not above headroom, landing gap and rise not above grab gap and rise).
- PRJ2: a new optional chunk `TeMovementProfile` inside `TeSettings`, with one child per value (`TeStepHeight`,
  `TeClimbHeight`, `TeCrawlHeight`, `TeHeadroom`, `TeSwimHeight`, `TeSafeDropHeight`, `TeWaterExitHeight`,
  `TeLandingGap` and `TeGrabGap` as doubles, `TeJumpLandingRise`, `TeJumpGrabRise`). Written by
  `Prj2MovementProfileChunk` only when the profile differs from the default, so existing files keep their bytes
  (G1 is unchanged); a file without the chunk, or a chunk without a value, loads the default.
- Every user of the profile reads the level's: `SpatialServices.RulesOf` (`space.sector`, `space.route`,
  `space.jump`) and, since the wave 3 merge, `BuildingServices.ProfileOf` (the `build.*` commands of AG-22). The jump basis text says "the movement setting of the level" when the gaps are not the defaults.
  `space.at`, `space.connection` and `space.line-of-sight` use no movement limits. The text views use none.
- Undo: the setting is a public settable property of `LevelSettings`, so `LevelSettingsSnapshot` compares and
  restores it like the other values (record equality).

### Commands (group "Rules", `TombEditor/Commands/Rules`)

| Id | Kind | What it does |
| --- | --- | --- |
| `rules.get` | Query | movement limits of the level (as `MovementLimits`, crawl null without crawling), whether they are the defaults, the engine defaults, the moves of the engine (crawl, climbable walls, monkey swing) and the engine limits; fingerprint |
| `rules.set-movement` | Action | changes the given limits (all arguments optional, at least one); one undo step of the level settings, none when nothing changes; refuses values that do not fit (invalid arguments) and a crawl height for TR1/TR2 (unavailable); answers `changed`, the limits after, `movementIsDefault` and the `fingerprint` that `rules.get` gives after the change |
| `rules.reset-movement` | Action | puts the defaults back; one undo step, none when the level has the defaults; same answer |

The values are judged as the engine uses them (`profile.ForGame(game).FindProblems()`): on TR1/TR2 (and TR1X,
TR2X) the stored crawl height is ignored, so a headroom below it is accepted there. The Gameplay page judges the same
way, and its warning follows a change of the game version. The edit answer is built from `Get()`, so its fingerprint
is the one `rules.get` answers next.

All three are on the allow-list as recommended (`TombEditorAgentRules`): one query and two single undo steps.

### Engine limits (`TombLib/TombLib/LevelData/Analysis/Limits/EngineLimits.cs`)

Read with `TrCatalog.GetLimit` from `TombLib/TombLib/Catalogs/Engines/<game>/Limits.xml`, the values the compilers
check; `int.MaxValue` (and a missing limit) become null ("no limit"), and the room count is capped at
`Level.MaxNumberOfRooms` (1024). Where each is checked: room size in `BuildRoom` of `Compilers/Rooms.cs` and
`Compilers/TombEngine/Rooms.cs` (warns when a side is >= the limit), moveables in `PrepareItems` of
`LevelCompilerClassicTR.cs`, lights, vertices and faces of a room in `Compilers/Rooms.cs`, floor height and the
rooms vertical portals reach in `BuildFloorData` of `Compilers/FloorData.cs`, boxes and overlaps in
`Compilers/Pathfinding.cs`.

| Limit | TR1 | TR2 | TR3 | TR4, TRNG | TR5 | TEN |
| --- | --- | --- | --- | --- | --- | --- |
| roomSize (sectors per side, must stay below) | 32 | 32 | 32 | 32 | 32 | none |
| roomCount | 1024 | 1023 | 1023 | 1023 | 1023 | 1024 (editor) |
| verticalRoomCount | 255 | 255 | 255 | 255 | 255 | none |
| moveableCount / moveableSafeCount | 256 / 256 | 256 / 256 | 256 / 256 | 1024 / 256 | 256 / 256 | none |
| roomLightCount (dynamic) | 20 | 20 | 20 | 20 | 20 | none |
| roomVertexCount / roomFaceCount | 65536 / 2800 | same | same | same | same | none |
| floorHeight (clicks from origin) | 127 | 127 | 127 | 127 | 127 | 1024 |
| boxCount / overlapCount | 32768 / 16384 | 32768 / 16384 | 2048 / 16384 | 2048 / 16384 | 2048 / 16384 | none |
| texturePages / textureInfos | 16 / 1800 | 32 / 2000 | 32 / 4000 | 32767 / 32767 | 32767 / 32767 | 32768 / none |

TR1X, TR2X and TR3X take the values of their classic game except the overlap limit (1073741824). Engine sources
agree where checked: `MAX_ROOMS` 1024 in TRX `src/trx/game/rooms/const.h` and TombEngine
`TombEngine/Game/control/control.h`. TRX has `MAX_ITEMS` 10240 (`src/trx/game/items/const.h`), but its catalogs
keep the classic moveable limits, so the compiler warns at 256; the query reports what the compiler checks.
TombEngine's renderer has `MAX_LIGHTS_PER_ROOM` 48 (`Renderer/RendererEnums.h`), a drawing cap and not a limit
the compiler checks, so `roomLightCount` stays null for TEN. The TombEngine compiler does not check the floor
height; the TEN value (1024 clicks) is the catalog's.

### Movement defaults and their sources (unchanged from AG-12; comments in `MovementProfile.Default`)

Step 384 (`STEPUP_HEIGHT`, TRX `game/lara/const.h`), climb 7 clicks (`M_IsHighVault`, TRX `game/lara/col/vault.c`;
TEN `TestLaraLedgeAutoJump` accepts 7.5), crawl 400 (`LARA_HEIGHT_CROUCH`; TEN `LARA_HEIGHT_CRAWL` 350), headroom
762 (`LARA_HEIGHT`), swim 400 (`LARA_HEIGHT_UW`), safe drop 10 clicks (`DAMAGE_START` in `game/lara/col/jump.c`,
fall speed in `Lara_Animate` of `game/lara/common.c`), water exit 511 (`M_TestWaterClimbOut`, `game/lara/col/swim.c`).
Jumps are the owner's builder rules of thumb: a 2-sector gap lands, a 3-sector gap needs a grab; rises 256 and 512
are rules of thumb. The animation-measured grab reach (slightly over 3) is entered as `grabGap` (two decimals in the
settings page).

### Settings window

`TombEditor/Features/Dialogs/LevelSettings`: a Gameplay tab (before Misc) with a Player movement group: eleven number
rows with units (`PlayerMovementViewModel`, bound as `PlayerMovement` of the window's view model), an InfoBar warning
when the values do not fit together (the `FindProblems` sentences), and Reset to defaults. The crawl row is disabled
for TR1/TR2. It edits the clone the window edits, so Apply and OK store it as one undo step with the other settings.

## Tests

Run on Linux, passing:

- `Tests/TombLib.Tests/LevelData/MovementProfileTests.cs` (problems, crawling per game, a crawl height above the
  headroom being a problem only for games that crawl).
- `Tests/TombLib.Tests/LevelData/IO/Prj2MovementProfileTests.cs` (round trip with a fractional grab gap, no chunk
  for the defaults and the same bytes for an equal profile, settings-only load).
- `Tests/TombLib.Tests/LevelData/Analysis/Limits/EngineLimitsTests.cs` (catalog values per game, TEN no limits,
  TRX fallback).
- The spatial, architecture (layering), repository hygiene and chunk tree tests of TombLib.Tests.
- Full runs of TombLib.Tests, TombEditor.Tests and DarkUI.WPF.Tests: no failure outside
  `Tools/CloudSession/linux-test-baseline.txt` except the new WPF tests below (spacing ratchet passes).

Need Windows (WPF):

- `Tests/TombEditor.Tests/Composition/RulesCommandTests.cs` (texts, `rules.get` for TEN and TR2, one undo step with
  undo and redo, the edit fingerprint equal to the next `rules.get`, reset, a headroom below the stored crawl height
  set on TR2 and refused on TEN, `space.jump` following the setting, refusals without a change).
- `TombEditorAgentRulesTests` (the three ids, sample runs, the `AgentCommands.txt` golden),
  `LocalizationKeyTests`, `SpatialQueryTests`, and the fixture goldens `TheFixtureLevelIsWhatTheGoldenSays` and
  `TheLegacyFixtureLevelIsWhatTheGoldenSays`.

## Check by hand on Windows

- Run TombEditor.Tests. Golden edits made on Linux, not by `TE_UPDATE_GOLDENS`:
  - `FixtureLevel.txt` and `FixtureLevelTr2.txt`: one new line `settings MovementProfile=...` (the Linux dump differed
    from the goldens only in that line and in path separators).
  - `AgentCommands.txt`: three new blocks after `space.line-of-sight`, and the new landing and grab gap descriptions in
    `space.sector`, `space.route` and `space.jump`; all six blocks were written by calling `CommandDescriptor.Create` on
    the built types on Linux (the code path of the golden test) and compared. The `fingerprint` added to the answer of
    `rules.set-movement` and `rules.reset-movement` in the review round was checked the same way (a throwaway test
    dumped the result schema of `MovementResult`; both golden lines match it). If the golden test fails, regenerate.
- Open Level Settings > Gameplay: rows, units, the crawl row off for a TR2 level, the warning for a landing gap above
  the grab gap, Reset, Apply then undo/redo, save and reopen the level with a changed profile.
- Through the bridge: `rules.get`, `rules.set-movement {"grabGap": 3.2}`, `space.jump` across 3 sectors, undo.

## Not verified

- Nothing of the UI was run; the XAML compiles on Linux only.
- That TRX actually lacks or has climbable walls and monkey swings: `moves` uses the editor's own
  `TRVersion.SupportsClimbing` and `SupportsMonkeySwing`, which say true for TR1X; the description says "the editor
  offers".
- Nullable: `LevelSettings.cs`, `Prj2Writer.cs` and `Prj2Loader.cs` got one or a few lines each and no
  `#nullable enable`: the directive would surface hundreds of warnings in these legacy files. `Prj2Chunks.cs` got it.

## Known limits (review nits, not changed)

- The warning bar of the Gameplay page shows the English sentences of `MovementProfile.FindProblems` inside the
  localized `MovementProblems` text, so the details stay English in other languages. Structured problems (a kind and
  the values) localized per surface would fix it; left for a later pass.
- OK and Apply still store a profile with problems (the page only warns). A later `rules.set-movement` is then refused
  until the call also fixes the clashing values (the refusal names them) or `rules.reset-movement` runs.
- The nullable directive is not added to `LevelSettings.cs`, `Prj2Writer.cs` and `Prj2Loader.cs` (see Not verified);
  this note is the record for the merge notes.

## Left out

- The level's limit usage (how close the level is to each limit) is not in `rules.get`: `level.summary` has the
  counts, and checks belong to AG-17.
- The Gameplay page shows only the Player movement group, not the engine limits.
- The level-building guide (AG-24) is not written; it should cite `rules.get` and the tables above.
- docs/agents.md "Where it stands" was not changed.

## Library candidates (IDEKit)

None.
