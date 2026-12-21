# P3P-SR: smart raise of connected diagonal halves

Item: docs/diagonal-halves.md section 12 (P3+ smart raise). Branch `agents/P3P-SR`, cut from `82c4905d1` (phase 1 of
the halves and P3-S1..S5 merged). No command ids were added; `geometry.raise` keeps its arguments and answer and gains
the behaviour (its description says so).

## What was built

### The plan (TombLib/TombLib.Data/LevelData/SectorEditing, pure, tested on Linux)

- `ConnectedHalvesPlan.Create(room, region, surface, increment)`: one decision per split sector of the selection, read
  from the room before anything moves. `MoveOf(x, z)` gives a `ConnectedHalfMove`: `PerSector` (not planned: the raise of
  one sector, which moves the main half, as before), `StepHalf` or `WholeSurface`. `ConnectedHalvesPlan.Apply(sector,
  surface, move, increment)` carries a move out; it returns `false` for `PerSector` (and for `StepHalf` on a surface
  without a split), and the caller then runs the old per-sector edit.
- The rule, as section 12 states it:
  - a half is connected when across one of its two outer edges the neighbour is in the selection (same room), its facing
    edge is open floor (ceiling for W/S), not a full wall and not the solid half of a diagonal wall, and both edges have
    the same heights at both corners;
  - edge heights are read per half with `SectorSurface.GetEdgeHeight` (phase 1 API), so a flat step half reads its apex
    and a detached one its own heights;
  - step half only: `StepHalf` (the apex and, while detached, the step half's own two diagonal heights, with
    `GetStepDiagonal`/`SetStepDiagonal`); both: `WholeSurface` (`SectorSurface.Offset`, so a detached step half moves
    too); main half only or none: `PerSector`;
  - step-rule fallback: when moving the step half alone would take it past the main half at either diagonal corner
    (above it on a floor while raising, below it on a ceiling while lowering), the whole surface moves;
  - diagonal walls: only the open (floor or ceiling) half can connect; it then moves alone (`StepHalf`), see "How the
    open points were read";
  - selection border: neighbours outside the selection never count; a neighbour with a wall portal never counts
    (portal-connected sectors are left out, single room);
  - sectors without a split are not planned;
  - a selection of one sector (`region.Count <= 1`) is not planned;
  - ceilings: the same rule with the ceiling heights and the ceiling step rule.
- Halves held by the selection (P3-S1..S5): a held half of the edited surface is already a target and is not planned
  (it moves as before, by `SectorHalf.RaisesDiagonalStep`); a neighbour held as one half counts only across the edges of
  that half, since only that half moves; only sectors held whole (or held as a half of the other surface) are planned.
- `SectorPart.HalfOn(sector, surface)`: the half of a surface that a part limits an edit to. It was
  `SectorHalf.On` in TombEditor.Core; it moved down to `SectorPart` so the plan in TombLib.Data can use the same rule,
  and `SectorHalf`, `SelectionMask` and the tests call it there (no behaviour change).

### Wiring (TombEditor)

- `EditorActions.EditSectorGeometry` takes `raiseConnectedHalves` (default `false`). When it is set and the edit moves
  the whole face (no smoothing, `ArrowType.EntireFace`) without the other diagonal half (or, for a drag, without the
  step triangle grabbed), it builds the plan before the first edit, and each sector (and its
  wall-portal twin) is moved by the plan or, when the plan does not name it, by `SectorArrowEdit.Apply` as before. One
  geometry undo step covers the whole edit, as before. The extra splits (E/D, R/F) give an empty plan.
- Callers that pass the option: `SectorServices.Raise` (Q/A and W/S through `SectorCommandWrappers.Raise`, and the
  agent command `geometry.raise`), reading it in one place through `IEditorConfiguration` on the `EditorAccessor`; and
  the Drag tool (`Panel3DMouseMove`). Y/H and U/J pass `oppositeDiagonal`, so they are not planned. Edge and corner
  arrows, Alt smoothing, the pencil/brush/shovel tools, the terrain, dome and other shape tools are unchanged. `Editor`
  gained nothing.

