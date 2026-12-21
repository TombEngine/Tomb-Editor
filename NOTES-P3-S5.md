# P3-S5: half selection of split sectors

Item: docs/selection-mask.md section 7 item 3 (sections 2.1-2.4, 3.5, 4.2-4.3). Branch `agents/P3-S5`, cut from
`e6d5be928` (P3-S1..S4 merged). Independent heights of halves, extra probe points and the smart raise are out of scope
and were not built.

## What was built

### Data (TombLib/TombLib.Data/LevelData, tested on Linux)

- `SectorPart`: `None`, `Whole` or `Half(corner, surface)`; the corner is the half's right-angle corner (away from the
  diagonal), the surface is `SectorVerticalPart.QA` (floor) or `WS` (ceiling). `OtherHalf`, `IsValidOn(sector)` (the
  surface has a split and the corner lies off its diagonal). `SectorCell(Position, Part)`.
- `SectorRegion` carries a sparse map of halves next to its bit mask. Every rectangle-shaped read (`Contains`, `Count`,
  `IsWholeRectangle`, `TryGetRectangle`, `ToRectangles`, the corners and the ring) counts a half as its whole sector, so
  every tool that does not know halves acts on whole sectors, as 2.4 asks. Half-aware code reads `PartAt` or `Cells`.
  `With` normalizes (both halves of one surface -> whole, a whole stays whole, a half of the other surface replaces the
  half), `Without` takes a half out of a whole (the other half stays), `WithPart` sets exactly, `Widened` drops every
  half, `Resolve(room)` turns a half whose sector has no matching split any more into its whole sector (a stale half).
  `Union`/`Except`/`Intersect`/`Translate`, equality, hash and `ToString` include the halves.
- `EditorState`: a selection with halves always keeps its region (never collapses to the rectangle).

### Rules (TombEditor.Core, tested on Linux)

- `SectorEditing/SectorHalf`: `FromFace(sector, face)` (floor/ceiling triangles through `SplitHalves`; the diagonal faces
  of a diagonal wall pick its solid half; every other face and an unsplit sector give `Whole`), `On`,
  `RaisesDiagonalStep` (Q/A/W/S on a half: the existing `diagonalStep` of `RaiseSectorStepWise`, the flat half moves its
  one corner, the sloped half its three; the key for the other diagonal half flips it), `TexturesFace`.
- `Selection/SectorClick`: the click/drag rule of 3.5. A press selects the picked part at once; once the pointer is over
  another sector or has moved more than 8 pixels it is a drag and selects whole sectors (so a whole split sector can
  still be selected alone by a small drag inside it).
- `SectorRegionDrag` keeps the anchor's part (Ctrl+Shift click adds, removes or toggles the picked half), `Widened()` for
  the drag; `SectorSelectionGestures.IsSelected(region, sector, picked)`.

### Editor (TombEditor, WPF, not run on Linux)

- Setting `Rendering3D_SelectSplitSectorHalves` (default on), in the options dialog next to the auto-switch of rooms;
  off, every click picks whole sectors as before.
- Command id `WidenHalfSelection` ("Widen half selection to whole sectors", `CommandType.Edit`, no default key), in the
  Edit menu after Select all: every selected half becomes its whole sector, the arrow stays.
- Panel3D mouse down/move use `SectorClick` and the half-aware drag.
- `EditorActions.EditSectorGeometry`: the whole-face arrow (not smooth) passes each sector's own `diagonalStep` from its
  part; edge and corner arrows and the smooth edit act on whole sectors. `TexturizeAll` (fill) and `TexturizeGroup`
  texture only the selected half's triangle of the floor or ceiling.
- 2D grid: a half is drawn as its filled triangle with an outline; the rectangle outline only for a plain rectangle.
- Agent command `geometry.raise` takes an optional `halves` argument (`[{x, z, corner}]`, at most 256, needs `part` qa or
  ws, the whole-face arrow and no smooth; each half must lie in the area or cells and match its sector's split, else
  the command is refused with invalid arguments). Schema change: `AgentCommands.txt` and docs/agents regenerated from the
  catalog. The answer does not echo the halves. The legacy key wrapper passes the selection's halves under the same
  conditions (more than 256 halves -> toast and refusal).

### Rendering

- `SelectionMask.Pack(region, room, arrow)`: one byte per sector (four per word) at binding 3: bit 0 selected, bit 1
  half, bit 2 ceiling, bits 3-4 corner, bit 5 solid half of a diagonal wall (its diagonal faces), bit 6 the half moves
  whole (whole-face arrow: plain selection, no split picture). A selection with halves is always masked.
