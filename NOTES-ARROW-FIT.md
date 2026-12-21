# ARROW-FIT: arrows on the halves of split sectors, placed where they act

Item: the unstretched (corner-square) fit of the selection arrows on split floors and ceilings, with each picture
moved into the place of the half that the arrow acts on, instead of always the square at the half's right angle
(docs/selection-mask.md 5.3b). The pictures stay unstretched and are not rotated. The placed fit is the editor's
default, as the owner asked (the pictures unstretched and moved to the corner they affect); the stretched triangle fit
is unchanged and stays behind the test-only switch for comparison on the contact sheet. Branch `agents/ARROW-FIT`, cut from
`f73b0a8c4`. No agent command, command id, setting or schema was added or changed.

## What was built

- `SplitArrowPictures.GetSquare(arrow, split, half)` (TombEditor.Core/Rendering, pure, next to `Get`, which picks the
  picture): the square the unstretched fit draws a half's picture in, in the sector (X east, Y south, 0 to 1). Both
  methods read the same classification of the moved corners (`SectorArrowEdit.MovedCorners`), so the place can never
  disagree with the picture or with what the keys move. `Get` returns exactly what it returned before.
- Placement per picture (the same rule, mirrored, on all four splits, steps and the open halves of diagonal walls,
  floor and ceiling); every picture is 0.4 of the sector wide (`SquareSize`; it was a third until the owner asked for larger arrows):

  | What the arrow moves in the half | Picture | Place, and why |
  |---|---|---|
  | its own corner (right angle) | corner arrow toward it | in that corner, starting at the corner's marker (`HalfMarkers.Inset`, 1/8 in): the arrow points at the corner and at its marker without covering it |
  | one diagonal corner | corner arrow toward it | along the side from the half's own corner toward it, as near to it as the drawing fits in the half: the arrow sits in that corner's end of the side. A 45 degree corner has room only a little past the middle of the side (centre at 0.59 of the side) |
  | the two corners of a side (own + one diagonal) | edge arrow toward that side | in the middle of that side: both corners move, so it marks the whole side |
  | the two diagonal corners (diagonal arrows only: an edge arrow names two adjacent corners, so a half gets at most one diagonal corner from it) | corner arrow across the diagonal | its far corner at the middle of the diagonal: the arrow points at the middle of the edge it tilts |
  | nothing | cross | the middle of the half (its centroid) |
  | all three | none | the plain fill, as before |

  One size for every picture was chosen so a cross and an arrow side by side have the same weight; the half-size
  square of the earlier corner-square fit cannot leave the right-angle corner (a 45 degree corner fits a square of
  half the sector only at the right angle), so the size had to come down to move the pictures. Mock-ups of 0.5, 0.4,
  0.35, 1/3, 0.3 and 0.27, and of mixed sizes, were compared; 1/3 kept the pictures readable and places the corner
  arrows visibly in their corner.
- `SplitArrowPictures.PictureMargin` (36/256): the arrow and cross pictures draw nothing that close to their sides; the
  diagonal-corner place lets that margin cross the diagonal. A test reads the pictures and checks it.
- `LevelRenderer`: the tile of a half carries, for the unstretched fit, fit 2 and its square (west and north sides
  and size in 255ths of the sector, bits 5-28 of the tile flags) instead of the half's corner. The switch
  `SplitArrowFit` stays (internal, set only by tests): `Unstretched` (the default, `_splitArrowFit`'s initial value;
  it replaces `CornerSquare`, whose single place at the right angle was the thing to fix) and `Triangle` (unchanged,
  kept to compare the two on the contact sheet). Once the owner confirms the placed fit, the triangle fit and the
  switch can go.
- `RoomGeometry.hlsl` `FitArrow`: fit 2 maps the fragment into the square the tile names (branchless, as before);
  the triangle fit computes the same values as before. Only the pixel shader changed; the vertex shader passes the
  flags through as before (its SPIR-V is byte-identical).
- `HalfMarkers.Inset` (1/8 of the sector): the marker inset the geometry renderer used as a private constant (128
  world units), now shared, so the corner arrow and the marker it points at cannot drift apart. The marker is drawn
  where it was.

## Shaders

`RoomGeometry.ps.spv` was rebuilt with glslang (dxc is not available here) with the flags that reproduce the
committed files byte for byte from the unchanged source: `glslangValidator -D -V -S frag -e ps_main -DSPIRV=1
--target-env vulkan1.1 --hlsl-offsets --hlsl-dx-position-w`, checked with `spirv-val --target-env vulkan1.1`. The vertex
shader built with `-S vert -e vs_main ... --hlsl-offsets --invert-y` is byte-identical to the committed one, so it was
not touched. **The owner must rebuild both with dxc on Windows (`dotnet build -t:CompileShaders` in
TombLib/TombLib.Rendering.Graphics) and commit them.**

## Contact sheet (awaits the owner)

