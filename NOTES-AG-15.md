# AG-15: lighting commands for Tomb Editor

Branch `agents/AG-15`, cut from `9ca71faa`. Built and compiled on Linux only.

## What was built

A new command group, Lights (`TombEditor/Commands/Lights/`), with six Actions, all on the allow-list in
`TombEditor/Agent/TombEditorAgentRules.cs` (reviewable edits, each undoable, and a relight that changes no level data).
Every one takes its rooms by slot and its lights by the address of `lights.list` / `objects.list` (room, index,
fingerprint, or script id / Lua name), shows nothing, leaves the selection of the user alone, and answers what changed.

| Id | Arguments | What it does and answers |
|---|---|---|
| `lights.add` | `room`, `x`, `z` (sector), `type`, `height` (world units above the floor of the sector), `settings?` | Adds a light at the middle of an open sector. Answers the light as `lights.list` gives it (address with the new object-list fingerprint, position, direction, settings), the names of what was set, what the light does in the game version, and whether the viewport still shows the old lighting. One undo step. |
| `lights.move` | `target`, `toX?`, `toY?`, `toZ?` (world units relative to the room) | Places a light at a position of its room; a point outside the room or in a wall sector is refused (what the editor's own drag refuses, `EditorActions.MoveObject`). One undo step; none when the light is already there. |
| `lights.edit` | `target`, `type?`, `settings?` | Changes the type and settings. Answers the names of the settings that changed; no undo step when nothing changed. |
| `lights.set-room-ambient` | `rooms`, `color` | Sets the ambient light of rooms (one undo step for all). TR1/TR2 store the brightness as a gray from 0 to 1, as the editor's ambient dialog does; the answer says so. |
| `lights.set-room-sun` | `rooms`, `settings` | Changes the one sun light of each room, or adds one in the middle of a room that has none; a room with more than one sun is refused before anything changes. One undo step for all rooms. |
| `lights.relight` | `rooms?` | Bakes the lighting of the rooms (or all) now, through the editor's own relight path (`Editor.RelightRooms`, the same core the Lighting mode and `UpdateRoomsLighting` use). No undo step, no level change. |

`settings` (`LightSettings`) holds color (0 to 2), intensity (-128 to 128), inner/outer range (sectors, 0 to 256),
inner/outer angle (degrees, 0 to 180), directionY (heading in degrees, 0 toward +z, 90 toward +x), directionX (tilt,
-90 straight down to 90 up), enabled, quality, obstructedByGeometry, static, dynamic, importedGeometry and
castsDynamicShadows; the ranges (`LightValueRanges`) are what the commands accept, chosen to match the limits of the
lighting panel (the panel's XAML states its own limits and does not read them). A setting that the type does not use is refused
with the list of those settings (the same rules the lighting panel uses to enable its fields).

Engine support is stated in every light answer (`support`: bakedIntoRooms, lightsMoveables, notes) and enforced where
a thing does nothing: a fog bulb before TR4 is refused (the compiler drops it and it is not baked), dynamic shadows
outside Tomb Engine are refused, and so is the color of a fog bulb in TR4/TRNG (it takes its density from its intensity,
and the editor's color picker refuses it too). The refusal of an unavailable type answers the note of
`LightEngineSupport`, so the reason is written once. A color given to an existing fog bulb in TR1-TR3 (where the bulb does
nothing at all) is not refused: the answer's `support` notes say that the bulb does nothing in that version.

Supporting changes:

- `TombLib/TombLib/LevelData/Lighting/` (new, namespace `TombLib.LevelData.Lighting`, pure, no UI or editor state):
  `LightTypeTraits` (which settings a type uses, and `NameOf`, the words for a type that every message uses), `LightEngineSupport` (what a type does in a game version, read from
  the compilers), `LightValueRanges` (the panel's limits) and `RoomAmbientLight` (the gray rule of TR1/TR2).
- `Editor.RelightRooms` and `IEditorChanges.RelightRooms`: bake rooms whatever the mode. `UpdateRoomsLighting` and the
  switch to the Lighting mode now call the same private core (`RelightRoomsCore`); their behavior is unchanged.
- `LightingViewModel` (lighting panel) uses `LightTypeTraits` instead of its private copies of the same rules, and
  `AmbientLightEditor` uses `RoomAmbientLight`; behavior unchanged.
- `ObjectDetailsReader.LightEntryOf` builds a light entry with its address; `lights.list` and every lights answer use it,
  so the answers are the light as `lights.list` gives it.
- English texts: a `Lights` block in `TombLib/TombLib.WPF/Resources/Localization/EN/TombEditor.json`.
- Registration in `TombEditorServiceCollectionExtensions` (two lines), the group claims no legacy command
  (`CommandGroupClaim.None`): the Add light menu commands start the mouse placement and stay legacy.

### Engine support, as read from the compilers

- Baked (room vertex colors): `RoomGeometry.Relight` / `CalculateLightForVertex` bake every type but the fog bulb,
  for every game version; the classic and Tomb Engine compilers both call `Room.RebuildLighting`
  (`Compilers/Rooms.cs:28`, `Compilers/TombEngine/Rooms.cs:38`).
- Lights for moveables: the classic compiler (`Compilers/Rooms.cs`, `ConvertLights`) drops spot, shadow and fog bulb
  lights before TR4 and sun lights before TR3, never writes an effect light, and in TR4 maps a fog bulb's intensity to
  its color. The Tomb Engine compiler writes every type but the effect light. TR1/TR2 rooms are lit in gray
  (`PackLightColor`) and their lights for moveables carry no color (`Structs.cs`).
- **Docs to correct (coordinator):** `docs/agents.md` says "sun lights before TR3" refuse and AG-24 says "TR1 and TR2
  have no sun lights (the compiler drops them)". The compiler only drops them from the lights for moveables; a sun light
  is still baked into the rooms of TR1/TR2. So the commands do not refuse a sun light there: they answer
  `lightsMoveables: false` with a note. Whether the engines limit sun lights per room was not checked (AG-24 asks for it).

## Tests

Ran on Linux (`Tools/CloudSession/run-tests-linux.sh` after a Debug x64 build):

- `TombLib.Tests`, whole project: no failure outside `linux-test-baseline.txt`. New and passing:
  `LevelData/Lighting/LightEngineSupportTests` (the baked flag agrees with `RoomGeometry.CalculateLightForVertex` for
  every type and version; every unavailable type says why; the TR1/TR2 ambient gray rule). The layering tests and
  `RepositoryHygieneTests` pass with the new folder.
- `TombEditor.Tests`, whole project: no failure outside the baseline except the new tests below, which build the editor
  and need WPF (they fail on Linux for want of `WindowsBase`).

Need Windows:

- `Tests/TombEditor.Tests/Composition/LightsCommandTests.cs` (new): the table and English texts, one undo step per edit
  with undo and redo restoring the level dump, the add position and settings, the changed-names answer and no step for
  a no-op edit, the refusals (type, range, engine, stale address, wall, two suns) changing nothing, the sun added and
  changed in one step, the TR2 ambient gray, the relight outside the Lighting mode, and the strict-dialog runs.
- `TombEditorAgentRulesTests`: the lights ids join the list; their runs come from `LightsCommandTests.StrictCases()`.
  `Composition/Goldens/AgentCommands.txt` got the six new blocks appended, generated on Linux with a scratch test that
  calls `CommandDescriptor.Create` for each id (the call the contributor makes); the same scratch call reproduced the
  existing `objects.rotate` block byte for byte. If the golden test fails, regenerate with `TE_UPDATE_GOLDENS=1` and
  review the diff.
- `EditorLightingGatewayTests.RelightBakesOutsideTheLightingMode_OnceARoom_WithoutUnsavedChanges` (new).

After the review fixes (one name helper `LightTypeTraits.NameOf`, the unavailable-type refusal taken from the
`LightEngineSupport` note, `ObjectDetailsReader.LightEntryOf`, the TR4-only fog bulb color refusal) the full solution
build ends with 0 errors, and `TombLib.Tests` filtered to `Lighting` passes on Linux (8 tests). The refusal of a fog
bulb in TR2 in `LightsCommandTests` (Windows) covers the note-based message.

## Check on Windows

1. Run `Tests/TombEditor.Tests`, especially `LightsCommandTests`, `TombEditorAgentRulesTests`,
   `EditorLightingGatewayTests`, `WpfLightingRegressionTests` and `LocalizationKeyTests`.
2. Facts taken from reading the fixture code, not from a run: hall sector (2, 4) is a wall and (2, 3), (6, 4), (2, 2)
   and (3, 2) are open; the annex has no light; the TR2 fixture has the hall's point light; the level dump covers light
   settings and room ambient light (the undo tests compare dumps).
3. Open Tomb Editor: the lighting panel should enable the same fields per light type as before (it now reads
   `LightTypeTraits`), and the ambient light dialog of a TR2 level should still store a gray.

## Left out

- Deleting lights: `objects.delete` already does it (named in the descriptions).
- Room light effects (glow, flicker, sunset) and light interpolation: room properties, not lights; `rooms.get` reads
  them, and no command here writes them.
- Per-room light count limits (the classic compiler warns above `Limit.RoomLightCount`): engine limits as data are AG-23.
- The lighting assistant (dark or flat rooms) is AG-20.
- The status table in `docs/agents.md` was not updated; that file belongs to the coordinator.

## Library candidates (IDEKit)

None: the commands use the existing command, descriptor and undo APIs as the other groups do.
