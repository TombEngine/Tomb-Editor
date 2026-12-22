# AG-20: lighting assistant for Tomb Editor

Branch `agents/AG-20`, cut from `a0cdf22c`. Built and tested on Linux only.

## What was built

Two Queries in a new command group, Lighting assistant (`TombEditor/Commands/LightingAssistant/`), both on the
allow-list in `TombEditor/Agent/TombEditorAgentRules.cs` as recommended (they only read). They estimate light, report
and suggest; they never add or change a light (an agent places lights with the AG-15 `lights.*` Actions).

| Id | Arguments | What it answers |
|---|---|---|
| `lights.levels` | `room`, `area?` (sectors), `meantToBeDark?` | Two grids of text seen from above, north (+z) up, one cell per sector: `light`, the mean brightness of the floor of each sector, and `depth`, how much the light at the middle of a sector depends on the way a face faces. Both in percent of normal brightness (100 shows a texture as painted, 200 is the most the engines show). `#` wall, `-` no floor face (floor opening, wall portal). At most 32 by 32 sectors, with a `cut` text for a larger room. A summary of the whole room (the entry of `lights.check`), the limits and a fingerprint. |
| `lights.check` | `rooms?`, `darkRooms?`, `all?`, `offset?`, `limit?` (default 50, max 200) | The rooms that are too dark or flat (or every checked room with `all`), by slot, one entry of fixed size per room: problems, mean/min/max floor brightness and dark sector count (percent), mean color (0 to 2), depth (percent), counts of lights, directional lights and suns, an `advice` text with the commands, and for a flat room a `suggestion`: the command (`lights.set-room-sun`, or `lights.edit` with the target when the room has several suns), the `LightSettings` to pass as they are, the depth the room would then have, and what a sun does in the game version. Counts over all checked rooms, paging, the limits and a fingerprint. |

A room is **meant to be dark** when it is named in `darkRooms` (`lights.check`), passed with `meantToBeDark`
(`lights.levels`), or carries the room tag `dark` (any case; `RoomLightCheck.DarkTag`). Such a room has no problem and
gets no sun light; its measures are still answered.

### How the estimate works (pure, `TombLib/TombLib/LevelData/Analysis/Lighting/`)

Namespace `TombLib.LevelData.Analysis.Lighting`, no UI, editor state, compiler or graphics dependency (per section 7 of
`docs/tomblib-architecture.md`); the layering tests pass.

- `RoomLightEstimate.Of(room)` computes the baked vertex colors of the room with the editor's own baking, into an array of
  its own (the colors the editor shows stay as they are), at the editor's preview quality (one shadow ray per light). The
  brightness of a sector is the area-weighted mean of the colors of its floor triangles (the mean of what the engine
  spreads across them), as luma; colors are capped at 2.
- The **depth** of a sector is measured at a probe in its middle, 512 units above the floor (or halfway to a lower
  ceiling): the light of the six faces that face the axis directions, computed with the same per-vertex baking, brightest
  minus darkest. Why only sun and spot lights give depth: `RoomGeometry.Relight` bakes room faces with
  `legacyPointLightModel: true`, where a point or shadow light uses the face normal as its direction (`dotN` is always 1),
  and an effect light ignores normals; a sun (`CalculateSunLight`) and a spot (`CalculateSpotLight`) scale with
  `-dot(direction, normal)`. A room without an enabled sun or spot light therefore has depth 0 exactly, and the probe
  skips the six faces then.
- `RoomLightCheck.Check(estimate, meantToBeDark)` flags `tooDark` and `flat` and, for a flat room, suggests a sun:
  - the existing sun of the room (its color and direction kept, its intensity raised, turned on and baked), or a new one
    at the middle of the room where `lights.set-room-sun` puts it, heading 30 degrees and tilted 50 degrees down, colored
    with the hue of the room's own light halfway to white (white in TR1/TR2, which light rooms in gray);
  - the intensity is what brings the depth to the target: a sun gives a probe a depth of
    `intensity * luma(color) * max(|direction component|)` when nothing blocks it; never above 1, and never below the
    intensity of an existing sun that is on (then the geometry blocks it, not its strength);
  - the effect is then measured with the room's other baked lights (`ExpectedDepth`); when the geometry blocks the sun
    and turning its obstruction off helps, the suggestion turns it off.