### Setting

- `Configuration.Editor_RaiseConnectedDiagonalHalves`, default `true`; Options > 3D window, next to "Clicking a split
  sector selects the half under the cursor", text "Raise connected diagonal halves with the selection"
  (`Opt_Editor_RaiseConnectedDiagonalHalves` in `TombLib.WPF/Resources/Localization/EN/TombEditor.json`). Off gives the
  old per-sector behaviour.

### Agents

- The description of `geometry.raise` (`Geometry.RaiseDescription` in TombEditor.json) describes the behaviour and the
  option; `docs/agents/tombeditor-commands.md` was regenerated with `dotnet run --project Tools/AgentReference
  -p:Platform=x64`. The AgentCommands golden holds no command descriptions and did not change. The answer is unchanged:
  `halves` still lists only the halves the caller gave; the halves the plan moved are not reported (an agent reads them
  back with `sectors.get`).

### Goldens

The fixture hall has a diagonal step at (3, 2) inside the characterization selection (2, 2)-(5, 4), whose level half
meets the floor of (4, 2). With the option on by default, five command goldens change: `RaiseQA1Click`,
`RaiseQA4Click` (the step now rises whole instead of tearing from (4, 2)), `LowerQA1Click`, `LowerQA4Click` (the level
half now follows (4, 2) down; before, the sector did not move), `Redo.after-undo` (it redoes `RaiseQA1Click`) and
`Undo.after-edit` (its "-" side is the level after `RaiseQA1Click`, so its geometry line and the line of (3, 2) now
match the "+" side of `RaiseQA1Click`; it was missed at first and fixed after the review). The
goldens need WPF, so they were not regenerated with `TE_UPDATE_GOLDENS=1`: the level-difference sections were produced
on Linux by a throwaway test that ran the same edit as `EditSectorGeometry` on the fixture (plan, per-sector raise, the
wall-portal twin, `SmartBuildGeometry`) and diffed `LevelTextDump`s. The same throwaway run with the plan off reproduced
the four old goldens byte for byte before the new ones were written, so the geometry hashes should match on Windows;
only the level-difference section and the line count changed. `Undo/RaiseQA1Click.txt` still says 20 lines and was
left as it is.

## How the open points of the rule were read

- **Step rule.** Section 12's fallback ("if moving only the step half would break the step rule") is read per
  diagonal corner, as section 7 phrases the invariant: the step half must not pass the main half at either diagonal
  corner after the move. Today's `RaiseSectorStepWise` refuses only when the apex already equals one diagonal corner;
  the plan's check is stricter (a raise larger than the gap also falls back to the whole sector), so a smart raise never
  creates a criss-crossed step. A move in the free direction (floor down, ceiling up) never falls back.
- **Diagonal walls.** Read literally: the open half moves alone and the solid half stays, whatever its height; only
  `FixHeights` (run after every sector, as before) can change the solid half. So the open floor of a diagonal wall can
  rise above the wall's hidden corners; the wall geometry snaps such a QA band to the floor (`SectorWallData`, QA
  crossover), so nothing new is drawn. If the owner prefers the step-rule fallback for walls too (the hidden half rising
  with the floor), it is a one-line change in `ConnectedHalvesPlan.Plan` and a test.
- **Main half only.** Section 12 says "today's behaviour", so a split sector whose main half alone is connected still
  refuses A when its halves touch (the old step rule), and can tear from its lowered neighbours. A symmetric fallback
  (move the whole sector when the main half alone cannot move) would close that gap; it was not built because the
  section says otherwise.

## Tests

New, `Tests/TombLib.Data.Tests/LevelData/SectorEditing/ConnectedHalvesPlanTests.cs` (net10.0, plain `dotnet test`, run on
Linux, all pass). Every case of section 12 "Tests and effort":

- a 3x3 pit whose corners are split: Q raises the pit and the step halves of the corners, the main halves stay on the
  room floor; a 3x3 square with flat split corners rises evenly (whole sectors, by the step rule);