- `RoomGeometry.hlsl`: `SelectedPart` and `FaceShowsPart`; the vertex shader decides per face whether the face belongs
  to the selected part (geometry view: from the face's arrow tile of P3-S4; textured views: from a face code in the high
  four bits of the blend-mode byte, `SelectionMask.FaceHalfCode`). Deviation from section 5 / 7: the half is found per
  face, not per fragment; the faces of a half are exactly its triangles, so the result is the same with less work.
- `RoomGeometry.vs.spv` and `.ps.spv` were rebuilt with glslang 11:15.1.0 (dxc is not available here) with the flags of
  P3-S3/S4 (`-D -V -S vert -e vs_main -DSPIRV=1 --target-env vulkan1.1 --hlsl-offsets --invert-y`; `-S frag -e ps_main
  ... --hlsl-offsets --hlsl-dx-position-w`), checked with `spirv-val`. The unchanged HLSL built with these flags was
  byte-identical to the committed .spv. **The owner must rebuild both with dxc on Windows (`dotnet build
  -t:CompileShaders` in TombLib/TombLib.Rendering.Graphics) and commit them.**

## Tests

Run on Linux (Lavapipe, `VK_DRIVER_FILES=/usr/share/vulkan/icd.d/lvp_icd.json TOMBEDITOR_VK_VALIDATION=1`):

- `TombEditor.Core.Tests`: 135/135 pass. New: `SectorEditing/SectorHalfTests` (rays through `RoomGeometry` on every split
  and both surfaces, floor and ceiling, diagonal walls, no split -> whole; Q/A/W/S on each half moves the expected
  corners and keeps the others; texturing), `Selection/SectorClickTests`, half cases in `SectorRegionDragTests`,
  `SectorSelectionGesturesTests`, `SectorSelectionTests`, `Rendering/SelectionMaskTests` (byte packing, stale halves,
  diagonal walls, the whole-face flag, face codes), `Rendering/SelectionHalvesRenderingTests` (Vulkan: one half of each
  split, floor and ceiling, geometry and textured view: only that triangle shows the selection).
- `TombLib.Tests`: `SectorRegionTests` halves cases (normalization, rectangle ops, equality, stale resolve).
- `newfail.sh` on `TombEditor.Core.Tests`, `TombEditor.Tests`, `TombLib.Tests`: two failures outside the baseline, both
  existing tests that need Windows and are not touched by this item:
  `TombEditor.Tests ALookAttachesAPictureOfTheSizeAskedFor_AndLeavesTheSelectionTheCameraAndTheHistoryOfTheUserAlone`
  (WindowsBase) and `TombLib.Tests InterruptedDrawDoesNotBlockAnotherSurfaceOrReuseItsAcquireSemaphore` (STA). The
  baseline was not changed.
- Full solution build: 0 errors, no warning on a changed line.

Contact picture (not committed): `/tmp/claude-0/s/848191500258/scratchpad/p3s5-halves.png`, four panels: geometry view
floor halves from above, ceiling halves from below, then the same in the textured view.

## Not verified (needs Windows)

- Everything under TombEditor/: mouse handlers, options dialog, menu item, 2D grid drawing, `EditorActions` paths,
  `SectorCommandWrappers`/`SectorServices` (`halves`).
- Hand-edited goldens: `Characterization/Goldens/CommandCatalog.txt`, the hotkey fixtures and their expected texts,
  `KeyBindings/Goldens/defaults.*.txt`, the new `Characterization/Goldens/Commands/WidenHalfSelection.txt`.
  `Composition/Goldens/AgentCommands.txt` was taken from the catalog's own schema output (Tools/AgentReference).

## Windows checks for the owner

- Rebuild the two RoomGeometry .spv with dxc (above) and rerun the Vulkan tests on a GPU.
- Run `TombEditor.Tests` `Characterization/*`, `KeyBindings/*`, `HotkeyMigrationTests`, `TombEditorAgentRulesTests`,
  `TombEditorAgentReferenceTests`, `SectorGroupTests`.
- By hand: click each half of the four splits (floor and ceiling) and a diagonal wall; a small drag inside a split
  sector selects it whole; Ctrl+Shift click adds/removes/toggles halves; Q/A/W/S on a selected half (and the keys for
  the other diagonal half); edge and corner arrows still act on whole sectors; texture fill and group texturing of a
  half; Edit > Widen half selection; with the option off every click selects whole sectors.

## Left out

- The answer of `geometry.raise` does not echo the halves; no other agent command takes halves; no `sectors.get` of
  halves; the clipboard keeps whole sectors.
- Independent heights of halves, extra probe points, smart raise (out of scope).

## Library candidates (IDEKit)

None.
