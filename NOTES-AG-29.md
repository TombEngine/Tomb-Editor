# AG-29: one pathfinding generator

Branch `agents/AG-29`, cut from `a0cdf22c`. Built and tested on Linux only.

## What was built

Three steps in the order the item asks for, one commit each.

1. **Golden tests from the unchanged code** (commit "Add golden tests of the enemy pathfinding data of every engine").
   `Tests/Shared/Characterization/PathfindingLevels.cs` builds 14 small levels in code with the test `LevelBuilder`:
   flat, steps, slopes, diagonal splits, walls, jumps, water, shallow water, monkey swings, wall portals, floor portals,
   flip rooms, ghost blocks and the no-pathfinding flags. `Tests/Shared/Characterization/CompiledPathfinding.cs` runs the
   compiler's own steps up to the pathfinding data (by reflection on the private steps of `LevelCompilerClassicTR` and
   `LevelCompilerTombEngine`, no file written) and writes the rooms, warnings, boxes, overlaps, zones and the box of every
   sector as text. `Tests/TombLib.Tests/LevelData/Compilers/Pathfinding/PathfindingGoldenTests.cs` runs every level
   through every `TRVersion.Game` value and checks the text against
   `Tests/TombLib.Tests/LevelData/Compilers/Pathfinding/Goldens/<level>.txt` with the existing `Golden` helper
   (`TE_UPDATE_GOLDENS=1` rewrites them). The goldens were written by the code before any change and committed first.
2. **One generator** (commit "Share one pathfinding generator between the classic engines and TombEngine").
   `TombLib/TombLib/LevelData/Compilers/Pathfinding/` (namespace `TombLib.LevelData.Compilers.Pathfinding`, pure: no UI,
   no compiler state):
   - `PathfindingGenerator.Generate(rooms, rules, reporter)` builds boxes, overlaps and zones. The probe state of the
     decompiled code (room, flip, box flag, water, monkey, wall portal, jump) stays shared state of one generator
     instance, read and written in the same order as before, because the output depends on it.
   - `PathfindingRules` (`ForGame(version)`) with `ClassicPathfindingRules` and `TombEnginePathfindingRules`. Each real
     difference between the two old copies is a named member: height unit and rounding (`Height`, `Average`, `Clicks`,
     `NoHeight`), limits (`BoxLimit`, `OverlapLimit`), `SupportsMonkeySwings`, `SupportsJumps`, `OnSteepFloor`,
     `SurfaceOver` (water depth and shallow water), `StopsAtPortalLoops`, `ResolvesSectorOnlyAfterClamping`,
     `BoxWaterFromStartRoom`, `DuplicateBoxesMatchWater`, `JumpProbeStartsBeforeGap`, `UnassignedZone`,
     `ZoneEndsAtBoxWithoutOverlaps`, `ZoneCount` and `CanCross` (the zone rules).
   - `PathfindingData` (boxes, overlaps, `Zone(zone, flipped, box)`, `SectorBox(room, x, z)`), `PathfindingBox`,
     `PathfindingOverlap`, `SteepFloor`, `WaterSurface`.
   - The kinds of enemy that get zones are public enums of the same namespace: `ClassicZone` (skeleton, basic,
     crocodile, human, flyer, in the order the classic level stores them) and `TombEngineZone` (the former
     `LevelCompilerTombEngine.ZoneType`, moved without other changes). `Zone(zone, ...)` and `ZoneCount` take and count
     their values, and the rules classes and both compilers use them, so the generator namespace does not depend on a
     compiler.
   - `Compilers/Pathfinding.cs` and `Compilers/TombEngine/Pathfinding.cs` now only call the generator and turn its result
     into the level format (sector box words, overlap bits, `tr_box` / `TombEngineBox`, zones). Both get their rules
     from `PathfindingRules.ForGame`, which reads the box and overlap limits from the engine catalog; the classic
     compiler's limit warnings read the same limits from the rules. The two
     `PathfindingDecompiled.cs` files are gone. `Trx.cs` reads the overlap indices from the shared data.
   - `BoxFlags` and `OverlapFlags` of TombEngine moved from the deleted file to `TombEngine/Pathfinding.cs` as static
     classes; their values are unchanged.
3. **Engine comparison** (commit "List where the pathfinding generator disagrees with the engines"):
   `docs/pathfinding.md` lists every disagreement found between the generator and TRX (classic) and TombEngine, with file
   and line on both sides (TRX commit 674c77e, TombEngine commit ca19e7d), then the quirks the generator keeps from the original tools, then the other copied code in
   the two compilers as follow-ups. Nothing was fixed. The numbers in code that come from engine sources say where
   (comments in `Compilers/Pathfinding.cs`, `Compilers/TombEngine/Pathfinding.cs` and the two rules classes); for
   AG-24 the source of each engine number is in `docs/pathfinding.md`:
   - TRX: steps and drops per setup in `LOT_Setup` (`pathing/lot.c`), zone choice in `Box_GetSetupZone`
     (`pathing/box.c`, `BOX_ZONE` in `pathing/const.h`), overlap bits in `pathing/box.c`, box flags in
     `level/sections/pathing.c`, sector box bits in `level/sections/rooms.c`, slide tilt `MAX_SLOPE` in
     `rooms/const.h`.
   - TombEngine: steps and drops per `LotType` in `InitializeSlot` (`Game/control/lot.cpp`), the search test in
     `CanExpandToBox` (`Game/control/box.cpp`), flags in `Game/control/box.h`, zones in `ZoneType`
     (`Game/itemdata/creature_info.h`), steep floor angle in `Game/collision/collide_room.h`.

