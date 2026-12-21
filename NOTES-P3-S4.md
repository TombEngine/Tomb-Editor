# P3-S4: selection arrows on split sectors

Item: docs/selection-mask.md section 5 (5.3a as the default, the rule extraction and the table test of 5.4, a contact
sheet of 5.3 against 5.3a). Branch `agents/P3-S4`, cut from `8495a4904` (P3-S1..S3 merged). No agent command was added
and no command id or schema changed. Halves selection is not part of this item.

## What was built

### The rule (pure, TombEditor.Core/SectorEditing, tested on Linux)

- `SectorArrowEdit.Apply(room, x, z, arrow, vertical, increment, oppositeDiagonalCorner, autoSwitchDiagonals)`: the
  per-sector core of `EditorActions.EditSectorGeometry` (whole face through `RaiseSectorStepWise`/`RaiseSector`, edge
  and corner arrows through the corner/split switch, the height early-outs and the drag tool's half turn), moved out
  unchanged. It returns `false` where the old loop did `continue`, so the caller still skips `FixHeights`, the portal
  follow-up and the rebuild of the adjoining room exactly as before. `EditSectorGeometry` now calls it (71 lines out).
- `SectorArrowEdit.MovedCorners(arrow, split, isWall)`: the corners the edit moves on the floor (Q/A) or ceiling (W/S)
  when no height rule stops it; `Apply` decides with the same private switch. `SectorCorners` is a `[Flags]` set of
  the four corners.
- `SplitHalf` (Flat, Sloped) and `SplitHalves`: the off-diagonal corner of each half (the sloped half's is the corner
  the split names), the corners whose heights shape a half (flat: its own; sloped: the other three), and which face
  (`Floor`/`Floor_Triangle2`/`Ceiling`/`Ceiling_Triangle2`) is which half, as `RoomGeometry` builds them.
- Placement: the design says TombLib, but `ArrowType` lives in TombLib.Rendering and the other pure sector rules of
  the P3 items are in TombEditor.Core/SectorEditing, so the rule is there and the table test is in
  TombEditor.Core.Tests (runs on Linux). Nothing under TombLib/TombLib was touched (the P2 move lane).

### The pictures and the drawing

- `TombEditor.Core/Rendering/SplitArrowPictures.Get(arrow, split, half, isWall)`: moved corners among the corners that
  shape the half: none -> `cross`; all -> no picture (the half moves whole); one -> the corner arrow toward it; two ->
  the edge arrow of their side, or the diagonal double arrow. The whole face shows no picture on either half (the
  keys move one half, the key for the other diagonal half the other), as the design's outcome list says.
- `LevelRenderer`: the arrow table grows from 28 to 60 tiles; tiles 28-59 are surface (2) x split (4) x half (2) x
  step/wall (2). A horizontal face of a surface with a `DiagonalSplit` gets its half's tile; every other face keeps
  index 0, so a quad that is two triangles only because it is not flat draws as before. The ceiling now uses the
  ceiling's split for its horizontal faces (the walls keep the floor's split as before, see below). The tile's fourth
  word carries the overlay bit, the fit (1 whole half, 2 corner square) and the half's corner. `ViewParams` grows to
  1200 bytes (`Arrows` at 224, `SelectionMasked` at 1184; checked in the SPIR-V offsets).
- `RoomGeometry.hlsl`: `Arrows[60]`; the vertex shader passes the tile (start, end, fit flags) to the pixel shader as a
  `nointerpolation uint3`; `FitArrow` in the pixel shader maps the fragment into the picture, branchless:
  - 5.3a (default, `SplitArrowFit.Triangle`): the inverse of the bilinear map that keeps the picture's corners at the
    half's three corners and pulls its far corner to the middle of the diagonal, so every arrowhead ends on a real
    corner of the half.
  - 5.3 (`SplitArrowFit.CornerSquare`): the picture at half size in the square at the half's right-angle corner, plain
    selection colour elsewhere.
  Faces without a fitted tile keep their UV, and their colour is multiplied by exactly 1.
- The switch between the two is `LevelRenderer.SplitArrowFit`, internal, set only by tests (not a user setting).

### Shaders