- `RoomLightMap.Render` draws the grids with the text map's grid layout (`TextViews/TextGrid`).

### Thresholds (`LightingThresholds`, named constants with their reasons)

| Constant | Value (brightness, 1 = normal) | Why |
|---|---|---|
| `TooDark` | 0.2 (20%) | Below the ambient light the editor gives a new room (0.25, `LevelSettings.DefaultAmbientLight`), which builders treat as a dim room with no light of its own. |
| `Flat` | 0.125 (12.5%) | Two steps of the room vertex colors of TR3 to TR5: `PackColorTo16Bit` in `TombLib/TombLib/LevelData/Compilers/Rooms.cs` stores each channel as `color * 16`, 5 bits, so one step is 1/16 of normal brightness. |
| `SuggestedDepth` | 0.25 (25%) | Four of those steps: visible shape, still subtle. |
| `MaxSuggestedSunIntensity` | 1 | A sun of intensity 1 and color 1 adds full normal brightness to the faces it faces (`CalculateSunLight`: `diffuse * intensity * 8192 * color / 64`, then `/ 128` in the baking). |
| `SuggestedSunTilt`, `SuggestedSunHeading` | -50 and 30 degrees | Down steeply enough that floors catch more than walls; off the axes so the four wall directions each get a different share. |
| `ProbeHeight` | 512 units | Half a sector, about Lara's waist. |

These numbers come from the editor's baking and the compilers, not from engine sources. The 1/16 step holds for TR3 to TR5
and TRNG with 16-bit room lighting; TR1/TR2 store a 13-bit gray, TRNG can use 32-bit room lighting and TombEngine floats,
where smaller differences show, so `Flat` is on the safe side there.

### Engine facts checked for this item

- **TR1 and TR2 sun lights**: checked in `LevelCompilerClassicTR.ConvertLights` (`Compilers/Rooms.cs`): a sun light is
  skipped for the lights of the room (which light moveables) when the native version is below TR3; the baking
  (`RoomGeometry.Relight`, called through `Room.RebuildLighting` by both compilers) bakes it into the room vertex colors
  for every version. The advice of a flat TR1/TR2 room says so, and every suggestion carries `support` from
  `LightEngineSupport` (AG-15). This agrees with the correction noted in `NOTES-AG-15.md`.
- **Whether an engine limits sun lights per room** was not checked: no engine source is in this checkout. The check does
  not state a limit; with more than one sun it points to `lights.edit` because `lights.set-room-sun` refuses such a room.

### Supporting change (behavior unchanged)

`RoomGeometry.Relight` is split so the estimate runs the same code: `GetBakedLights(room)` (the lights with the static
switch on), `CalculateVertexColor(room, lights, position, normal, highQuality)` (ambient plus every light, not below
zero, `/ 128`), and `CalculateVertexColors(room, highQuality, span)` (every vertex, then the shared-vertex averaging).
`Relight` now calls `CalculateVertexColors` with `CollectionsMarshal.AsSpan(VertexColors)`; the operations and their
order are the same, so the colors are bit for bit the same (`RoomGeometryTests` pins that the colors computed apart are
what a relight stores, and that computing them apart leaves the room alone).

### Shared files touched (one or two lines each)

`TombEditor/Agent/TombEditorAgentRules.cs` (two ids, one remark line), `TombEditor/Composition/TombEditorServiceCollectionExtensions.cs`
(registration), `TombLib/TombLib.WPF/Resources/Localization/EN/TombEditor.json` (a `LightingAssistant` block after
`Lights`), `Tests/TombEditor.Tests/Composition/Goldens/AgentCommands.txt` (two blocks after `lights.relight`),
`Tests/TombEditor.Tests/Composition/TombEditorAgentRulesTests.cs` (the two ids in the query set and their runs).

## Tests