## How the output was kept the same

- The 14 goldens (10 game versions each) pass byte for byte after the change.
- A throwaway differential test (not committed) built random levels (rooms of random size and heights, slopes,
  diagonal splits, walls, water and shallow water, monkey swings, box flags, ghost blocks, wall and floor portals,
  flip rooms, no-pathfinding flags) and a stress level of three 40x40 checkerboard rooms that hits the box limit of TR3
  to TR5 and the overlap limit of TR1 and TR2. 1,201 levels times 10 versions (12,010 dumps) were written with the old
  code and with the new: all identical, no exceptions. It was run again after the last code change (8,010 dumps,
  identical).

## Not verified

- No real level was compiled before and after. The goldens and the random levels go through the compiler's own steps
  up to the pathfinding data, but not through writing the level file.
- The engine comparison was read from the sources, not run in a game. The steep-floor and water-surface items in
  `docs/pathfinding.md` are marked "not measured".
- The old code printed the generator's timing to the console (`Stopwatch` and `Console.WriteLine` in the TombEngine
  copy); that output is gone. It was not shown in the compiler's log.
- `Trx.cs` was touched (three lines) but stays without `#nullable enable`: turning it on raises 17 warnings in code this
  item does not touch. The same holds for `TombEngine/Structs.cs` (one line: the zone count reads `TombEngineZone`),
  where it raises 20. `TombEngine/TombEngine.cs` got the directive; its one warning (the assembly version read for the
  level header) is fixed with an explicit error.

## To check on Windows

- `TombLib.Tests`: `PathfindingGoldenTests` (14 tests) and the architecture tests (`TombLibLayeringTests`, which place
  `LevelData/Compilers/Pathfinding/` in the compilers layer, and the purity test of the analysis and pathfinding
  code).
- Compile a real level of each engine (a TR4 or TRNG level, a TombEngine level, a TR1X/TR2X level with more than 16,383
  overlaps if one is at hand) with `develop` and with this branch and compare the level files; they should be
  identical.
- No UI changed.

## Tests run on Linux

- `Tools/CloudSession/run-tests-linux.sh TombLib.Tests`: 99 failed, 471 passed, 8 skipped. Every failure is a test that
  needs Windows (STA threads, COM, WPF, the Windows shell), and every failing test is listed in
  `Tools/CloudSession/linux-test-baseline.txt`. With the filter `Pathfinding|Layering|Hygiene`: 32 of 32 pass, the 14
  goldens included, after the review fixes as before them.
- Full solution build (`dotnet build "Tomb Editor.slnx" -c Debug -p:Platform=x64`): 0 errors, no warnings in the
  touched files.

## Left out

- No disagreement in `docs/pathfinding.md` was fixed: each fix changes where enemies go in existing levels, and the item
  asks only for the list.
- The other copied code of the compilers (`GetAllReachableRooms`, `FindBottomFloor`, `FindMonkeyFloor`, the monkey
  swing fix, sound sources, cameras and sinks, footstep sounds, floor data) stays as it is; it is listed as follow-ups
  in `docs/pathfinding.md`.
- The generator is public (`PathfindingGenerator.Generate`, `PathfindingRules.ForGame`, `PathfindingData`) so AG-28
  can run it without a compile. It has to get the rooms in the order the compiler numbers them:
  `Level.GetRearrangedRooms` for the classic engines, `Level.Rooms` for TombEngine. Box numbers follow that order. Zones
  are read with `PathfindingData.Zone((int)ClassicZone.Human, ...)` or `(int)TombEngineZone.Human`.

## Review fixes

- `docs/pathfinding.md` names the upstream revisions its line numbers refer to (TRX 674c77e, TombEngine ca19e7d)
  instead of a date, and states why nothing is fixed without process wording. Its Tomb Editor line references were
  updated to the changed files.
- The zone kinds moved into `TombLib.LevelData.Compilers.Pathfinding` (`ClassicZone`, `TombEngineZone`); the move of
  the TombEngine enum is its own commit.
- The classic compiler builds its rules with `PathfindingRules.ForGame`; `ClassicPathfindingRules` reads its limits
  from the engine catalog, and the two reserved overlaps are defined there only.
- `FindFloor` declares `[NotNullWhen(true)] out Sector? sector`, and the test kit no longer uses `!`.
