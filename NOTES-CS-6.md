# CS-6: compiler sharing step 6, the compile driver

Item: `docs/tomblib-architecture.md` section 8, step 6. Share between `LevelData/Compilers/LevelCompilerClassicTR.cs` and
`LevelData/Compilers/TombEngine/LevelCompilerTombEngine.cs` the order of the steps, the rooms reachable through portals,
the sound sources, the cameras and the sinks, and `GetTriggerParameter` (the same in both floor data files, reading each
compiler's object tables; CS-3 left it for this step). All files are in `TombLib/TombLib` (the compilers).

No agent commands: the item is compiler code only.

## Outcome in one paragraph

The cameras, flyby cameras, sinks, sound sources and trigger parameters are numbered by one shared core in
`LevelData/Compilers/Objects/`, with the one real difference of the numbering as a named rule
(`ObjectTableRules.SinksFollowCameras`) and the file formats left in each compiler. The rooms reachable through portals
had no reader in either compiler and are deleted rather than shared. The order of the steps stays per compiler (reason
below). A Linux-runnable golden of the object tables and trigger words came first, and every golden (that one, G4/G5
compiled output including the ImportedGeometry level, the TombEngine collision goldens, the room vertex goldens, the
texture packing goldens, the pathfinding goldens, G3) is byte-identical at every commit; no golden was regenerated after
the first commit.

## Commits

1. **Lock the object tables of both compilers value by value** (tests only). What the existing goldens covered on Linux:
   G4/G5 hold the camera, flyby camera, sink and sound source lists as checksums only, and their objects level has one
   locked camera, one sink, two flyby cameras of one sequence and one sound source that always plays; the classic floor
   data words are written in full, the TombEngine ones too, but only for the triggers of that level. Not reached: sniper
   cameras and glide out, cameras and sinks in several rooms (the classic sinks are numbered after the cameras), several
   flyby sequences, a duplicate camera number, roll, speed, timer, flags and depth of field of flybys, every sound source
   play mode, flip rooms with their flip map in the TombEngine flags, empty and missing sounds, triggers on an AI object,
   on a moveable missing from the wad, on a sniper camera, on a flyby camera, and statics and rooms in the timer.
   - New `Tests/TombLib.Tests/LevelData/Compilers/CompiledObjectTablesGoldenTests.cs` compiles a level built for this
     (three rooms, one with a flip room) for every classic version and TombEngine and writes, readable: the number each
     moveable, AI object, camera, flyby camera and sink gets, every camera, sink, flyby camera and sound source entry the
     compiler writes (all fields), the floor data words (with the trigger words), and the warnings. Goldens
     `Compilers/Goldens/ObjectTables.classic.txt` and `ObjectTables.tombengine.txt`. Five runs on Linux, no difference.
   - The extended trigger set (TRNG, TRNGCE) adds flip effects whose timer is a static without a script id, a static with
     one, and a room; the other versions drop such triggers as invalid before they reach the parameters, so the level
     only adds them there.
   - `CompileLevels` (shared test kit) can now dress a level of a test's own shape (`Build(Action<LevelBuilder>, version)`)
     and put the sound catalog into a game folder (`AddSound`); `SecondMoveableId` and `SoundId` are public. The existing
     goldens are unchanged.
2. **Delete the unused reachable rooms of both compile drivers.** `GetAllReachableRooms` with its `Up` and `Down` walks
   filled `ReachableRooms` on every compiled room; nothing read it (not the level writers, not the pathfinding
   generator). Gone from both drivers with the field in both `Structs.cs`; `CompiledPathfinding` no longer calls the step
   and `CompiledOutput` no longer skips the field. `Room.Portals` and `PortalsCache` are read-only getters, so dropping
   the walk changes nothing else.
3. **Share how the compile drivers number cameras, sinks and sound sources** (the sharing step). New in
   `TombLib/TombLib/LevelData/Compilers/Objects/` (namespace `TombLib.LevelData.Compilers.Objects`, internal,
   `#nullable enable`):
   - `CameraTables.Collect(rooms, rules)`: the numbers of the cameras, flyby cameras and sinks in the order of the rooms
     and objects; `SectorOf(sink)`: the sector whose box a sink stores (floored, as both had it).
   - `ObjectTableRules` (`Classic`, `TombEngine`) names the one difference: `SinksFollowCameras` (the classic engines keep
     sinks in the camera list after the cameras; TombEngine numbers them from 0 in a list of their own).
   - `SoundSources.Collect(rooms, settings, reporter)`: the sound sources the file holds (no sound: left out; missing
     sound: left out with the same warning). `SoundSources.PlaysIn` gives `SoundSourceRooms` (base, flip room, both, or
     none for an unknown play mode); each compiler turns that into its own flags.
   - `EnginePosition`: the rounded position with Y pointing down that both write for every object.
   - `FlybyCameraEntry.Of(instance, room)`: a flyby camera in the units both write (position, target point one sector
     ahead, field of view, roll, timer, speed, sequence, number, flags), the same float and double expressions as before;
     `ReportDuplicates` is the duplicate-number warning over the sorted cameras.
   - Per compiler, unchanged: the structures (`tr_camera`, `tr4_flyby_camera`, `tr_sound_source`; `TombEngineCamera`,
     `TombEngineSink`, `TombEngineFlybyCamera`, `TombEngineSoundSource`), the camera flags (a small `CameraFlags` helper
     in the classic file), the sound source flags (a `SoundSourceFlags` switch in each), the sink box as each sector
     stores it, TombEngine's Lua names and depth of field, the sort of the flyby cameras by each struct's comparer, the
     room order each compiler passes (`_sortedRooms` without nulls for classic, `ExistingRooms` for TombEngine) and the
     progress messages.
   - The fields `_cameraTable`, `_sinkTable`, `_flybyTable` became one `_cameraTables`; the unused `_soundSourcesTable` is
     gone. `Ng.cs` (the NG script id chunk) and the trigger parameters read the camera tables.
   - `TombLibLayeringTests` gets a placement rule for `LevelData/Compilers/Objects/` (no renderer, drawing or NLog), as
     for `Collision/`, `Geometry/` and `TexturePacking/`.
4. **Share how the compilers number the parameters of triggers.** `Objects/TriggerParameterEncoder.Encode(parameter,
   trigger, upperBound)` is `GetTriggerParameter` once (pattern matching instead of casts; the same branches in the same
   order, the same warnings and exception). Each compiler makes it on first use from its tables (`TriggerParameters`
   property in each `FloorData.cs`), so the test helper that builds one sector's floor data without a full compile
   (`Tests/Shared/ClassicFloorData.cs`, used by `TriggerReferenceDeletionTests` and `TransformedRoomsFloorDataTests`)
   keeps working unchanged. The trigger words stay per engine.
5. **Docs and notes**: section 8 status line for step 6 and a status line that closes section 8
   (`docs/tomblib-architecture.md`), `docs/tomblib.md` (where the shared object tables live), the follow-up table of
   `docs/pathfinding.md` (reachable rooms deleted; sound sources, cameras and sinks shared; a new row for the trigger
   parameters), this file.

6. **Review fix**: the remarks of `TriggerSlots` (`TombLib/TombLib.Data/LevelData/Triggers/TriggerSlots.cs`) named
   the deleted `GetTriggerParameter` as the place where the classic compiler masks the parameters; they now name
   `TriggerParameterEncoder.Encode`, which the classic floor data calls with `0x3ff` and `0xff`. No other C# file names
   the old method (`git grep GetTriggerParameter -- '*.cs'`).

## The order of the steps: not shared, and why

Both drivers run the same six steps in the middle (pathfinding, sound sources, items, cameras and sinks, floor data), but
each wraps them in steps the other does not have: the classic driver detects the TRNG version, writes NG plugins,
rearranges rooms and ends in one of five level writers (TR1, TR2, TR3, TR4/TRNG, TR5, TRX); the TombEngine driver checks
the engine version, builds materials, sprites and buckets, writes the Lua property script and copies the node scripts.
Sharing the order would need either a template method on `LevelCompiler` with an abstract member per step (an inheritance
chain between the compilers, which section 8 rules out) or a list of step delegates, which hides the order without
removing any code. The pieces are shared instead and the order stays readable in each `CompileLevel`.

## Disagreements between the copies (for the owner, not fixed)

Kept as they are, each in the per-engine code (the goldens show them):

- **Sniper cameras in TombEngine.** The classic compiler writes a sniper camera with flags 3 (locked, no glide out) and
  leaves the move timer out of its trigger word; TombEngine has no sniper flag, so a sniper camera compiles as a plain
  camera (flags 0, or 2 with glide out), and its trigger word never carries the move timer for any camera (TombEngine
  writes it as the camera's speed instead).
- **Flyby sequences and numbers above 255 in the classic files.** The classic flyby camera stores both in a byte, so they
  wrap; the sort and the duplicate warning use the wrapped values, while the flyby trigger word takes the sequence with
  ten bits (`Sequence & 0x3FF`), so a trigger for sequence 256 names a sequence that the file stores as 0. TombEngine
  keeps them as integers. (Not in the goldens: the editor allows such numbers, the level does not use them.)
- **AI objects in TR3 and TR3X.** The TR3 catalog marks AI objects (`AI Guard`, id 74), but the classic compiler keeps
  AI objects apart only from TR4 on, so TR1 to TR3 write them as items; the trigger parameter still looks them up in the
  AI table because the catalog says AI, finds nothing, warns "referring to illegal moveable" and writes 0 (the TR3 and
  TR3X sections of `ObjectTables.classic.txt`). A trigger on a TR3 AI object therefore always names item 0.
- **The sector of a sink** is found with `Math.Floor` in both compilers, while `PositionBasedObjectInstance.SectorPosition`
  truncates; they agree for every position inside a room (no negative coordinates there).
- **Sound sources in flip rooms.** TombEngine writes the flip map number of the room into the low bits of the flags; the
  classic flags have only the base and flip room bits. A format difference.
- **Room order.** The classic driver numbers objects in the rearranged room order (`GetRearrangedRooms`, which moves
  vertically connected rooms to the front only in levels past the room limit); TombEngine in the order of the level. Both
  match the room numbers each file writes, so this is consistent, not a bug.

## What else is alike and was left (not in the item)

- The constructor of both drivers clones the script id table and reads the game limits the same way; both
  `CompileLevel` methods start with the same "a wad must be loaded" check and end with the same statistics.
- `PrepareItems`: the Lara count, the warning for a missing wad object and the AI sort are the same; the item and AI
  structures, the rotation and color handling differ. TombEngine's AI items find their sector with the same floor
  expression as `CameraTables.SectorOf`.
- Footstep sounds (`GetTextureSound`, the follow-up table of `docs/pathfinding.md`).

## Not covered by a golden

- `TriggerParameterEncoder`: the "parameter is too big" warning (the tables of a small level never reach 256 or 1024
  entries) and the "triggering an object of type ... is not supported" warning (`NgParameterInfo.TriggerIsValid` drops
  such triggers before they reach the parameters, in every engine). The code of both branches moved unchanged.
- The flyby camera branch of the parameters (a flyby camera named as an object or timer): no valid trigger of the
  catalogs names one there; the flyby trigger itself writes the sequence directly. Unchanged code.
- TR5 sound sources: TR5 compresses its samples through the Windows audio codecs, so the TR5 sections compile without
  sounds on Linux and the sound sources are left out with the "missing" warning (as in the objects level of G4).

## Tests run on Linux

- Full solution build: 0 errors, 963 warnings (the same count as the base commit; none in touched files).
- `Tools/CloudSession/run-tests-linux.sh TombLib.Tests` with the `LevelData.Compilers`, `Architecture`,
  `TriggerReferenceDeletion` and `RoomGeometry` tests after each commit: 174 pass, 29 skipped (the Windows-only goldens),
  including the new object table goldens, G4/G5 with ImportedGeometry, the TombEngine collision goldens, the room vertex
  goldens, the texture packing goldens, the pathfinding goldens, G3, the layering tests and
  `TriggerReferenceDeletionTests` (which build floor data through `ClassicFloorData` without a full compile).
- `newfail.sh` over TombLib.Tests (853 of 989 pass), TombEditor.Core.Tests, TombIDE.Core.Tests and WadTool.Tests: no
  failure outside the Linux baseline.

## To check on Windows

- `TombLib.Tests`, category `WindowsGolden` (`TheCompiledFile...WhatTheWindowsGoldenSays` for classic and TombEngine):
  those goldens are not committed yet. When they are written, write them from the base commit and from this branch and
  compare (no sharing commit changed a byte on Linux). They cover `Ng.cs`, which now reads the camera tables (TRNG and
  TRNGCE files).
- `CompiledObjectTablesGoldenTests` was written on Linux. It holds integers and the depth of field floats (four
  decimals, values set exactly); the TR5 section has no sounds because of the audio codecs, and on Windows TR5 compiles
  the same (the test gives TR5 no sound catalog either). The rounding uses `Math.Round` on doubles and floats, the same
  on both platforms. If it fails on Windows, run it on the base commit first; if it fails the same way, the Windows run
  is authoritative (section 5.3): regenerate there with `TE_UPDATE_GOLDENS=1` and say so.
- `TombEditor.Tests` `TransformedRoomsFloorDataTests` (needs WPF, in the Linux baseline) builds floor data through the
  trigger parameter encoder on first use.
- By hand, if wanted: compile a TR4, a TRNG and a TombEngine level with cameras (sniper and locked), sinks, flyby
  sequences, sound sources in flip rooms and triggers on them, and play the camera and flyby triggers in game.

## Library candidates (IDEKit)

None: the item is suite compiler code.