`RoomGeometry.vs.spv` and `RoomGeometry.ps.spv` were rebuilt with glslang 11:15.1.0 (dxc is not available here), with
the flags of P3-S3: `glslangValidator -D -V -S vert -e vs_main -DSPIRV=1 --target-env vulkan1.1 --hlsl-offsets
--invert-y` and `-S frag -e ps_main ... --hlsl-offsets --hlsl-dx-position-w`, both checked with `spirv-val --target-env
vulkan1.1`. Before the change, the unchanged HLSL built with these flags was byte-identical to the committed .spv.
**The owner must rebuild both with dxc on Windows (`dotnet build -t:CompileShaders` in
TombLib/TombLib.Rendering.Graphics) and commit them.** No other shader was rebuilt.

## Tests

Run on Linux (Lavapipe, `VK_DRIVER_FILES=/usr/share/vulkan/icd.d/lvp_icd.json TOMBEDITOR_VK_VALIDATION=1`):

- `TombEditor.Core.Tests` all 120 pass (Vulkan tests included, no validation errors). New:
  - `SectorEditing/SectorArrowEditTests`: the table of 5.4, every arrow x split (None and the four) x step/wall x
    floor/ceiling x raise/lower: the corners `Apply` changes equal `MovedCorners`, each by the increment; plus the two
    height rules (a corner arrow does not move a level step corner outward; the drag tool turns a step round).
  - `Rendering/SplitArrowPicturesTests`: the picture of each half for every arrow on a step and a wall.
  - `Rendering/SplitArrowRenderingTests` (Vulkan): four diagonal steps and four diagonal walls, floor from above and
    ceiling from below, every arrow, both fits: a half shows picture pixels exactly when the rule gives it a picture,
    with the corner square only inside that square; the sector without a split drawn as two triangles matches a flat
    sector (within one texel step at the soft edges of the picture, where point sampling of two triangulations can
    differ), and the flat sector is identical in both fits.
- `newfail.sh` on `TombEditor.Core.Tests`, `TombEditor.Tests`, `TombLib.Tests`: no failure outside the baseline.

Need Windows: `TombEditor.Tests` (WPF-bound), in particular `Composition/SectorGroupTests` (raise through
`SectorServices`, which calls `EditSectorGeometry`), and the Vulkan tests on a real GPU.

## Contact sheet for the owner

`/tmp/claude-0/s/848191500258/scratchpad/arrows-contact-sheet.png` (not committed): rows are the nine arrows, columns
floor 5.3a, floor 5.3, ceiling 5.3a, ceiling 5.3; each cell has the four steps (top) and four walls (bottom) by split,
in plan orientation (ceilings mirrored from the view from below), and a whole sector with the same arrow on the left.
To regenerate: run `SplitArrowRenderingTests` with `TOMBEDITOR_RENDER_DIR=<folder>` (it writes 36
`split-arrows-<surface>-<fit>-<arrow>.png` files, 96 px per sector) and lay them out.

## Check by hand on Windows

- Geometry mode, select diagonal steps and diagonal walls (floor and ceiling), cycle the arrows with clicks and
  Ctrl+clicks, and press Q/A, W/S: each half should show a cross where nothing moves, no picture where the whole half
  moves, and the corner arrow in the sloped half of a step when the corner arrow names the split's corner.
- A detailed (non-flat) quad without a split keeps the whole-sector arrow.
- The behaviour of the keys is unchanged; worth knowing when judging the pictures: on a diagonal wall no edge arrow
  moves the open (flat) half, because the split keeps that corner (all edge arrows show a cross there), and a corner
  arrow moves it only at the open corner; on a step the edge arrows do nothing.

## Not done, notes

- The design sentence for diagonal walls ("the open half shows an arrow only when it moves the corner the flat half
  reads") and its rule ("A = every corner the half reads: no picture") disagree for the flat half; the rule was
  followed, so a corner arrow that moves the open half of a wall shows the plain fill. Changing it is one line in
  `SplitArrowPictures` (return the corner arrow when `moved == shaping` and the half is flat).
- Wall faces still take the floor's split for their tile (design 5.2 note); for a diagonal wall both splits are equal,
  so only the ceiling diagonal faces of a step whose ceiling split differs from its floor split could show a wall tile
  for the wrong diagonal. Left as it was (not part of this item).
- The CPU selection path in `SectorTextureDefault.Get` (TombLib.Rendering) still draws the whole-sector picture on
  split halves; the 3D view does not use it for the selection.
- Once the owner has chosen, the losing fit and the `SplitArrowFit` switch can be removed (one enum, one property,
  one shader branch value).

## Library candidates (IDEKit)

None.