- a step half that matches its neighbour vs one that does not;
- the open half of a diagonal wall follows Q, the solid half stays;
- the selection border (a neighbour outside the selection does not count);
- a one-sector selection is not planned;
- ceilings, with the ceiling step rule (lowering until the step half would sink below its main half, then whole);
- the step-rule fallback on floors, also for a raise larger than the step;
- held halves: a held half is not planned, a neighbour held as a half counts only across that half;
- a detached step half connects by its own heights and moves them;
- `Apply` leaves a sector to the per-sector raise when the move does not fit.

A mutation run (dropping the step-rule fallback, the held-neighbour rule, the wall rule, the detached move, the held-half
skip, the selection check) fails at least one test each.

New in `Tests/TombEditor.Tests/Composition/SectorGroupTests.cs`:
`TheRaiseKeyMovesTheConnectedStepHalvesOfTheSelectionInOneStep_OnlyWithTheOptionOn` (the key raise with the option on
and off, and one undo step). It builds an `Editor`: **Windows only, not run here**.

Run on Linux, no new failures against `Tools/CloudSession/linux-test-baseline.txt`:

- `dotnet test Tests/TombLib.Data.Tests -c Debug -p:Platform=x64`: 70/70 pass.
- `TombLib.Tests` (run-tests-linux.sh): 0 new failures (RepositoryHygieneTests and the layering tests pass).
- `TombEditor.Core.Tests`: 0 failures; with Lavapipe (`VK_DRIVER_FILES=/usr/share/vulkan/icd.d/lvp_icd.json
  TOMBEDITOR_VK_VALIDATION=1`) 138/138 pass, the render tests included.
- `TombEditor.Tests`: 0 new failures (the WPF-bound tests fail as in the baseline).

Full solution build: 0 errors; no new warnings in the touched files.

## Not verified / check on Windows

- `TombEditor.Tests`: `CommandEffectsTests.TheCommandDoesWhatTheGoldenSays` for `RaiseQA1Click`, `RaiseQA4Click`,
  `LowerQA1Click`, `LowerQA4Click`, `Redo.after-undo` and `Undo.after-edit` (hand-produced goldens, see Goldens), the
  `CommandEffectsThroughTheHostTests` smoke case `RaiseQA1Click`, `UndoRoundTripTests` (`RaiseQA1Click`),
  `SectorGroupTests` (the legacy/core pairs `RaiseQA1Click` and `LowerWS4Click` and the new option test). If a golden
  differs only in its geometry hash, regenerate it with `TE_UPDATE_GOLDENS=1` and check that the sector lines match the
  ones here.
- By hand: Options > 3D window shows the new check box, on by default. In a room, make a 3x3 sunken area with diagonal
  steps at its corners (step halves in the pit) and a diagonal wall at its edge; select the area and press Q/A and
  W/S, and drag the floor with the Drag tool: the step halves and the open half of the wall follow the area, the main
  halves facing the room floor stay, nothing tears; one Ctrl+Z undoes each key press. Turn the option off: the old
  per-sector behaviour. Y/H, edge and corner arrows, Alt smoothing and a one-sector selection behave as before.

## Review fixes

- `Undo.after-edit` golden updated (blocking finding): no other golden still carried the old `RaiseQA1Click` state
  (the old geometry hash `3d8d1cde760716c0` no longer appears anywhere under `Tests`).
- `ConnectedHalvesPlan.StepHalfPassesMainHalf` no longer allocates an array per call; it checks the two diagonal
  corners through a small helper.
- Not changed, left for the owner (review nits): `geometry.raise` still follows the user option with no argument to
  override it and no report of the halves the plan moved (see Agents and "Left out"); the "main half only" case keeps
  today's refusal, so a neighbour's half can follow while a refused main half stays (see "Main half only").

## Left out

- Sectors connected through portals (single room, as section 12 says).
- Reporting the halves the plan moved in the answer of `geometry.raise`.
- The symmetric fallback for a main half that cannot move alone (see "Main half only").

## Library candidates (IDEKit)

None.