Ran on Linux (`Tools/CloudSession/run-tests-linux.sh` after a Debug x64 build):

- `TombLib.Tests`, whole project: no failure outside `linux-test-baseline.txt`. New and passing:
  - `LevelData/Analysis/Lighting/RoomLightCheckTests` (9 tests): ambient-only floors have the ambient brightness and a
    point light brightens near floors most; point and effect lights give depth 0 (flat) and a sun straight down gives
    exactly its intensity of depth and lights a floor wherever it is; a dark room is too dark and flat unless meant to be
    dark; the dark tag; the suggested sun, placed as suggested, gives the room the promised depth and the room is no longer
    flat; a weak sun is strengthened in its own direction and a new TR2 sun is gray; a sun the geometry shadows gets its
    obstruction turned off; the grids (north up, `#`, `-`, percent) and the cut of a large room.
  - `LevelData/RoomGeometryTests` (1 test): the relight refactor.
  - `TombLibLayeringTests` and `RepositoryHygieneTests` pass with the new folder.
- The two `AgentCommands.txt` blocks were generated on Linux with a scratch test that calls `CommandDescriptor.Create`
  with the two argument and answer types (the call the contributor makes), as AG-15 did; the scratch test was removed.
- A scratch run over the shared fixture level (`FixtureLevel.CreateLevel`) gave: every room flat (the hall has a point
  light, the annex and the island ambient only, the upper room's spot cone misses every probe), the hall's suggested sun
  promising 24% and giving 24.5% once placed with its settings rounded to two decimals.
- Measured in Debug: a 40 by 40 room with 12 point lights and a sun takes about 60 ms to estimate and 25 ms to check
  (a relight of it takes about 30 ms). `lights.check` estimates rooms in parallel.

Need Windows (they build the editor and fail on Linux for want of `WindowsBase`):

- `Tests/TombEditor.Tests/Composition/LightingAssistantQueryTests.cs` (new): the texts of the group; the hall of the
  fixture is flat, the suggested settings passed as they are to `lights.set-room-sun` complete and give the hall the
  promised depth (within 1%); the check answers rooms with problems only, every room with `all`, pages, and leaves out a
  room in `darkRooms`; seven refusals; no undo step and the vertex colors of the room unchanged.
- `TombEditorAgentRulesTests` (golden of the agent commands, the strict runs of the two queries), `LocalizationKeyTests`.

## Check on Windows

1. Run `Tests/TombEditor.Tests`, especially `LightingAssistantQueryTests`, `TombEditorAgentRulesTests` (if the golden
   differs, regenerate with `TE_UPDATE_GOLDENS=1` and review the diff), `LocalizationKeyTests`, `LightsCommandTests` and
   `WpfLightingRegressionTests` (the relight path now goes through the split methods).
2. Open Tomb Editor on a real level, switch to the Lighting mode and move a light: the room lighting must look and update
   as before (the relight refactor).
3. With an agent: `lights.check` on a real level, then `lights.levels` of a flagged room, compare the light grid with the
   Lighting mode view of the room, apply a suggestion with `lights.set-room-sun`, relight and check that the room shows
   the expected depth.

## Not verified

- The estimate against the compiled game: only the room geometry is estimated (static meshes, imported geometry and
  moveables are lit differently), at preview quality (the compile uses soft shadows unless in fast mode), without the
  room light effects, the water tint, caustics, flares and fire. A brightness of 100% was not compared with a screen
  capture of an engine.
- The `TooDark` and `Flat` limits are judgment from the vertex color format and the editor default, not tested on
  players; they are named constants, easy to tune.
- Whether engines limit sun lights per room (see above).

## Left out

- Laying out lights: by the item, an agent places lights with AG-15.
- Brightness of walls and ceilings per sector, and too bright rooms: the item asks for too dark and flat only; the grid
  reports floors. The depth probe covers all six face directions.
- A viewport overlay of the estimate: not asked; the grids are text.
- The status table in `docs/agents.md` was not updated; that file belongs to the coordinator.

## Library candidates (IDEKit)

None: the queries use the existing command, descriptor and paging patterns of the other groups.