`/tmp/claude-0/s/848191500258/scratchpad/arrow-fit-placed.png` (not committed), in the layout of the earlier
`p3p5-arrows.png`: rows are the eleven arrows (with the two diagonal ones), columns floor and ceiling in the triangle
fit (stretched, the default) and floor and ceiling in the new placed fit; each cell has the four splits as diagonal
steps (top) and diagonal walls (bottom), with plain sectors between them; ceilings are mirrored to read as a plan.
Rendered on Lavapipe by `SplitArrowRenderingTests` with `TOMBEDITOR_RENDER_DIR=<folder>` (it writes
`split-arrows-<surface>-<fit>-<arrow>.png`, 96 px per sector, fits `triangle` and `unstretched`) and laid out at 64 px
per sector. The placed fit is already the default; the sheet is for the owner to confirm it against the stretched one.

## Tests

Run on Linux:
- `TombEditor.Core.Tests` with Lavapipe (`VK_DRIVER_FILES=/usr/share/vulkan/icd.d/lvp_icd.json
  TOMBEDITOR_VK_VALIDATION=1`): 218 of 218 pass, no validation errors. Changed and new:
  - `Rendering/SplitArrowRenderingTests` (Vulkan): the triangle fit's assertions are unchanged; the unstretched fit is
    now checked against the square of `GetSquare` (every picture pixel lies in that square, within the 255ths the
    shader reads); a half still shows a picture exactly when the rule gives it one; the plain and the bent sector
    match in both fits.
  - `Rendering/SplitArrowPicturesTests`: the picture table (unchanged) and three new tests: every placed picture's
    drawing lies inside its half on every split; each sits where it marks what moves (a corner arrow nearer the corner
    it moves than any other corner, an edge arrow equally far from both corners of its side, the arrow across the
    diagonal with its far corner at the middle of the diagonal); the pictures a half can show draw nothing in
    `PictureMargin`.
- `newfail.sh` on `TombLib.Tests` (871 of 1009 pass), `TombEditor.Core.Tests` (169 of 218 pass, the Vulkan tests
  skipped without the driver) and `TombEditor.Tests` (WPF-bound, 220 of 1575 pass): no failure outside the baseline.

Need Windows: the Vulkan tests on a real GPU and with the dxc-built shaders.

## Check on Windows

- Rebuild the shaders with dxc (`dotnet build -t:CompileShaders` in TombLib/TombLib.Rendering.Graphics): only
  `RoomGeometry.ps.spv` should change against the glslang build committed here; commit the dxc output.
- Run `TombEditor.Core.Tests` (`SplitArrowRenderingTests` with `TOMBEDITOR_VK_VALIDATION=1` on a real GPU, and
  `SplitArrowPicturesTests`); no other test is affected.
- By hand: geometry mode, select diagonal steps and diagonal walls on floor and ceiling, cycle the arrows with clicks
  and Ctrl+clicks: each half shows its picture 0.4 of the sector wide in the place of the table above, nothing is
  cut at the diagonal, and a corner arrow at the half's own corner points at the cyan or blue marker box without
  covering it. Arrows on plain (unsplit) sectors look exactly as before.

## Not verified

- No WPF or real GPU ran; the renders are Lavapipe's.
- The marker boxes are 3D at the corner's height; in a perspective view of a sloped half they do not sit exactly over
  the flat picture, so the gap between the corner arrow and its marker varies there.

## Left out

- Removing the triangle fit and the switch: kept until the owner confirms the placed fit on the contact sheet.
- Rotating the pictures to the true direction of the corner they move (not wanted).

## Review fixes

- The placed fit is now the default (`_splitArrowFit` starts at `SplitArrowFit.Unstretched`), so the editor shows the
  pictures unstretched in the corner they affect, as the owner asked; before, the placement was reachable only from
  tests. The triangle fit stays behind the test-only switch for the contact sheet. Docs (selection-mask 5.3b and its
  status paragraph, windows-checks) say so.
- The across-the-diagonal place is for the diagonal arrows only: an edge arrow names two adjacent corners, and a half's
  two diagonal corners are opposite corners of the sector, so an edge arrow moves at most one of them. The table and
  5.3b no longer mention an edge arrow there; the code was already right.
- `SplitArrowPictures.CornerPosition` is internal and the arrow tests use it instead of their own copies (own
  commit). Copies of the same corner-to-position switch remain in `SelectionHalvesRenderingTests.CornerUv` (a
  selection test that should not depend on the arrow pictures) and `DiagonalStepCollisionTests.CornerPosition`
  (TombLib.Tests, which cannot reference TombEditor.Core). The shared home for all of them is a `SectorEdge`
  extension in TombLib (`TombLib.LevelData.SectorEnums.Extensions`); that is a TombLib change outside this item, left
  for the TombLib split.
- After the fixes: the full solution build has 0 errors; `TombEditor.Core.Tests` on Lavapipe with
  `TOMBEDITOR_VK_VALIDATION=1` passes 218 of 218 with the placed fit as the default.

## Library candidates (IDEKit)

- None.

## Owner follow-up: larger pictures

The owner found the pictures too small. `SquareSize` went from 1/3 to 0.4, about 20% larger. That is close to the
largest size that still fits: at 0.43 `EveryPlacedPictureDrawsInsideItsHalf` and
`EveryPlacedPictureSitsWhereItMarksWhatMoves` fail, because the arrow at the middle of a side then crosses the
diagonal (by hand, s * (1.5 - 2 * PictureMargin) <= 0.5 gives s <= 0.41). Larger still would need the pictures to
overlap the diagonal or the corner markers. The C# change needs no shader rebuild. The SplitArrow tests pass on
Lavapipe with validation.
